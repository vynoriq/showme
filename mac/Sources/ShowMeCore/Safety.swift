import Foundation

/// Steps that need a Yes from the person before "Do it for me" does them.
public enum Safety {
    static let danger = try! NSRegularExpression(
        pattern: #"\b(send|post|publish|delete|remove|buy|pay|order|checkout|purchase|submit|install|uninstall|share|transfer|confirm|format|reset|sign in|log ?in|erase|unsubscribe|trash)\b|حذف|بھیج|ادائیگی|भेज|हटा|मिटा|भुगतान|إرسال|شراء|دفع"#,
        options: [.caseInsensitive])
    static let dangerKeys = try! NSRegularExpression(
        pattern: #"delete|alt\+f4|cmd\+q|cmd\+backspace"#,
        options: [.caseInsensitive])

    static func matches(_ r: NSRegularExpression, _ s: String) -> Bool {
        r.firstMatch(in: s, options: [], range: NSRange(s.startIndex..., in: s)) != nil
    }

    /// True when the AI said so, when a click lands on a button with a risky name, or for keys that delete or quit.
    public static func risky(_ s: Step, itemName: String?) -> Bool {
        if s.risky { return true }
        if s.act.contains("click"), let n = itemName, matches(danger, n) { return true }
        if s.act == "key" && matches(dangerKeys, s.text) { return true }
        return false
    }

    public static func riskyName(_ name: String) -> Bool { matches(danger, name) }
}

/// Short commands that need no AI: show numbers, click 5, click Save, scroll down, open notes.
public enum SimpleCommand: Equatable {
    case numbers
    case scroll(down: Bool)
    case open(String)
    case click(String)

    public static func parse(_ goal: String, teach: Bool) -> SimpleCommand? {
        var g = goal.trimmingCharacters(in: .whitespacesAndNewlines)
        while let l = g.last, l == "." || l == "!" { g.removeLast() }
        let low = g.lowercased()
        if low == "numbers" || low == "show numbers" { return .numbers }
        if teach { return nil }
        if low == "scroll down" { return .scroll(down: true) }
        if low == "scroll up" { return .scroll(down: false) }
        if let m = group(#"^open ([a-z0-9 .]{2,30})$"#, g), m.split(separator: " ").count <= 3 { return .open(m) }
        if let m = group(#"^(?:click|press) (.{1,60})$"#, g) {
            let w = m.trimmingCharacters(in: .whitespaces)
            return w.isEmpty ? nil : .click(w)
        }
        return nil
    }

    static func group(_ pattern: String, _ s: String) -> String? {
        guard let r = try? NSRegularExpression(pattern: pattern, options: [.caseInsensitive]),
              let m = r.firstMatch(in: s, options: [], range: NSRange(s.startIndex..., in: s)),
              m.numberOfRanges > 1,
              let rg = Range(m.range(at: 1), in: s) else { return nil }
        return String(s[rg])
    }
}

/// Kinds of things, named like on Windows, from the Mac Accessibility roles.
public enum Kinds {
    public static func kind(role: String, subrole: String) -> String? {
        switch role {
        case "AXButton", "AXMenuButton", "AXDisclosureTriangle": return "button"
        case "AXMenuItem", "AXMenuBarItem": return "menu"
        case "AXRadioButton": return subrole == "AXTabButton" ? "tab" : "choice"
        case "AXLink": return "link"
        case "AXCheckBox": return "checkbox"
        case "AXPopUpButton", "AXComboBox": return "dropdown"
        case "AXTextField", "AXSearchField": return "textbox"
        case "AXTextArea": return "document"
        case "AXSlider": return "slider"
        case "AXIncrementor", "AXStepper": return "number"
        case "AXCell": return "cell"
        default: return nil
        }
    }

    /// One line, no bars, at most `max` letters.
    public static func clean(_ s: String, max: Int = 70) -> String {
        var n = s.trimmingCharacters(in: .whitespacesAndNewlines)
            .replacingOccurrences(of: "\r", with: " ")
            .replacingOccurrences(of: "\n", with: " ")
            .replacingOccurrences(of: "|", with: "/")
        if n.count > max { n = String(n.prefix(max)) }
        return n
    }
}

/// Key names the AI uses, turned into Mac key codes (kVK_*). Modifiers stay as names.
public enum Keys {
    public struct Plan: Equatable {
        public var mods: [String]
        public var keys: [UInt16]
        public init(mods: [String], keys: [UInt16]) {
            self.mods = mods
            self.keys = keys
        }
    }

    public static let modifiers: [String: String] = [
        "cmd": "cmd", "command": "cmd", "win": "cmd", "meta": "cmd",
        "ctrl": "ctrl", "control": "ctrl",
        "alt": "alt", "option": "alt", "opt": "alt",
        "shift": "shift",
    ]

    public static let modifierCodes: [String: UInt16] = ["cmd": 55, "shift": 56, "alt": 58, "ctrl": 59]

    public static let codes: [String: UInt16] = [
        "a": 0, "s": 1, "d": 2, "f": 3, "h": 4, "g": 5, "z": 6, "x": 7, "c": 8, "v": 9,
        "b": 11, "q": 12, "w": 13, "e": 14, "r": 15, "y": 16, "t": 17,
        "1": 18, "2": 19, "3": 20, "4": 21, "6": 22, "5": 23, "=": 24, "9": 25, "7": 26,
        "-": 27, "8": 28, "0": 29, "]": 30, "o": 31, "u": 32, "[": 33, "i": 34, "p": 35,
        "l": 37, "j": 38, "'": 39, "k": 40, ";": 41, "\\": 42, ",": 43, "/": 44,
        "n": 45, "m": 46, ".": 47, "`": 50,
        "enter": 36, "return": 36, "tab": 48, "space": 49, "backspace": 51,
        "esc": 53, "escape": 53, "delete": 117,
        "home": 115, "end": 119, "pageup": 116, "pagedown": 121,
        "left": 123, "right": 124, "down": 125, "up": 126,
        "f1": 122, "f2": 120, "f3": 99, "f4": 118, "f5": 96, "f6": 97,
        "f7": 98, "f8": 100, "f9": 101, "f10": 109, "f11": 103, "f12": 111,
    ]

    /// "cmd+s" -> mods [cmd], keys [1]. "win" alone opens Spotlight (cmd+space). Nil when a name is unknown.
    public static func plan(_ combo: String) -> Plan? {
        let parts = combo.lowercased().split(separator: "+").map { $0.trimmingCharacters(in: .whitespaces) }.filter { !$0.isEmpty }
        if parts.isEmpty { return nil }
        if parts == ["win"] { return Plan(mods: ["cmd"], keys: [49]) }
        var mods: [String] = []
        var keys: [UInt16] = []
        for p in parts {
            if let m = modifiers[p] {
                if !mods.contains(m) { mods.append(m) }
            } else if let c = codes[p] {
                keys.append(c)
            } else {
                return nil
            }
        }
        return Plan(mods: mods, keys: keys)
    }

    /// Every key that is not a modifier, to notice that the person typed (never which letters).
    public static let typingCodes: [UInt16] = (0...126).filter { !(54...63).contains($0) }.map { UInt16($0) }
}
