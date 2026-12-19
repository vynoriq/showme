import AppKit
import ShowMeCore

/// A floating panel that can take typing without taking the focus away from the program in front.
/// Esc in the bar is passed to `escAction` (a panel would close itself otherwise).
final class KeyPanel: NSPanel {
    weak var escTarget: AnyObject?
    var escAction: Selector?

    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }

    override func cancelOperation(_ sender: Any?) {
        if let a = escAction { NSApp.sendAction(a, to: escTarget, from: self) }
    }
}

/// The small bar at the bottom of the screen.
@MainActor
final class Bar: NSObject, CoachHost {
    let config: Config
    let voice: Voice
    let brain: Brain
    let overlay: Overlay
    let coach: Coach
    let panel: KeyPanel
    let card: NSView
    let info: NSTextField
    let input: NSTextField
    let mode: NSSegmentedControl
    let yes: NSButton
    let no: NSButton
    let nextButton: NSButton
    let stopButton: NSButton
    let mic: NSButton
    let gear: NSButton
    let close: NSButton
    let infoRow: NSStackView
    let mainRow: NSStackView

    private var sure: Bool?
    private var waitingSure = false
    private var answer: String?
    private var waitingAnswer = false
    private var acting = false
    private var settings: SettingsWindow?
    private var escAt = Date.distantPast
    private var escDown = false
    private var stopKeysDown = false
    private var micKeysDown = false
    private var watchTimer: Timer?

    static let width: CGFloat = 700

