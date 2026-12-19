import Foundation
import ShowMeCore

/// Looks at the screen and picks exactly one next step. Gemini with the person's own key,
/// or any OpenAI-compatible server (Ollama on this Mac, for example).
@MainActor
final class Brain {
    let config: Config
    init(config: Config) { self.config = config }

    var model: String { config.model.isEmpty ? Requests.defaultModel : config.model }

    func next(goal: String, past: [String], shot: Shot, teach: Bool) async throws -> Step {
        let t = try await ask(rules: Prompts.rules(lang: config.lang, teach: teach),
                              text: Prompts.next(goal: goal, past: past, shot: shot, lang: config.lang),
                              data: shot.jpeg, mime: "image/jpeg")
        guard let r = Step.parse(t) else { throw BrainError("The AI gave an answer that could not be read. Please try again.") }
        return Prompts.unshift(r)
    }

    /// A second look before a lesson ends. Empty when the goal is reached, else what is missing.
    func check(goal: String, shot: Shot) async throws -> String {
        let t = try await ask(rules: Prompts.checkRules, text: Prompts.checkText(goal: goal, shot: shot),
                              data: shot.jpeg, mime: "image/jpeg", json: true, plain: false, verdict: true)
        return Prompts.verdict(t)
    }

    /// Turns a voice recording into the words the person said.
    func hear(_ wav: Data) async throws -> String {
        if config.local { throw BrainError("Voice needs a Gemini key. Please type instead.") }
        let t = try await ask(rules: Prompts.hearRules(lang: config.lang), text: "Write it down.", data: wav, mime: "audio/wav", json: false)
        return t.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    func ask(rules: String, text: String, data: Data?, mime: String, json: Bool = true, plain: Bool = false, verdict: Bool = false) async throws -> String {
        let local = config.local
        guard let req = Requests.make(local: local, address: config.url, key: config.key, model: model, rules: rules, text: text,
                                      data: data, mime: mime, json: json, plain: plain, verdict: verdict) else {
            throw BrainError("The address of the AI is not valid. Check it in Settings.")
        }
        let payload = try req.data()
        var status = 0
        var body = Data()
        // the free service is sometimes busy or stuck, so a Gemini request gets three short tries
        let last = local ? 1 : 3
        var go = 1
        while true {
            var again = false
            var r = URLRequest(url: req.url)
            r.httpMethod = "POST"
            r.httpBody = payload
            r.timeoutInterval = local ? 180 : 25
            for (k, v) in req.headers { r.setValue(v, forHTTPHeaderField: k) }
            do {
                let (d, resp) = try await URLSession.shared.data(for: r)
                body = d
                status = (resp as? HTTPURLResponse)?.statusCode ?? 0
                again = status >= 500
            } catch {
                if Task.isCancelled { throw CancellationError() }
                if go >= last {
                    throw BrainError(local ? "The local AI is not running. Start it and try again." : "No answer from Gemini. Check the internet and try again.")
                }
                again = true
            }
            if !again || go >= last { break }
            try await Task.sleep(nanoseconds: UInt64(go) * 1_500_000_000)
            go += 1
        }
        let s = String(data: body, encoding: .utf8) ?? ""
        // some models do not know the strict answer format, so ask once more without it
        if Requests.retryPlain(status: status, body: s, json: json, plain: plain) {
            return try await ask(rules: rules, text: text, data: data, mime: mime, json: true, plain: true, verdict: verdict)
        }
        if !(200...299).contains(status) { throw BrainError(Requests.errorText(status: status, body: s, model: model)) }
        return try Requests.answer(local: local, data: body, json: json)
    }
}
