import AppKit
import ApplicationServices
import ImageIO
import ShowMeCore

/// Reads the window the person is using: its buttons, fields and texts through the
/// Accessibility API, and a picture of it. Never reads what is inside a password field.
enum Eyes {
    static let me = getpid()
    static var lastPid: pid_t = 0

    // ---- small Accessibility helpers

    static func attr(_ e: AXUIElement, _ name: String) -> CFTypeRef? {
        var v: CFTypeRef?
        guard AXUIElementCopyAttributeValue(e, name as CFString, &v) == .success else { return nil }
        return v
    }

    static func str(_ e: AXUIElement, _ name: String) -> String {
        (attr(e, name) as? String)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
    }

    static func flag(_ e: AXUIElement, _ name: String) -> Bool? {
        attr(e, name) as? Bool
    }

    static func element(_ e: AXUIElement, _ name: String) -> AXUIElement? {
        guard let v = attr(e, name), CFGetTypeID(v) == AXUIElementGetTypeID() else { return nil }
        return (v as! AXUIElement)
    }

    static func children(_ e: AXUIElement) -> [AXUIElement] {
        (attr(e, "AXChildren") as? [AXUIElement]) ?? []
    }

    static func frame(_ e: AXUIElement) -> CGRect? {
        guard let p = attr(e, "AXPosition"), let s = attr(e, "AXSize"),
              CFGetTypeID(p) == AXValueGetTypeID(), CFGetTypeID(s) == AXValueGetTypeID() else { return nil }
        var point = CGPoint.zero
        var size = CGSize.zero
        guard AXValueGetValue(p as! AXValue, .cgPoint, &point), AXValueGetValue(s as! AXValue, .cgSize, &size) else { return nil }
        return CGRect(origin: point, size: size)
    }

    static func pid(of e: AXUIElement) -> pid_t {
        var p: pid_t = 0
        _ = AXUIElementGetPid(e, &p)
        return p
    }

    /// The main display in global top-left coordinates (CoreGraphics, so it is safe off the main thread).
    static var mainArea: CGRect { CGDisplayBounds(CGMainDisplayID()) }

    static var systemWide: AXUIElement {
        let e = AXUIElementCreateSystemWide()
        AXUIElementSetMessagingTimeout(e, 1.0)
        return e
    }

    // ---- the window

    /// The program the person is using, never ShowMe itself.
    static func frontApp() -> NSRunningApplication? {
        if let f = NSWorkspace.shared.frontmostApplication, f.processIdentifier != me {
            lastPid = f.processIdentifier
            return f
        }
        if lastPid != 0, let a = NSRunningApplication(processIdentifier: lastPid), !a.isTerminated { return a }
        return nil
    }

    static func look(picture: Bool, limit: Int = 170) -> Shot {
        let s = Shot()
        var items: [Item] = []
        var texts: [String] = []
        var budget = 5000
        if let app = frontApp() {
            s.pid = app.processIdentifier
            s.app = app.localizedName ?? ""
            let ax = AXUIElementCreateApplication(s.pid)
            AXUIElementSetMessagingTimeout(ax, 1.0)
            if let w = element(ax, "AXFocusedWindow") ?? element(ax, "AXMainWindow") {
                s.title = str(w, "AXTitle")
                s.area = frame(w) ?? .zero
                walk(w, depth: 0, clip: s.area, items: &items, texts: &texts, limit: limit, budget: &budget)
            }
            // the menu bar of the program: its titles, and the items of a menu that is open
            if let bar = element(ax, "AXMenuBar") {
                for top in children(bar) {
                    if flag(top, "AXSelected") == true {
                        for menu in children(top) { walk(menu, depth: 0, clip: .infinite, items: &items, texts: &texts, limit: limit + 60, budget: &budget) }
                    }
                }
                var titles = 0
                for top in children(bar) where titles < 24 {
                    let name = Kinds.clean(str(top, "AXTitle"))
                    if name.isEmpty { continue }
                    if let f = frame(top), f.width >= 5, f.height >= 5 {
                        items.append(Item(name: name, kind: "menu", box: f))
                        titles += 1
                    }
                }
            }
        }
        if s.area.width < 10 || s.area.height < 10 { s.area = mainArea }
        let names = Set(items.map { $0.name })
        s.items = items
        for i in 0..<s.items.count { s.items[i].id = i + 1 }
        s.texts = Array(texts.filter { !names.contains($0) }.prefix(45))
        if picture { s.jpeg = Eyes.picture(s.area) }
        return s
    }

