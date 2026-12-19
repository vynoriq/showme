import CoreGraphics
import Foundation
import ShowMeCore

/// Mouse and keyboard through CGEvent. Only "Do it for me" uses this. Needs the Accessibility permission.
enum Hands {
    /// Where the mouse is, in global top-left coordinates.
    static var cursor: CGPoint { CGEvent(source: nil)?.location ?? .zero }

    static func move(_ p: CGPoint) {
        CGEvent(mouseEventSource: nil, mouseType: .mouseMoved, mouseCursorPosition: p, mouseButton: .left)?.post(tap: .cghidEventTap)
    }

    /// Moves the mouse smoothly, so the person can follow it.
    static func glide(to p: CGPoint) async {
        let a = cursor
        let dist = Double(hypot(p.x - a.x, p.y - a.y))
        let n = max(8, min(26, Int(dist / 45)))
        for i in 1...n {
            if Task.isCancelled { return }
            var t = Double(i) / Double(n)
            t = 1 - pow(1 - t, 3)
            move(CGPoint(x: Double(a.x) + Double(p.x - a.x) * t, y: Double(a.y) + Double(p.y - a.y) * t))
            try? await Task.sleep(nanoseconds: 12_000_000)
        }
    }

    static func click(at p: CGPoint, twice: Bool, right: Bool) {
        let down: CGEventType = right ? .rightMouseDown : .leftMouseDown
        let up: CGEventType = right ? .rightMouseUp : .leftMouseUp
        let button: CGMouseButton = right ? .right : .left
        let times = twice ? 2 : 1
        for n in 1...times {
            let d = CGEvent(mouseEventSource: nil, mouseType: down, mouseCursorPosition: p, mouseButton: button)
            let u = CGEvent(mouseEventSource: nil, mouseType: up, mouseCursorPosition: p, mouseButton: button)
            d?.setIntegerValueField(.mouseEventClickState, value: Int64(n))
            u?.setIntegerValueField(.mouseEventClickState, value: Int64(n))
            d?.post(tap: .cghidEventTap)
            u?.post(tap: .cghidEventTap)
            if n < times { usleep(70_000) }
        }
    }

    static func wheel(down: Bool) {
        for _ in 0..<4 {
            CGEvent(scrollWheelEvent2Source: nil, units: .line, wheelCount: 1, wheel1: down ? -3 : 3, wheel2: 0, wheel3: 0)?.post(tap: .cghidEventTap)
            usleep(40_000)
        }
    }

    /// Types text letter by letter as Unicode, so every language works.
    static func type(_ s: String) async {
        for ch in s {
            if Task.isCancelled { return }
            if ch == "\n" {
                press(36, flags: [])
            } else {
                let u = Array(String(ch).utf16)
                let d = CGEvent(keyboardEventSource: nil, virtualKey: 0, keyDown: true)
                let up = CGEvent(keyboardEventSource: nil, virtualKey: 0, keyDown: false)
                d?.keyboardSetUnicodeString(stringLength: u.count, unicodeString: u)
                up?.keyboardSetUnicodeString(stringLength: u.count, unicodeString: u)
                d?.post(tap: .cghidEventTap)
                up?.post(tap: .cghidEventTap)
            }
            try? await Task.sleep(nanoseconds: 9_000_000)
        }
    }

    static func flags(_ mods: [String]) -> CGEventFlags {
        var f: CGEventFlags = []
        for m in mods {
            switch m {
            case "cmd": f.insert(.maskCommand)
            case "ctrl": f.insert(.maskControl)
            case "alt": f.insert(.maskAlternate)
            case "shift": f.insert(.maskShift)
            default: break
            }
        }
        return f
    }

    static func press(_ code: UInt16, flags: CGEventFlags) {
        let d = CGEvent(keyboardEventSource: nil, virtualKey: code, keyDown: true)
        let u = CGEvent(keyboardEventSource: nil, virtualKey: code, keyDown: false)
        d?.flags = flags
        u?.flags = flags
        d?.post(tap: .cghidEventTap)
        u?.post(tap: .cghidEventTap)
    }

    /// Presses a combination like cmd+s. Returns false when a key name is unknown.
    @discardableResult
    static func keys(_ combo: String) -> Bool {
        guard let plan = Keys.plan(combo) else { return false }
        let f = flags(plan.mods)
        let modCodes = plan.mods.compactMap { Keys.modifierCodes[$0] }
        if plan.keys.isEmpty {
            for c in modCodes { press(c, flags: f) }
            return true
        }
        // modifier keys go down first and up last, like real hands
        for c in modCodes {
            if let e = CGEvent(keyboardEventSource: nil, virtualKey: c, keyDown: true) {
                e.flags = f
                e.post(tap: .cghidEventTap)
            }
        }
        for k in plan.keys { press(k, flags: f) }
        for c in modCodes.reversed() {
            if let e = CGEvent(keyboardEventSource: nil, virtualKey: c, keyDown: false) {
                e.flags = []
                e.post(tap: .cghidEventTap)
            }
        }
        return true
    }

    // ---- watching the person (Teach me). Only notices that keys are down, never stores which.

    static func buttonDown(right: Bool) -> Bool {
        CGEventSource.buttonState(.combinedSessionState, button: right ? .right : .left)
    }

    static func keyDown(_ code: UInt16) -> Bool {
        CGEventSource.keyState(.combinedSessionState, key: CGKeyCode(code))
    }

    /// True while every key of the combination is held.
    static func held(_ plan: Keys.Plan) -> Bool {
        let f = CGEventSource.flagsState(.combinedSessionState)
        for m in plan.mods {
            switch m {
            case "cmd": if !f.contains(.maskCommand) { return false }
            case "ctrl": if !f.contains(.maskControl) { return false }
            case "alt": if !f.contains(.maskAlternate) { return false }
            case "shift": if !f.contains(.maskShift) { return false }
            default: return false
            }
        }
        for k in plan.keys where !keyDown(k) { return false }
        return true
    }
}
