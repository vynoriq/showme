import AppKit
import ShowMeCore

let markerColor = NSColor(srgbRed: 1.0, green: 0x6A / 255.0, blue: 0x13 / 255.0, alpha: 1)
let inkColor = NSColor(srgbRed: 0x1B / 255.0, green: 0x1D / 255.0, blue: 0x21 / 255.0, alpha: 1)

/// Global top-left coordinates (Accessibility, CGEvent) and AppKit screens.
@MainActor
enum Screens {
    static var primaryHeight: CGFloat { NSScreen.screens.first?.frame.height ?? 0 }

    static func topLeft(_ f: NSRect) -> CGRect {
        CGRect(x: f.minX, y: primaryHeight - f.maxY, width: f.width, height: f.height)
    }

    static func appKit(_ r: CGRect) -> NSRect {
        NSRect(x: r.minX, y: primaryHeight - r.maxY, width: r.width, height: r.height)
    }

    static func screen(at p: CGPoint) -> NSScreen? {
        NSScreen.screens.first(where: { topLeft($0.frame).contains(p) }) ?? NSScreen.main ?? NSScreen.screens.first
    }
}

/// The drawing layer: marker ring, arrow and note. Clicks go straight through it.
@MainActor
final class Overlay: NSObject {
    /// Off by default, so screen pictures never show the marker. `--record` lets screen recorders see it.
    static var hiddenFromCapture = true

    let window: NSWindow
    let canvas: Canvas
    private var timer: Timer?
    private var started = Date()
    private var area = CGRect.zero   // the screen it covers, global top-left

