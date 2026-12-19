import AppKit
import ShowMeCore

/// Language, which AI, the key (kept in the Keychain), the model and speaking.
@MainActor
final class SettingsWindow: NSObject {
    let config: Config
    weak var bar: Bar?
    let window: NSWindow
    let lang: NSPopUpButton
    let service: NSPopUpButton
    let address: NSTextField
    let key: NSSecureTextField
    let model: NSTextField
    let speak: NSButton

    init(config: Config, bar: Bar) {
        self.config = config
        self.bar = bar
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 500, height: 520), styleMask: [.titled, .closable], backing: .buffered, defer: false)
        lang = NSPopUpButton(frame: .zero, pullsDown: false)
        service = NSPopUpButton(frame: .zero, pullsDown: false)
        address = NSTextField(string: "")
        key = NSSecureTextField(string: "")
        model = NSTextField(string: "")
        speak = NSButton(checkboxWithTitle: "Read each step aloud", target: nil, action: nil)
        super.init()
        build()
    }

    private func label(_ s: String) -> NSTextField {
        let l = NSTextField(labelWithString: s)
        l.font = .systemFont(ofSize: 12.5)
        l.textColor = .secondaryLabelColor
        return l
    }

    private func build() {
        window.title = "ShowMe Settings"
        window.isReleasedWhenClosed = false
        lang.addItems(withTitles: Words.names)
        service.addItems(withTitles: ["Google Gemini, free key", "AI on this Mac (Ollama) or another service"])

        let privacy = NSTextField(wrappingLabelWithString: "While a lesson runs, a picture of the window you are using and the names of its buttons go to the AI you chose. Nothing is sent before you ask. Close private windows first. Password text is never read.")
        privacy.font = .systemFont(ofSize: 12)
        privacy.textColor = .secondaryLabelColor
        privacy.preferredMaxLayoutWidth = 452

        let save = NSButton(title: "Save", target: self, action: #selector(saveClicked))
        save.keyEquivalent = "\r"
        save.bezelColor = markerColor
        let getKey = NSButton(title: "Get a free key", target: self, action: #selector(getKeyClicked))
        let permissions = NSButton(title: "Permissions", target: self, action: #selector(permissionsClicked))
        let buttons = NSStackView(views: [save, getKey, permissions])
        buttons.orientation = .horizontal
        buttons.spacing = 8

        let views: [NSView] = [
            label("Language"), lang,
            label("Which AI"), service,
            label("Address, only for an AI on this Mac or another service"), address,
            label("Key. It stays locked in the Keychain of this Mac"), key,
            label("Model, leave empty for " + Requests.defaultModel + ". A local model must be able to see pictures"), model,
            speak, privacy, buttons,
        ]
        let stack = NSStackView(views: views)
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 6
        stack.edgeInsets = NSEdgeInsets(top: 18, left: 24, bottom: 18, right: 24)
        for v in [lang, service, address, key, model] as [NSView] {
            v.widthAnchor.constraint(equalToConstant: 452).isActive = true
            stack.setCustomSpacing(14, after: v)
        }
        stack.setCustomSpacing(14, after: speak)
        stack.setCustomSpacing(14, after: privacy)
        window.contentView = stack
        let size = stack.fittingSize
        window.setContentSize(NSSize(width: 500, height: max(420, size.height)))
    }

    func open() {
        lang.selectItem(at: max(0, Words.codes.firstIndex(of: config.lang) ?? 0))
        service.selectItem(at: config.local ? 1 : 0)
        address.stringValue = config.url
        key.stringValue = ""
        key.placeholderString = config.key.isEmpty ? "Paste your key here" : "A key is saved. Paste a new one to change it"
        model.stringValue = config.model
        model.placeholderString = Requests.defaultModel
        speak.state = config.voice ? .on : .off
        window.center()
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    @objc func saveClicked() {
        let i = lang.indexOfSelectedItem
        config.lang = i >= 0 && i < Words.codes.count ? Words.codes[i] : "en"
        config.service = service.indexOfSelectedItem == 1 ? "local" : "gemini"
        let k = key.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        if !k.isEmpty { config.setKey(k) }
        config.model = model.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        let a = address.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        if !a.isEmpty { config.url = a }
        config.voice = speak.state == .on
        config.save()
        key.stringValue = ""
        window.orderOut(nil)
        bar?.settingsSaved()
        bar?.show()
    }

    @objc func getKeyClicked() {
        if let u = URL(string: "https://aistudio.google.com/apikey") { NSWorkspace.shared.open(u) }
    }

    @objc func permissionsClicked() {
        Permissions.explain()
    }
}
