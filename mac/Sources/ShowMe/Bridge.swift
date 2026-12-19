import Foundation
import ShowMeCore

/// What a lesson is doing right now. Read by other programs through the bridge.
final class Status: @unchecked Sendable {
    static let shared = Status()
    private let lock = NSLock()
    private var running = false
    private var now = ""
    private var result = "idle"

    func set(running r: Bool? = nil, now n: String? = nil, result x: String? = nil) {
        lock.lock()
        defer { lock.unlock() }
        if let r = r { running = r }
        if let n = n { now = n }
        if let x = x { result = x }
    }

    func read() -> (running: Bool, now: String, result: String) {
        lock.lock()
        defer { lock.unlock() }
        return (running, now, result)
    }
}

/// Other programs of the same Mac user (a voice assistant, an AI agent) can ask for a lesson here.
/// Same JSON commands as the named pipe on Windows: teach, do, stop, next, show, status, look.
enum Bridge {
    static let portName = "com.vynoriq.showme.port" as CFString
    static let command = Notification.Name("ShowMeCommand")
    static var port: CFMessagePort?
    static let notOpen = #"{"ok":false,"error":"ShowMe is not open"}"#

    static var isRunningElsewhere: Bool { CFMessagePortCreateRemote(nil, portName) != nil }

    static func serve() {
        var ctx = CFMessagePortContext(version: 0, info: nil, retain: nil, release: nil, copyDescription: nil)
        var free: DarwinBoolean = false
        guard let p = CFMessagePortCreateLocal(nil, portName, bridgeCallback, &ctx, &free) else { return }
        port = p
        let source = CFMessagePortCreateRunLoopSource(nil, p, 0)
        CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
    }

    static func send(_ json: String) -> String {
        guard let remote = CFMessagePortCreateRemote(nil, portName) else { return notOpen }
        var reply: Unmanaged<CFData>?
        let rc = CFMessagePortSendRequest(remote, 0, Data(json.utf8) as CFData, 2.5, 30, CFRunLoopMode.defaultMode.rawValue, &reply)
        guard rc == kCFMessagePortSuccess, let r = reply?.takeRetainedValue() else { return notOpen }
        return String(data: r as Data, encoding: .utf8) ?? notOpen
    }

    /// Runs on the main thread (the port is on the main run loop).
    static func answer(_ line: String) -> String {
        guard let q = Json.object(in: line) else { return reply(["ok": false, "error": "not JSON"]) }
        let cmd = q["cmd"] as? String ?? ""
        let goal = (q["goal"] as? String ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        let lang = q["lang"] as? String ?? ""
        switch cmd {
        case "teach", "do":
            if goal.isEmpty { return reply(["ok": false, "error": "goal is missing"]) }
            post(cmd, goal, lang)
            return reply(["ok": true])
        case "stop", "next", "show":
            post(cmd, goal, lang)
            return reply(["ok": true])
        case "status":
            let s = Status.shared.read()
            let r: [String: Any] = ["ok": true, "running": s.running, "step": s.now, "result": s.result]
            return reply(r)
        case "look":
            let s = Eyes.look(picture: false)
            let things: [[String: Any]] = s.items.map { i -> [String: Any] in
                ["id": i.id, "kind": i.kind, "name": i.secret ? "password box" : i.name,
                 "x": Int(i.box.minX), "y": Int(i.box.minY), "w": Int(i.box.width), "h": Int(i.box.height)]
            }
            let r: [String: Any] = ["ok": true, "app": s.app, "window": s.title, "texts": s.texts, "things": things]
            return reply(r)
        default:
            return reply(["ok": false, "error": "unknown command"])
        }
    }

    static func reply(_ o: [String: Any]) -> String { Json.text(o) }

    /// Hands the command to the bar on the main thread.
    static func post(_ cmd: String, _ goal: String, _ lang: String) {
        DispatchQueue.main.async {
            NotificationCenter.default.post(name: command, object: nil, userInfo: ["cmd": cmd, "goal": goal, "lang": lang])
        }
    }

    /// `ShowMe --mcp`: reads JSON-RPC lines on stdin, answers on stdout.
    static func runMcp() -> Int32 {
        while let line = readLine(strippingNewline: true) {
            if let out = Mcp.handle(line, send: send) {
                FileHandle.standardOutput.write(Data((out + "\n").utf8))
            }
        }
        return 0
    }
}

private func bridgeCallback(_ port: CFMessagePort?, _ id: Int32, _ data: CFData?, _ info: UnsafeMutableRawPointer?) -> Unmanaged<CFData>? {
    let line = data.flatMap { String(data: $0 as Data, encoding: .utf8) } ?? ""
    let out = Bridge.answer(line)
    return Unmanaged.passRetained(Data(out.utf8) as CFData)
}