    override init() {
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 10, height: 10), styleMask: [.borderless], backing: .buffered, defer: false)
        canvas = Canvas(frame: NSRect(x: 0, y: 0, width: 10, height: 10))
        super.init()
        window.isOpaque = false
        window.backgroundColor = .clear
        window.hasShadow = false
        window.ignoresMouseEvents = true
        window.level = .screenSaver
        window.isReleasedWhenClosed = false
        window.collectionBehavior = [.canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle]
        if Overlay.hiddenFromCapture { window.sharingType = .none }
        window.contentView = canvas
    }

    private func cover(_ p: CGPoint) {
        guard let s = Screens.screen(at: p) else { return }
        area = Screens.topLeft(s.frame)
        window.setFrame(s.frame, display: false)
        canvas.frame = NSRect(origin: .zero, size: s.frame.size)
        window.orderFrontRegardless()
    }

    private func local(_ r: CGRect) -> CGRect { r.offsetBy(dx: -area.minX, dy: -area.minY) }

    func clear() {
        timer?.invalidate()
        timer = nil
        canvas.reset()
        canvas.needsDisplay = true
    }

    /// Circles a thing and writes the step next to it. With no box the note sits in the middle of the window.
    /// Returns the place it uses, in global coordinates, so the bar can move out of the way.
    @discardableResult
    func point(target: CGRect?, window win: CGRect, say: String, key: String, step: Int, lang: String) -> CGRect {
        clear()
        let mid = target.map { CGPoint(x: $0.midX, y: $0.midY) } ?? CGPoint(x: win.midX, y: win.midY)
        cover(mid)
        let note = Note(say: say, key: key, step: step, lang: lang)
        let w = Double(note.size.width), h = Double(note.size.height)
        let W = Double(area.width), H = Double(area.height)
        var p: CGPoint
        if let t = target {
            var r = local(t)
            let gap = 74.0
            // big areas are marked at their middle so the ring stays readable
            if Double(r.width) > W * 0.55 && r.height > 120 {
                r = CGRect(x: Double(r.minX) + min(60, Double(r.width) / 8), y: Double(r.minY) + min(50, Double(r.height) / 6), width: 220, height: 54)
            }
            let cx = Double(r.midX), cy = Double(r.midY)
            let below = Double(r.maxY) + gap + h + 100 < H
            let above = Double(r.minY) - gap - h > 12
            let right = Double(r.maxX) + gap + w + 20 < W
            if below { p = CGPoint(x: cx + 46, y: Double(r.maxY) + gap) }
            else if above { p = CGPoint(x: cx + 46, y: Double(r.minY) - gap - h) }
            else if right { p = CGPoint(x: Double(r.maxX) + gap, y: cy - h / 2) }
            else { p = CGPoint(x: Double(r.minX) - gap - w, y: cy - h / 2) }
            p = CGPoint(x: max(14, min(W - w - 14, Double(p.x))), y: max(14, min(H - h - 14, Double(p.y))))
            canvas.ring = Canvas.ring(r)
            let from: CGPoint, to: CGPoint
            if below || above {
                let fx = max(Double(p.x) + 28, min(Double(p.x) + w - 28, cx + 64))
                from = CGPoint(x: fx, y: below ? Double(p.y) - 8 : Double(p.y) + h + 8)
                to = CGPoint(x: cx + (fx >= cx ? 8 : -8), y: below ? Double(r.maxY) + 26 : Double(r.minY) - 26)
            } else {
                from = CGPoint(x: right ? Double(p.x) - 8 : Double(p.x) + w + 8, y: Double(p.y) + h / 2)
                to = CGPoint(x: right ? Double(r.maxX) + 28 : Double(r.minX) - 28, y: cy)
            }
            let arrow = Canvas.arrow(from: from, to: to)
            canvas.arrow = arrow.line
            canvas.head = arrow.head
        } else {
            let wr = local(win)
            p = CGPoint(x: max(14, Double(wr.minX) + (Double(wr.width) - w) / 2), y: max(14, min(H - h - 130, Double(wr.minY) + Double(wr.height) * 0.6)))
        }
        canvas.note = note
        canvas.noteAt = p
        startAnimation()
        var used = CGRect(origin: p, size: note.size)
        if let t = target {
            let q = local(t).insetBy(dx: -30, dy: -30)
            if Double(q.width) < W * 0.5 { used = used.union(q) }
        }
        return used.offsetBy(dx: area.minX, dy: area.minY)
    }

    /// A number on every button, so the person can say "click 5". Works without AI.
    func numbers(_ s: Shot) {
        clear()
        cover(CGPoint(x: s.area.midX, y: s.area.midY))
        let bounds = CGRect(origin: .zero, size: area.size)
        canvas.numbers = s.items.compactMap { i -> (Int, CGPoint)? in
            let r = local(i.box)
            return bounds.contains(r.origin) ? (i.id, r.origin) : nil
        }
        canvas.time = 10
        canvas.needsDisplay = true
    }

    private func startAnimation() {
        started = Date()
        canvas.time = 0
        canvas.needsDisplay = true
        timer = Timer.scheduledTimer(timeInterval: 1.0 / 60.0, target: self, selector: #selector(tick), userInfo: nil, repeats: true)
    }

    @objc private func tick() {
        canvas.time = Date().timeIntervalSince(started)
        canvas.needsDisplay = true
        if canvas.time > 1.0 {
            timer?.invalidate()
            timer = nil
        }
    }
}

/// The step written on a small white card, with its number and key caps.
struct Note {
    let say: NSAttributedString
    let step: Int
    let caps: [NSAttributedString]
    let rtl: Bool
    let textSize: CGSize
    let size: CGSize

    static let pad = (left: 18.0, top: 15.0, right: 20.0, bottom: 17.0)

    init(say text: String, key: String, step: Int, lang: String) {
        let right = Words.rtl(lang)
        let para = NSMutableParagraphStyle()
        para.alignment = right ? .right : .left
        para.baseWritingDirection = right ? .rightToLeft : .leftToRight
        para.lineSpacing = lang == "ur" ? 8 : 3
        let line = NSAttributedString(string: text, attributes: [
            .font: NSFont.systemFont(ofSize: 21, weight: .semibold),
            .foregroundColor: inkColor,
            .paragraphStyle: para,
        ])
        let b = line.boundingRect(with: NSSize(width: 320, height: 600), options: [.usesLineFragmentOrigin, .usesFontLeading], context: nil)
        let textW = Double(ceil(b.width)), textH = Double(ceil(b.height))
        let keys: [NSAttributedString] = key.isEmpty ? [] : key.components(separatedBy: "\u{1}").map { part in
            NSAttributedString(string: part, attributes: [
                .font: NSFont.monospacedSystemFont(ofSize: 17, weight: .regular),
                .foregroundColor: inkColor,
            ])
        }
        let badge = step > 0 ? 40.0 : 0.0
        var width = Note.pad.left + badge + textW + Note.pad.right
        var height = Note.pad.top + textH + Note.pad.bottom
        if !keys.isEmpty {
            let capsWidth = keys.reduce(0.0) { $0 + Double($1.size().width) + 22 + 8 }
            width = max(width, Note.pad.left + badge + capsWidth + Note.pad.right)
            height += 12 + 32
        }
        self.step = step
        rtl = right
        say = line
        caps = keys
        textSize = CGSize(width: textW, height: textH)
        size = CGSize(width: width, height: height)
    }
}

