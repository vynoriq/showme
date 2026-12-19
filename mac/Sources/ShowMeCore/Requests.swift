import Foundation

/// A web request to the AI, ready to send.
public struct AIRequest {
    public var url: URL
    public var headers: [String: String]
    public var body: [String: Any]

    public func data() throws -> Data { try JSONSerialization.data(withJSONObject: body) }
}

/// Builds the requests for Gemini or for an OpenAI-compatible server (Ollama, LM Studio, ...)
/// and reads their answers. Same format as Brain.cs on Windows.
public enum Requests {
    public static var google = "https://generativelanguage.googleapis.com/v1beta/models/" // tests can point this at a stand-in
    public static let defaultModel = "gemini-3.5-flash-lite"
    public static let acts = ["click", "doubleclick", "rightclick", "type", "key", "scroll_down", "scroll_up", "wait"]

    static let unreserved = CharacterSet(charactersIn: "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._~")

    /// The strict answer shape for an OpenAI-compatible server.
    public static var stepShape: [String: Any] {
        let str: [String: Any] = ["type": "string"]
        let bool: [String: Any] = ["type": "boolean"]
        let int: [String: Any] = ["type": "integer"]
        let act: [String: Any] = ["type": "string", "enum": acts]
        let props: [String: Any] = ["see": str, "done": bool, "ask": bool, "act": act, "thing": str, "id": int,
                                    "say": str, "x": int, "y": int, "text": str, "risky": bool]
        let required: [String] = ["see", "done", "ask", "act", "thing", "id", "say", "x", "y", "text", "risky"]
        return ["type": "object", "additionalProperties": false, "required": required, "properties": props]
    }

    public static var verdictShape: [String: Any] {
        let str: [String: Any] = ["type": "string"]
        let bool: [String: Any] = ["type": "boolean"]
        let props: [String: Any] = ["must": str, "shows": str, "reached": bool, "missing": str]
        let required: [String] = ["must", "shows", "reached", "missing"]
        return ["type": "object", "additionalProperties": false, "required": required, "properties": props]
    }

    /// The answer shape in Gemini's own schema words.
    public static var geminiShape: [String: Any] {
        func t(_ x: String) -> [String: Any] { ["type": x] }
        let act: [String: Any] = ["type": "STRING", "enum": acts]
        let props: [String: Any] = ["see": t("STRING"), "done": t("BOOLEAN"), "ask": t("BOOLEAN"), "act": act, "thing": t("STRING"),
                                    "id": t("INTEGER"), "say": t("STRING"), "x": t("INTEGER"), "y": t("INTEGER"), "text": t("STRING"), "risky": t("BOOLEAN")]
        let required: [String] = ["see", "done", "ask", "act", "id", "say", "risky"]
        let order: [String] = ["see", "done", "ask", "act", "thing", "id", "say", "x", "y", "text", "risky"]
        return ["type": "OBJECT", "properties": props, "required": required, "propertyOrdering": order]
    }

    /// json: ask for a JSON answer. plain: without the strict shape (some models do not know it). verdict: the second-look shape.
    public static func make(local: Bool, address: String, key: String, model: String, rules: String, text: String,
                            data: Data?, mime: String, json: Bool = true, plain: Bool = false, verdict: Bool = false) -> AIRequest? {
        let b64 = data?.base64EncodedString()
        if local {
            var a = address.trimmingCharacters(in: .whitespaces)
            while a.hasSuffix("/") { a.removeLast() }
            guard let url = URL(string: a + "/chat/completions") else { return nil }
            var parts: [[String: Any]] = [["type": "text", "text": text]]
            if let b = b64 {
                let image: [String: Any] = ["url": "data:" + mime + ";base64," + b]
                parts.append(["type": "image_url", "image_url": image])
            }
            let system: [String: Any] = ["role": "system", "content": rules]
            let user: [String: Any] = ["role": "user", "content": parts]
            var o: [String: Any] = ["model": model, "temperature": 0.1, "stream": false, "messages": [system, user]]
            if json && !plain {
                let schema: [String: Any] = ["name": "step", "strict": true, "schema": verdict ? verdictShape : stepShape]
                let format: [String: Any] = ["type": "json_schema", "json_schema": schema]
                o["response_format"] = format
                o["reasoning_effort"] = "none"
            }
            var h: [String: String] = ["Content-Type": "application/json"]
            if !key.isEmpty { h["Authorization"] = "Bearer " + key }
            return AIRequest(url: url, headers: h, body: o)
        }
        let name = model.addingPercentEncoding(withAllowedCharacters: unreserved) ?? model
        guard let url = URL(string: google + name + ":generateContent") else { return nil }
        var parts: [[String: Any]] = []
        if let b = b64 {
            let inline: [String: Any] = ["mimeType": mime, "data": b]
            parts.append(["inlineData": inline])
        }
        parts.append(["text": text])
        var cfg: [String: Any] = ["temperature": 0.1]
        if json && verdict {
            cfg["responseMimeType"] = "application/json"
        } else if json && !plain {
            cfg["responseMimeType"] = "application/json"
            cfg["responseSchema"] = geminiShape
        }
        let rulePart: [String: Any] = ["text": rules]
        let system: [String: Any] = ["parts": [rulePart]]
        let content: [String: Any] = ["role": "user", "parts": parts]
        let body: [String: Any] = ["systemInstruction": system, "contents": [content], "generationConfig": cfg]
        return AIRequest(url: url, headers: ["Content-Type": "application/json", "x-goog-api-key": key], body: body)
    }

    /// The text of the answer. Throws when a JSON answer was expected and there is none.
    public static func answer(local: Bool, data: Data, json: Bool) throws -> String {
        let d = (try? JSONSerialization.jsonObject(with: data)) as? [String: Any]
        if let d = d {
            if local {
                if let ch = d["choices"] as? [[String: Any]], let m = ch.first?["message"] as? [String: Any], let c = m["content"] as? String {
                    return c
                }
            } else if let cs = d["candidates"] as? [[String: Any]], let c = cs.first?["content"] as? [String: Any],
                      let ps = c["parts"] as? [[String: Any]] {
                return ps.filter { $0["text"] != nil && $0["thought"] == nil }.compactMap { $0["text"] as? String }.joined()
            }
        }
        if !json { return "" }
        throw BrainError("The AI gave no answer. Please try again.")
    }

    /// Should a 400 answer be tried once more without the strict shape?
    public static func retryPlain(status: Int, body: String, json: Bool, plain: Bool) -> Bool {
        status == 400 && json && !plain && !body.contains("API key")
    }

    public static func errorText(status c: Int, body s: String, model: String) -> String {
        if c == 429 { return "The free Gemini limit is used up for now. Wait a minute and try again." }
        if (c == 400 && s.contains("API key")) || c == 401 || c == 403 { return "Gemini did not accept the key. Check it in Settings." }
        if c == 404 { return "The model \"" + model + "\" was not found. Check it in Settings." }
        return "The AI service is busy (\(c)). Please try again."
    }
}