    static func walk(_ e: AXUIElement, depth: Int, clip: CGRect, items: inout [Item], texts: inout [String], limit: Int, budget: inout Int) {
        if depth > 40 || budget <= 0 || items.count >= limit { return }
        budget -= 1
        let role = str(e, "AXRole")
        let sub = str(e, "AXSubrole")
        let f = frame(e)
        // things scrolled far away cannot be clicked, so their insides are skipped
        if let f = f, f.width > 0, f.height > 0, !f.intersects(clip) { return }

        if role == "AXStaticText" {
            var v = str(e, "AXValue")
            if v.isEmpty { v = str(e, "AXTitle") }
            v = Kinds.clean(v, max: 1000)
            if !v.isEmpty && v.count <= 90 && texts.count < 80 && !texts.contains(v) { texts.append(v) }
            return
        }
        if let kind = Kinds.kind(role: role, subrole: sub), let f = f {
            let box = f.intersection(clip)
            let enabled = flag(e, "AXEnabled") ?? true
            if enabled && !box.isNull && box.width >= 5 && box.height >= 5 {
                let secret = sub == "AXSecureTextField"
                var name = str(e, "AXTitle")
                if name.isEmpty { name = str(e, "AXDescription") }
                // a field's value is what the person wrote, so it is never used as its name
                if name.isEmpty && kind != "textbox" && kind != "document" { name = str(e, "AXValue") }
                if name.isEmpty { name = str(e, "AXPlaceholderValue") }
                if name.isEmpty { name = str(e, "AXHelp") }
                name = Kinds.clean(name)
                if !name.isEmpty || kind == "textbox" || kind == "document" {
                    if !items.contains(where: { $0.name == name && $0.box == box }) {
                        items.append(Item(name: name, kind: kind, box: box, secret: secret, focused: flag(e, "AXFocused") ?? false))
                    }
                }
            }
            if sub == "AXSecureTextField" { return }
        }
        for c in children(e) {
            walk(c, depth: depth + 1, clip: clip, items: &items, texts: &texts, limit: limit, budget: &budget)
        }
    }

    // ---- checks before acting

    /// The program that owns the thing at this point (0 when unknown).
    static func pidAt(_ p: CGPoint) -> pid_t {
        var el: AXUIElement?
        guard AXUIElementCopyElementAtPosition(systemWide, Float(p.x), Float(p.y), &el) == .success, let e = el else { return 0 }
        return pid(of: e)
    }

    static func focused() -> AXUIElement? {
        element(systemWide, "AXFocusedUIElement")
    }

    /// True only when the cursor blinks in a place that takes text. `secret` is true for a password field.
    static func canType() -> (ok: Bool, secret: Bool) {
        guard let f = focused() else { return (false, false) }
        if pid(of: f) == me { return (false, false) }
        let role = str(f, "AXRole")
        let secret = str(f, "AXSubrole") == "AXSecureTextField"
        let ok = ["AXTextField", "AXTextArea", "AXComboBox", "AXSearchField"].contains(role)
        return (ok, secret)
    }

    /// Typing over selected text would erase it.
    static func wouldErase() -> Bool {
        guard let f = focused(), str(f, "AXSubrole") != "AXSecureTextField" else { return false }
        let role = str(f, "AXRole")
        let tall = (frame(f)?.height ?? 0) >= 90
        guard role == "AXTextArea" || tall else { return false }
        return !((attr(f, "AXSelectedText") as? String) ?? "").isEmpty
    }

    // ---- the picture

    /// A JPEG of this part of the screen, at most 1280 pixels wide. Needs the Screen Recording permission.
    static func picture(_ r: CGRect) -> Data? {
        guard r.width >= 10, r.height >= 10 else { return nil }
        let file = FileManager.default.temporaryDirectory.appendingPathComponent("showme_\(UUID().uuidString).png")
        defer { try? FileManager.default.removeItem(at: file) }
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/sbin/screencapture")
        p.arguments = ["-x", "-t", "png", "-R", "\(Int(r.minX)),\(Int(r.minY)),\(Int(r.width)),\(Int(r.height))", file.path]
        do { try p.run() } catch { return nil }
        p.waitUntilExit()
        guard let src = CGImageSourceCreateWithURL(file as CFURL, nil) else { return nil }
        let opts: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceThumbnailMaxPixelSize: 1280,
        ]
        guard let img = CGImageSourceCreateThumbnailAtIndex(src, 0, opts as CFDictionary) else { return nil }
        let out = NSMutableData()
        guard let dst = CGImageDestinationCreateWithData(out as CFMutableData, "public.jpeg" as CFString, 1, nil) else { return nil }
        let q: [CFString: Any] = [kCGImageDestinationLossyCompressionQuality: 0.72]
        CGImageDestinationAddImage(dst, img, q as CFDictionary)
        guard CGImageDestinationFinalize(dst) else { return nil }
        return Data(referencing: out)
    }
}
