import Foundation
import Security
import ShowMeCore

/// Settings in ~/Library/Application Support/ShowMe/settings.json. The key lives in the Keychain, never in the file.
final class Config {
    var lang = "en"
    var service = "gemini"   // "gemini" or "local"
    var model = ""
    var url = "http://127.0.0.1:11434/v1"
    var mode = "teach"       // "teach" or "do"
    var voice = true
    private(set) var key = ""

    static let quiet = CommandLine.arguments.contains("--quiet")

    static var dir: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? URL(fileURLWithPath: NSHomeDirectory()).appendingPathComponent("Library/Application Support")
        return base.appendingPathComponent("ShowMe", isDirectory: true)
    }
    static var file: URL { dir.appendingPathComponent("settings.json") }

    var ready: Bool { service == "local" ? !model.isEmpty : !key.isEmpty }
    var local: Bool { service == "local" }

    static func load() -> Config {
        let c = Config()
        if let d = try? Data(contentsOf: file), let o = (try? JSONSerialization.jsonObject(with: d)) as? [String: Any] {
            if let v = o["lang"] as? String, Words.codes.contains(v) { c.lang = v }
            if let v = o["service"] as? String, v == "gemini" || v == "local" { c.service = v }
            if let v = o["model"] as? String { c.model = v }
            if let v = o["url"] as? String, !v.isEmpty { c.url = v }
            if let v = o["mode"] as? String, v == "teach" || v == "do" { c.mode = v }
            if let v = o["voice"] as? Bool { c.voice = v }
        }
        c.key = Keychain.read()
        return c
    }

    func save() {
        let o: [String: Any] = ["lang": lang, "service": service, "model": model, "url": url, "mode": mode, "voice": voice]
        try? FileManager.default.createDirectory(at: Config.dir, withIntermediateDirectories: true)
        if let d = try? JSONSerialization.data(withJSONObject: o, options: [.prettyPrinted]) {
            try? d.write(to: Config.file, options: [.atomic])
        }
    }

    func setKey(_ v: String) {
        key = v.trimmingCharacters(in: .whitespacesAndNewlines)
        Keychain.write(key)
    }
}

/// The AI key, locked in the login Keychain of this Mac user.
enum Keychain {
    static let service = "com.vynoriq.showme"
    static let account = "ai-key"

    static func base() -> [String: Any] {
        [kSecClass as String: kSecClassGenericPassword,
         kSecAttrService as String: service,
         kSecAttrAccount as String: account]
    }

    static func read() -> String {
        var q = base()
        q[kSecReturnData as String] = true
        q[kSecMatchLimit as String] = kSecMatchLimitOne
        var out: CFTypeRef?
        guard SecItemCopyMatching(q as CFDictionary, &out) == errSecSuccess, let d = out as? Data else { return "" }
        return String(data: d, encoding: .utf8) ?? ""
    }

    static func write(_ v: String) {
        SecItemDelete(base() as CFDictionary)
        if v.isEmpty { return }
        var add = base()
        add[kSecValueData as String] = Data(v.utf8)
        SecItemAdd(add as CFDictionary, nil)
    }
}