    init(config: Config) {
        self.config = config
        let v = Voice(config: config)
        let b = Brain(config: config)
        let o = Overlay()
        voice = v
        brain = b
        overlay = o
        coach = Coach(config: config, brain: b, voice: v, page: o)
        panel = KeyPanel(contentRect: NSRect(x: 0, y: 0, width: Bar.width, height: 120),
                         styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        card = NSView(frame: .zero)
        info = NSTextField(wrappingLabelWithString: "")
        input = NSTextField(string: "")
        mode = NSSegmentedControl(labels: ["", ""], trackingMode: .selectOne, target: nil, action: nil)
        yes = NSButton(title: "", target: nil, action: nil)
        no = NSButton(title: "", target: nil, action: nil)
        nextButton = NSButton(title: "", target: nil, action: nil)
        stopButton = NSButton(title: "", target: nil, action: nil)
        mic = Bar.icon("mic", "Speak (Control + Option + Space)")
        gear = Bar.icon("slider.horizontal.3", "Settings")
        close = Bar.icon("xmark", "Close ShowMe")
        infoRow = NSStackView(frame: .zero)
        mainRow = NSStackView(frame: .zero)
        super.init()
        coach.host = self
        build()
        repaint()
        busy(false)
        tell(config.ready ? "" : t("nokey"), acting: false)
        NotificationCenter.default.addObserver(self, selector: #selector(command(_:)), name: Bridge.command, object: nil)
        watchTimer = Timer.scheduledTimer(timeInterval: 0.04, target: self, selector: #selector(watch), userInfo: nil, repeats: true)
    }

    func t(_ k: String) -> String { Words.t(k, config.lang) }

    static func icon(_ symbol: String, _ tip: String) -> NSButton {
        let image = NSImage(systemSymbolName: symbol, accessibilityDescription: tip) ?? NSImage(size: NSSize(width: 18, height: 18))
        let b = NSButton(image: image, target: nil, action: nil)
        b.isBordered = false
        b.toolTip = tip
        b.contentTintColor = inkColor
        b.widthAnchor.constraint(equalToConstant: 32).isActive = true
        b.heightAnchor.constraint(equalToConstant: 32).isActive = true
        return b
    }

    private func build() {
        let actions: [(NSButton, Selector)] = [(yes, #selector(sayYes)), (no, #selector(sayNo)), (nextButton, #selector(pressNext)), (stopButton, #selector(halt)),
                                               (mic, #selector(listen)), (gear, #selector(openSettings)), (close, #selector(quit))]
        for (b, sel) in actions {
            b.target = self
            b.action = sel
        }
        for b in [yes, no, nextButton, stopButton] {
            b.bezelStyle = .rounded
            b.controlSize = .large
            b.isHidden = true
        }
        yes.bezelColor = markerColor

        info.font = .systemFont(ofSize: 15)
        info.textColor = inkColor
        info.preferredMaxLayoutWidth = 440
        info.setContentHuggingPriority(.defaultLow, for: .horizontal)
        info.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        infoRow.orientation = .horizontal
        infoRow.alignment = .centerY
        infoRow.spacing = 8
        for v in [info, yes, no, nextButton, stopButton] as [NSView] { infoRow.addArrangedSubview(v) }

        mode.target = self
        mode.action = #selector(modeChanged)
        mode.controlSize = .large
        input.font = .systemFont(ofSize: 16)
        input.bezelStyle = .roundedBezel
        input.controlSize = .large
        input.target = self
        input.action = #selector(go)
        input.setContentHuggingPriority(.defaultLow, for: .horizontal)
        mainRow.orientation = .horizontal
        mainRow.alignment = .centerY
        mainRow.spacing = 8
        for v in [mode, input, mic, gear, close] as [NSView] { mainRow.addArrangedSubview(v) }

        let stack = NSStackView(views: [infoRow, mainRow])
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 10
        stack.edgeInsets = NSEdgeInsets(top: 12, left: 14, bottom: 12, right: 14)
        stack.translatesAutoresizingMaskIntoConstraints = false

        card.wantsLayer = true
        card.layer?.backgroundColor = NSColor.white.cgColor
        card.layer?.cornerRadius = 16
        card.layer?.borderWidth = 1
        card.layer?.borderColor = NSColor.black.withAlphaComponent(0.13).cgColor
        card.translatesAutoresizingMaskIntoConstraints = false
        card.addSubview(stack)

        let root = NSView(frame: NSRect(x: 0, y: 0, width: Bar.width, height: 120))
        root.addSubview(card)
        NSLayoutConstraint.activate([
            card.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            card.topAnchor.constraint(equalTo: root.topAnchor),
            card.widthAnchor.constraint(equalToConstant: Bar.width),
            stack.leadingAnchor.constraint(equalTo: card.leadingAnchor),
            stack.trailingAnchor.constraint(equalTo: card.trailingAnchor),
            stack.topAnchor.constraint(equalTo: card.topAnchor),
            stack.bottomAnchor.constraint(equalTo: card.bottomAnchor),
            infoRow.widthAnchor.constraint(equalToConstant: Bar.width - 28),
            mainRow.widthAnchor.constraint(equalToConstant: Bar.width - 28),
        ])

        panel.contentView = root
        panel.escTarget = self
        panel.escAction = #selector(halt)
        panel.isFloatingPanel = true
        panel.level = .floating
        panel.hidesOnDeactivate = false
        panel.becomesKeyOnlyIfNeeded = false
        panel.isMovableByWindowBackground = true
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = true
        panel.isReleasedWhenClosed = false
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        if Overlay.hiddenFromCapture { panel.sharingType = .none } // the bar never shows up in the picture sent to the AI
        resize()
        if let s = NSScreen.main {
            let v = s.visibleFrame
            panel.setFrameOrigin(NSPoint(x: v.midX - Bar.width / 2, y: v.minY + 12))
        }
    }

    private func resize() {
        card.layoutSubtreeIfNeeded()
        let h = max(60, card.fittingSize.height)
        var f = panel.frame
        if abs(f.height - h) < 0.5 && abs(f.width - Bar.width) < 0.5 { return }
        f.size = NSSize(width: Bar.width, height: h) // the bottom edge stays where it is
        panel.setFrame(f, display: true)
    }

    func repaint() {
        mode.setLabel(t("teach"), forSegment: 0)
        mode.setLabel(t("do"), forSegment: 1)
        mode.selectedSegment = config.mode == "teach" ? 0 : 1
        yes.title = t("yes")
        no.title = t("no")
        nextButton.title = t("next")
        stopButton.title = t("stop")
        input.placeholderString = t("ask")
        let rtl = Words.rtl(config.lang)
        input.alignment = rtl ? .right : .left
        info.alignment = rtl ? .right : .left
        resize()
    }

    func show() {
        panel.orderFrontRegardless()
        panel.makeKey()
        panel.makeFirstResponder(input)
    }

    // ---- what the coach asks for

    func tell(_ s: String, acting: Bool) {
        info.stringValue = s
        self.acting = acting
        infoRow.isHidden = s.isEmpty && !coach.running
        nextButton.isHidden = !(coach.running && acting && !waitingSure && !waitingAnswer)
        resize()
    }

    func busy(_ b: Bool) {
        stopButton.isHidden = !b
        nextButton.isHidden = !(b && acting)
        yes.isHidden = true
        no.isHidden = true
        if b { infoRow.isHidden = false }
        resize()
    }

    func confirm(_ say: String) async -> Bool {
        sure = nil
        waitingSure = true
        tell(t("sure") + "  " + say, acting: false)
        yes.isHidden = false
        no.isHidden = false
        nextButton.isHidden = true
        resize()
        voice.say(t("sure"))
        while sure == nil && !Task.isCancelled { try? await Task.sleep(nanoseconds: 50_000_000) }
        waitingSure = false
        yes.isHidden = true
        no.isHidden = true
        resize()
        let r = sure ?? false
        sure = nil
        return r
    }

    func question(_ q: String) async -> String {
        answer = nil
        waitingAnswer = true
        tell(q, acting: false)
        input.stringValue = ""
        show()
        while answer == nil && !Task.isCancelled { try? await Task.sleep(nanoseconds: 50_000_000) }
        waitingAnswer = false
        let r = answer ?? ""
        answer = nil
        return r
    }

    /// Moves the bar away when the marker needs its place.
    func dodge(_ used: CGRect) {
        if !Screens.topLeft(panel.frame).intersects(used) { return }
        guard let s = Screens.screen(at: CGPoint(x: used.midX, y: used.midY)) else { return }
        let v = s.visibleFrame
        let w = panel.frame.width, h = panel.frame.height
        for y in [v.maxY - h - 4, v.minY + 4, v.midY - h / 2] {
            let f = NSRect(x: v.midX - w / 2, y: y, width: w, height: h)
            if !Screens.topLeft(f).intersects(used) {
                panel.setFrameOrigin(f.origin)
                return
            }
        }
    }

    func isOnBar(_ p: CGPoint) -> Bool { Screens.topLeft(panel.frame).contains(p) }

    // ---- buttons and keys

    @objc func sayYes() { sure = true }
    @objc func sayNo() { sure = false }
    @objc func pressNext() { coach.next() }

    @objc func halt() {
        sure = false
        answer = ""
        coach.stop()
        voice.hush()
        overlay.clear()
    }

    @objc func modeChanged() {
        config.mode = mode.selectedSegment == 1 ? "do" : "teach"
        config.save()
        show()
    }

    @objc func go() {
        let text = input.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        if text.isEmpty { return }
        input.stringValue = ""
        if waitingAnswer {
            answer = text
            return
        }
        run(text, teach: config.mode == "teach")
    }

    func run(_ goal: String, teach: Bool) { coach.begin(goal: goal, teach: teach) }

    /// Esc twice stops a lesson. Control + Option + S stops too, Control + Option + Space starts or ends speaking.
    @objc func watch() {
        let esc = Hands.keyDown(53)
        if coach.running && esc {
            if !escDown {
                escDown = true
                if Date().timeIntervalSince(escAt) < 0.6 { halt() }
                escAt = Date()
            }
        } else {
            escDown = false
        }
        let f = CGEventSource.flagsState(.combinedSessionState)
        let both = f.contains(.maskControl) && f.contains(.maskAlternate)
        let s = both && Hands.keyDown(1)
        if s && !stopKeysDown { halt() }
        stopKeysDown = s
        let space = both && Hands.keyDown(49)
        if space && !micKeysDown { listen() }
        micKeysDown = space
    }

    @objc func listen() {
        if !voice.recording {
            if config.local || config.key.isEmpty {
                tell(t("nokey"), acting: false)
                return
            }
            if coach.running && !waitingAnswer { halt() }
            if !voice.start() {
                tell("No microphone was found, or ShowMe may not use it. Check System Settings, Privacy, Microphone.", acting: false)
                return
            }
            mic.contentTintColor = markerColor
            tell(t("hear"), acting: false)
            return
        }
        mic.contentTintColor = inkColor
        guard let wav = voice.finish(), wav.count >= 9000 else {
            tell("", acting: false)
            return
        }
        tell("...", acting: false)
        Task { [weak self] in
            guard let self = self else { return }
            do {
                let heard = try await self.brain.hear(wav)
                if heard.isEmpty {
                    self.tell("", acting: false)
                    return
                }
                self.input.stringValue = heard
                self.go()
            } catch {
                self.tell(error.localizedDescription, acting: false)
            }
        }
    }

    @objc func openSettings() {
        if settings == nil { settings = SettingsWindow(config: config, bar: self) }
        settings?.open()
    }

    func settingsSaved() {
        repaint()
        tell(config.ready ? "" : t("nokey"), acting: false)
    }

    @objc func quit() {
        coach.stop()
        NSApp.terminate(nil)
    }

    /// Commands from other programs, through the bridge.
    @objc func command(_ n: Notification) {
        let u = n.userInfo ?? [:]
        let cmd = u["cmd"] as? String ?? ""
        let goal = u["goal"] as? String ?? ""
        let lang = u["lang"] as? String ?? ""
        if Words.codes.contains(lang) {
            config.lang = lang
            repaint()
        }
        switch cmd {
        case "teach", "do": run(goal, teach: cmd == "teach")
        case "stop": halt()
        case "next": coach.next()
        case "show": show()
        default: break
        }
    }
}
