import Foundation

/// `ShowMe --mcp`: a small MCP server over stdio. Each tool call is passed to the open app.
public enum Mcp {
    public static let names = ["teach", "do", "look", "status", "stop"]
    public static let version = "0.1.0"

    public static var tools: [[String: Any]] {
        func tool(_ n: String, _ d: String, _ props: [String: Any], _ req: [String]) -> [String: Any] {
            let schema: [String: Any] = ["type": "object", "properties": props, "required": req]
            return ["name": n, "description": d, "inputSchema": schema]
        }
        let goalField: [String: Any] = ["type": "string", "description": "What the person wants to get done, in plain words"]
        let goal: [String: Any] = ["goal": goalField]
        let none: [String: Any] = [:]
        return [
            tool("teach", "Show the person, step by step on their own screen, how to do something. They do the clicking.", goal, ["goal"]),
            tool("do", "Do a task on the person's screen. Risky steps still wait for their Yes in the app.", goal, ["goal"]),
            tool("look", "List the buttons, fields and links in the window the person is using.", none, []),
            tool("status", "Say if a lesson is running and how the last one ended.", none, []),
            tool("stop", "Stop the lesson.", none, []),
        ]
    }

    /// Answers one JSON-RPC line. `send` passes a command to the app and returns its JSON answer.
    /// Returns nil for notifications and lines that are not JSON.
    public static func handle(_ line: String, send: (String) -> String) -> String? {
        guard let data = line.data(using: .utf8),
              let q = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any],
              let id = q["id"] else { return nil }
        let method = q["method"] as? String ?? ""
        let ps = q["params"] as? [String: Any]
        var result: [String: Any]? = nil
        var error: [String: Any]? = nil
        switch method {
        case "initialize":
            let version: Any = ps?["protocolVersion"] ?? "2025-06-18"
            let empty: [String: Any] = [:]
            let caps: [String: Any] = ["tools": empty]
            let info: [String: Any] = ["name": "showme", "version": Mcp.version]
            let r: [String: Any] = ["protocolVersion": version, "capabilities": caps, "serverInfo": info]
            result = r
        case "ping":
            result = [:]
        case "tools/list":
            let r: [String: Any] = ["tools": tools]
            result = r
        case "tools/call":
            let n = ps?["name"] as? String ?? ""
            let args = ps?["arguments"] as? [String: Any]
            if names.contains(n) {
                let goal = args?["goal"] as? String ?? ""
                let ask: [String: Any] = ["cmd": n, "goal": goal]
                let answer = send(Json.text(ask))
                let text: [String: Any] = ["type": "text", "text": answer]
                let r: [String: Any] = ["content": [text], "isError": answer.contains("\"ok\":false")]
                result = r
            } else {
                let e: [String: Any] = ["code": -32602, "message": "unknown tool"]
                error = e
            }
        default:
            let e: [String: Any] = ["code": -32601, "message": "unknown method"]
            error = e
        }
        var r: [String: Any] = ["jsonrpc": "2.0", "id": id]
        if let e = error { r["error"] = e } else { r["result"] = result ?? [String: Any]() }
        return Json.text(r)
    }
}