/// Draws everything. Flipped, so y grows downwards like the global coordinates.
final class Canvas: NSView {
    var ring: [CGPoint] = []
    var arrow: [CGPoint] = []
    var head: [CGPoint] = []
    var note: Note?
    var noteAt = CGPoint.zero
    var numbers: [(Int, CGPoint)] = []
    var time: Double = 10

    override var isFlipped: Bool { true }

    func reset() {
        ring = []
        arrow = []
        head = []
        note = nil
        numbers = []
    }

    /// Two loose turns, like a pen circling a word.
    static func ring(_ r: CGRect) -> [CGPoint] {
        var l: [CGPoint] = []
        let cx = Double(r.midX), cy = Double(r.midY)
        let a = Double(r.width) / 2 + 11, b = Double(r.height) / 2 + 9
        let e = 2 / (a > b * 2.2 ? 4.0 : 2.5)
        var t = -2.5
        while t < Double.pi * 3.35 {
            let w = t / 11.0
            let co = cos(t), si = sin(t)
            let x = cx + sgn(co) * pow(abs(co), e) * (a + w * 7 + sin(t * 1.7) * 1.6)
            let y = cy + sgn(si) * pow(abs(si), e) * (b + w * 5 + cos(t * 1.3) * 1.5)
            l.append(CGPoint(x: x, y: y))
            t += 0.12
        }
        return l
    }

    static func sgn(_ v: Double) -> Double { v < 0 ? -1 : (v > 0 ? 1 : 0) }

    /// A bent line from the note to the thing, and its arrow head.
    static func arrow(from: CGPoint, to: CGPoint) -> (line: [CGPoint], head: [CGPoint]) {
        let fx = Double(from.x), fy = Double(from.y), tx = Double(to.x), ty = Double(to.y)
        let bx = (fx + tx) / 2 + (ty - fy) * 0.28
        let by = (fy + ty) / 2 - (tx - fx) * 0.28
        var line: [CGPoint] = []
        for i in 0...20 {
            let s = Double(i) / 20
            let x = (1 - s) * (1 - s) * fx + 2 * (1 - s) * s * bx + s * s * tx
            let y = (1 - s) * (1 - s) * fy + 2 * (1 - s) * s * by + s * s * ty
            line.append(CGPoint(x: x, y: y))
        }
        var dx = tx - bx, dy = ty - by
        let len = max(0.001, (dx * dx + dy * dy).squareRoot())
        dx /= len
        dy /= len
        let nx = -dy, ny = dx
        let head = [CGPoint(x: tx - dx * 14 + nx * 9, y: ty - dy * 14 + ny * 9),
                    CGPoint(x: tx, y: ty),
                    CGPoint(x: tx - dx * 14 - nx * 9, y: ty - dy * 14 - ny * 9)]
        return (line, head)
    }

    /// How much of a stroke is drawn at this moment, eased like the Windows marker.
    func part(_ start: Double, _ length: Double) -> Double {
        let f = min(1, max(0, (time - start) / length))
        return 1 - pow(1 - f, 3)
    }

