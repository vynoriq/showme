import Foundation
import CoreGraphics

/// One step chosen by the AI. Same fields as the Windows Step.
public struct Step: Equatable {
    public var done = false, ask = false, risky = false
    public var say = "", act = "", text = "", thing = ""
    public var id = 0, x = -1, y = -1

    public init() {}
    public init(act: String, say: String, text: String = "") {
        self.act = act
        self.say = say
        self.text = text
    }

    /// Reads the one JSON object in an answer. Returns nil when it cannot be used.
    public static func parse(_ t: String) -> Step? {
        guard let d = Json.object(in: t) else { return nil }
        func s(_ k: String) -> String { Json.string(d[k]) }
        func b(_ k: String) -> Bool { s(k).lowercased() == "true" }
        func n(_ k: String, _ e: Int) -> Int {
            guard let v = Double(s(k).trimmingCharacters(in: .whitespaces)), v.isFinite, abs(v) < 1_000_000_000 else { return e }
            return Int(v)
        }
        var r = Step()
        r.done = b("done")
        r.ask = b("ask")
        r.risky = b("risky")
        r.say = s("say").trimmingCharacters(in: .whitespacesAndNewlines)
        r.act = s("act").lowercased().trimmingCharacters(in: .whitespaces)
        r.text = s("text")
        r.thing = s("thing").trimmingCharacters(in: .whitespacesAndNewlines)
        r.id = n("id", 0)
        r.x = n("x", -1)
        r.y = n("y", -1)
        if r.say.isEmpty || (!r.done && !r.ask && r.act.isEmpty) { return nil }
        return r
    }
}

/// One thing on the screen the person can act on. Box is in global screen points, top-left origin.
public struct Item: Equatable {
    public var id: Int
    public var name: String
    public var kind: String
    public var box: CGRect
    public var secret: Bool
    public var focused: Bool

    public init(id: Int = 0, name: String, kind: String, box: CGRect, secret: Bool = false, focused: Bool = false) {
        self.id = id
        self.name = name
        self.kind = kind
        self.box = box
        self.secret = secret
        self.focused = focused
    }
}

/// What ShowMe saw: the front window, its things, short texts and an optional picture.
public final class Shot {
    public var texts: [String] = []
    public var items: [Item] = []
    public var title = ""
    public var app = ""
    public var pid: Int32 = 0
    public var area: CGRect = .zero
    public var jpeg: Data?

    public init() {}

    /// Changes when the screen changes. Used to notice a screen that is stuck.
    public var mark: String {
        let parts = items.map { $0.name + String(Int($0.box.minX)) + String(Int($0.box.minY)) } + texts
        return title + "#" + String(items.count) + "#" + String(parts.joined(separator: ",").hashValue)
    }
}

public struct BrainError: Error, LocalizedError {
    public let message: String
    public init(_ m: String) { message = m }
    public var errorDescription: String? { message }
}

public enum Json {
    public static func string(_ v: Any?) -> String {
        guard let v = v, !(v is NSNull) else { return "" }
        if let s = v as? String { return s }
        if let n = v as? NSNumber {
            if CFGetTypeID(n) == CFBooleanGetTypeID() { return n.boolValue ? "true" : "false" }
            return n.stringValue
        }
        return "\(v)"
    }

    /// The text from the first { to the last }, read as a JSON object.
    public static func object(in t: String) -> [String: Any]? {
        guard let a = t.firstIndex(of: "{"), let z = t.lastIndex(of: "}"), a < z else { return nil }
        let sub = String(t[a...z])
        guard let data = sub.data(using: .utf8) else { return nil }
        return (try? JSONSerialization.jsonObject(with: data)) as? [String: Any]
    }

    public static func text(_ o: Any) -> String {
        guard JSONSerialization.isValidJSONObject(o),
              let d = try? JSONSerialization.data(withJSONObject: o),
              let s = String(data: d, encoding: .utf8) else { return "{}" }
        return s
    }
}