    func stroke(_ points: [CGPoint], _ amount: Double) {
        let n = Int((Double(points.count) * amount).rounded())
        guard n >= 2 else { return }
        for under in [true, false] {
            let path = NSBezierPath()
            path.move(to: points[0])
            for i in 1..<n { path.line(to: points[i]) }
            path.lineWidth = under ? 9.5 : 4.5
            path.lineCapStyle = .round
            path.lineJoinStyle = .round
            (under ? NSColor.white.withAlphaComponent(0.85) : markerColor).setStroke()
            path.stroke()
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        NSColor.clear.setFill()
        dirtyRect.fill(using: .copy)
        stroke(ring, part(0, 0.55))
        stroke(arrow, part(0.35, 0.28))
        stroke(head, part(0.58, 0.12))
        if let n = note { drawNote(n) }
        for (id, at) in numbers { drawNumber(id, at) }
    }

    func drawNote(_ n: Note) {
        let box = NSRect(origin: noteAt, size: n.size)
        NSGraphicsContext.saveGraphicsState()
        let shadow = NSShadow()
        shadow.shadowBlurRadius = 13
        shadow.shadowOffset = NSSize(width: 0, height: -5)
        shadow.shadowColor = NSColor.black.withAlphaComponent(0.28)
        shadow.set()
        NSColor.white.setFill()
        NSBezierPath(roundedRect: box, xRadius: 14, yRadius: 14).fill()
        NSGraphicsContext.restoreGraphicsState()
        NSColor.black.withAlphaComponent(0.1).setStroke()
        NSBezierPath(roundedRect: box.insetBy(dx: 0.5, dy: 0.5), xRadius: 14, yRadius: 14).stroke()

        let badge = n.step > 0 ? 40.0 : 0.0
        var textX = Double(box.minX) + Note.pad.left + (n.rtl ? 0 : badge)
        if n.step > 0 {
            let bx = n.rtl ? Double(box.maxX) - Note.pad.right - 28 : Double(box.minX) + Note.pad.left
            let circle = NSRect(x: bx, y: Double(box.minY) + Note.pad.top + 1, width: 28, height: 28)
            markerColor.setFill()
            NSBezierPath(ovalIn: circle).fill()
            let num = NSAttributedString(string: String(n.step), attributes: [.font: NSFont.boldSystemFont(ofSize: 15), .foregroundColor: inkColor])
            let s = num.size()
            num.draw(at: NSPoint(x: Double(circle.midX) - Double(s.width) / 2, y: Double(circle.midY) - Double(s.height) / 2))
            if n.rtl { textX = Double(box.minX) + Note.pad.left }
        }
        let textW = Double(box.width) - Note.pad.left - Note.pad.right - badge
        n.say.draw(with: NSRect(x: textX, y: Double(box.minY) + Note.pad.top, width: textW, height: Double(n.textSize.height) + 4),
                   options: [.usesLineFragmentOrigin, .usesFontLeading], context: nil)

        var x = Double(box.minX) + Note.pad.left + badge
        let y = Double(box.minY) + Note.pad.top + Double(n.textSize.height) + 12
        for c in n.caps {
            let s = c.size()
            let cap = NSRect(x: x, y: y, width: Double(s.width) + 22, height: 30)
            NSColor(srgbRed: 0xF1 / 255.0, green: 0xF2 / 255.0, blue: 0xF4 / 255.0, alpha: 1).setFill()
            NSBezierPath(roundedRect: cap, xRadius: 6, yRadius: 6).fill()
            NSColor(srgbRed: 0xC9 / 255.0, green: 0xCD / 255.0, blue: 0xD3 / 255.0, alpha: 1).setStroke()
            NSBezierPath(roundedRect: cap.insetBy(dx: 0.5, dy: 0.5), xRadius: 6, yRadius: 6).stroke()
            c.draw(at: NSPoint(x: x + 11, y: Double(cap.midY) - Double(s.height) / 2))
            x += Double(cap.width) + 8
        }
    }

    func drawNumber(_ id: Int, _ at: CGPoint) {
        let t = NSAttributedString(string: String(id), attributes: [.font: NSFont.boldSystemFont(ofSize: 12.5), .foregroundColor: inkColor])
        let s = t.size()
        let r = NSRect(x: Double(at.x), y: Double(at.y), width: Double(s.width) + 8, height: Double(s.height) + 1)
        markerColor.setFill()
        NSBezierPath(roundedRect: r, xRadius: 4, yRadius: 4).fill()
        t.draw(at: NSPoint(x: Double(at.x) + 4, y: Double(at.y)))
    }
}
