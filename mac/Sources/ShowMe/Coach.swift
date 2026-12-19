import AppKit
import ApplicationServices
import ShowMeCore

/// The bar, as the coach sees it.
@MainActor
protocol CoachHost: AnyObject {
    func tell(_ s: String, acting: Bool)
    func busy(_ b: Bool)
    func confirm(_ say: String) async -> Bool
    func question(_ q: String) async -> String
    func dodge(_ used: CGRect)
    func isOnBar(_ p: CGPoint) -> Bool
}

/// Runs a lesson: look, show one step, wait until the person did it (or do it), look again.
@MainActor
final class Coach {
    let config: Config
    let brain: Brain
    let voice: Voice
    let page: Overlay
    weak var host: CoachHost?

    private var task: Task<Void, Never>?
    private var serial = 0
    private var nextPressed = false
    private var numbered: Shot?

    init(config: Config, brain: Brain, voice: Voice, page: Overlay) {
        self.config = config
        self.brain = brain
        self.voice = voice
        self.page = page
    }

    var running: Bool { task != nil }
    func t(_ k: String) -> String { Words.t(k, config.lang) }
    func stop() { task?.cancel() }
    func next() { nextPressed = true }

    static func sleep(_ ms: Int) async throws { try await Task.sleep(nanoseconds: UInt64(ms) * 1_000_000) }

    func begin(goal: String, teach: Bool) {
        task?.cancel()
        serial += 1
        let mine = serial
        task = Task { [weak self] in
            await self?.run(goal: goal, teach: teach, mine: mine)
        }
    }

    private func run(goal: String, teach: Bool, mine: Int) async {
        host?.busy(true)
        Status.shared.set(running: true, now: "", result: "running")
        var end = t("stopped")
        var result = "stopped"
        do {
            if let r = try await simple(goal, teach) { end = r } else { end = try await guided(goal, teach) }
            result = "done"
            voice.say(end)
        } catch let e as BrainError {
            end = e.message
            result = "error: " + e.message
        } catch {
            if Task.isCancelled || error is CancellationError {
                end = t("stopped")
                result = "stopped"
                voice.hush()
            } else {
                end = "Something went wrong: " + error.localizedDescription
                result = "error: " + error.localizedDescription
            }
        }
        guard mine == serial else { return } // a newer lesson took over
        page.clear()
        task = nil
        Status.shared.set(running: false, result: result)
        host?.busy(false)
        host?.tell(end, acting: false)
    }

    // ---- with the AI

    private func guided(_ goal: String, _ teach: Bool) async throws -> String {
        if !config.ready { throw BrainError(t("nokey")) }
        if !AXIsProcessTrusted() { throw BrainError("ShowMe needs the Accessibility permission. Open the ShowMe menu and choose Permissions.") }
        var past: [String] = []
        var same = ""
        var again = 0
        var checks = 0
        for n in 1...40 {
            try Task.checkCancellation()
            host?.tell(t("look"), acting: false)
            page.clear() // the marker never goes into the picture
            let shot = Eyes.look(picture: true)
            if shot.jpeg == nil { throw BrainError("ShowMe could not take a picture of the screen. Allow Screen Recording for ShowMe in System Settings, then open ShowMe again.") }
            var s = try await brain.next(goal: goal, past: past, shot: shot, teach: teach)
            if s.done {
                var miss = ""
                if checks < 4 { miss = try await brain.check(goal: goal, shot: shot) }
                checks += 1
                if miss.isEmpty { return s.say }
                past.append("NOT DONE yet. " + miss + ". Choose the next step, not done.")
                continue
            }
            if s.ask {
                voice.say(s.say)
                Status.shared.set(result: "waiting for an answer: " + s.say)
                let a = await host?.question(s.say) ?? ""
                Status.shared.set(result: "running")
                try Task.checkCancellation()
                past.append("You asked: " + s.say + " The person answered: " + a)
                continue
            }
            var item: Item? = s.id > 0 ? shot.items.first(where: { $0.id == s.id }) : nil
            let sameName = item.map { $0.name.caseInsensitiveCompare(s.thing) == .orderedSame } ?? false
            if !s.thing.isEmpty && !sameName {
                let named = shot.items.filter { $0.name.caseInsensitiveCompare(s.thing) == .orderedSame }
                if named.count == 1 { item = named[0] }
            }
            var box: CGRect? = item?.box
            if box == nil && s.act.contains("click") {
                if s.x < 0 || s.y < 0 || s.x > 1000 || s.y > 1000 {
                    past.append("Step not possible: no such thing on the screen. Choose another.")
                    again += 1
                    if again > 3 { throw BrainError("I could not find the next step on this screen.") }
                    continue
                }
                let x = Double(shot.area.minX) + Double(s.x) * Double(shot.area.width) / 1000
                let y = Double(shot.area.minY) + Double(s.y) * Double(shot.area.height) / 1000
                box = CGRect(x: x - 22, y: y - 16, width: 44, height: 32)
            }
            if s.act == "type", let i = item, ["button", "link", "tab", "menu"].contains(i.kind) { s.act = "click" }
            let key = s.act + String(s.id) + s.text + String(s.x) + String(s.y) + shot.mark
            if key == same {
                again += 1
                if again >= 3 { throw BrainError("The screen is not changing, so I stopped.") }
            } else {
                again = 0
            }
            same = key
            let did = try await perform(s, item, box, shot, n, teach)
            let typed = s.act == "type" || s.act == "key" ? " \"" + s.text + "\"" : ""
            past.append(String(n) + ". " + s.act + " " + (item?.name ?? "") + typed + ": " + did)
        }
        return t("stopped")
    }

    // ---- one step

    private func perform(_ s: Step, _ item: Item?, _ box: CGRect?, _ shot: Shot, _ n: Int, _ teach: Bool) async throws -> String {
        if s.act == "wait" { try await Coach.sleep(1500); return "waited" }
        let secret = s.act == "type" && (item?.secret == true || shot.items.contains(where: { $0.secret && $0.focused }))
        let say = secret ? t("secret") : s.say
        let hint = secret ? "" : (s.act == "type" ? s.text : (s.act == "key" ? Prompts.keyHint(s.text) : ""))
        let used = page.point(target: box, window: shot.area, say: say, key: hint, step: n, lang: config.lang)
        host?.dodge(used)
        Status.shared.set(now: String(n) + ". " + s.act + " " + (item?.name ?? "") + " | " + say)
        host?.tell(say, acting: teach || secret)
        voice.say(say)
        nextPressed = false
        if teach || secret { return try await wait(secret ? "secret" : s.act, s.text, box, shot) }

        if Safety.risky(s, itemName: item?.name) {
            Status.shared.set(result: "waiting for yes")
            var ask = say
            if let name = item?.name, !name.isEmpty, say.range(of: name, options: .caseInsensitive) == nil { ask += "  (" + name + ")" }
            let yes = await host?.confirm(ask) ?? false
            Status.shared.set(result: "running")
            if !yes {
                try Task.checkCancellation()
                page.clear()
                return "the person said no to this step"
            }
        }
        try await Coach.sleep(650)
        if shot.pid != 0, NSWorkspace.shared.frontmostApplication?.processIdentifier != shot.pid,
           let app = NSRunningApplication(processIdentifier: shot.pid) {
            app.activate(options: [])
            try await Coach.sleep(150)
        }
        var p = Hands.cursor
        if let b = box, s.act != "key" {
            p = Coach.center(b, item)
            // only click when the thing is really on top, not hidden behind another window
            let top = Eyes.pidAt(p)
            if top != shot.pid && top != Eyes.me {
                page.clear()
                return "another window is covering it, so nothing was clicked"
            }
            await Hands.glide(to: p)
            try Task.checkCancellation()
            let c = Hands.cursor
            if abs(c.x - p.x) + abs(c.y - p.y) > 12 {
                page.clear()
                throw BrainError("You moved the mouse, so I stopped.")
            }
        }
        var r = "done by you"
        switch s.act {
        case "click": Hands.click(at: p, twice: false, right: false)
        case "doubleclick": Hands.click(at: p, twice: true, right: false)
        case "rightclick": Hands.click(at: p, twice: false, right: true)
        case "scroll_down": Hands.wheel(down: true)
        case "scroll_up": Hands.wheel(down: false)
        case "type":
            if box != nil && item?.focused != true {
                Hands.click(at: p, twice: false, right: false)
                try await Coach.sleep(150)
            }
            for _ in 0..<12 {
                if Eyes.canType().ok { break }
                try await Coach.sleep(120)
            }
            let c = Eyes.canType()
            if !c.ok {
                r = "the cursor is not in a text box, so nothing was typed. Click a text box first, or click the buttons"
            } else if c.secret {
                r = "this is a password box, the person must type it"
            } else if Eyes.wouldErase() {
                r = "some text is selected and typing would erase it, so nothing was typed"
            } else {
                await Hands.type(s.text)
            }
        case "key":
            if !Hands.keys(s.text) { r = "these keys are not known" }
        default:
            r = "unknown step"
        }
        try Task.checkCancellation()
        page.clear()
        try await settle()
        return r
    }

    static func center(_ b: CGRect, _ i: Item?) -> CGPoint {
        if let i = i, i.kind == "document" || i.box.height > 300 {
            return CGPoint(x: b.minX + min(b.width / 2, 200), y: b.minY + min(b.height / 2, 90))
        }
        return CGPoint(x: b.midX, y: b.midY)
    }

    /// Waits until the screen stops changing.
    private func settle() async throws {
        var a = ""
        for i in 0..<7 {
            try await Coach.sleep(i == 0 ? 450 : 260)
            let b = Eyes.look(picture: false).mark
            if b == a { return }
            a = b
        }
    }

    // ---- Teach me: wait for the person. It only notices that a key was pressed, never which letters were typed.

    private func wait(_ act: String, _ text: String, _ box: CGRect?, _ shot: Shot) async throws -> String {
        var was = true
        var typed = 0
        var quiet = Date.distantFuture
        var held = Set<UInt16>()
        let want: Keys.Plan? = act == "key" ? Keys.plan(text) : nil
        var combo = false
        while true {
            try await Coach.sleep(14)
            if nextPressed {
                nextPressed = false
                try await settle()
                return "the person says it is done"
            }
            let now = Hands.buttonDown(right: act == "rightclick")
            if now && !was {
                let p = Hands.cursor
                if !(host?.isOnBar(p) ?? false), act.contains("click"), let b0 = box {
                    let b = b0.insetBy(dx: -10, dy: -10)
                    if act == "doubleclick" { try await Coach.sleep(350) }
                    try await Coach.sleep(120)
                    page.clear()
                    if b.contains(p) { try await settle(); return "done" }
                    host?.tell(t("other"), acting: true)
                    try await settle()
                    let hit = shot.items.filter { $0.box.contains(p) }.min(by: { $0.box.width * $0.box.height < $1.box.width * $1.box.height })
                    let what = hit.map { "\"" + $0.name + "\"" } ?? "somewhere else"
                    return "NOT DONE. The person clicked " + what + " by mistake. Undo that mistake first, then do this step"
                }
            }
            was = now
            if act == "type" || act == "secret" {
                for v in Keys.typingCodes {
                    if Hands.keyDown(v) {
                        if held.insert(v).inserted { typed += 1; quiet = Date() }
                    } else {
                        held.remove(v)
                    }
                }
                let need = act == "secret" ? 3 : max(1, min(text.count * 2 / 3, 12))
                if typed >= need && Date().timeIntervalSince(quiet) > 1.1 {
                    page.clear()
                    return "the person typed something"
                }
            }
            if act == "key", let w = want {
                if Hands.held(w) {
                    combo = true
                } else if combo {
                    page.clear()
                    try await settle()
                    return "done"
                }
            }
            if act.hasPrefix("scroll") && box == nil && Hands.keyDown(121) { try await settle(); return "done" }
        }
    }

    // ---- short commands that need no AI

    private func simple(_ goal: String, _ teach: Bool) async throws -> String? {
        guard let cmd = SimpleCommand.parse(goal, teach: teach) else { return nil }
        switch cmd {
        case .numbers:
            let s = Eyes.look(picture: false)
            page.numbers(s)
            host?.tell("Say or type: click 5", acting: false)
            numbered = s
            try await Coach.sleep(12000)
            return "Say or type: click 5"
        case .scroll(let down):
            let s = Eyes.look(picture: false)
            if let app = NSRunningApplication(processIdentifier: s.pid) { app.activate(options: []) }
            await Hands.glide(to: CGPoint(x: s.area.midX, y: s.area.midY))
            Hands.wheel(down: down)
            return t("done")
        case .open(let name):
            Hands.keys("cmd+space")
            try await Coach.sleep(700)
            for _ in 0..<12 {
                if Eyes.canType().ok { break }
                try await Coach.sleep(120)
            }
            let c = Eyes.canType()
            if !c.ok || c.secret { throw BrainError("Spotlight did not open, so nothing was typed.") }
            await Hands.type(name)
            try await Coach.sleep(900)
            Hands.keys("enter")
            return t("done")
        case .click(let w):
            let s: Shot
            let i: Item?
            if let id = Int(w), let nb = numbered {
                s = nb
                i = nb.items.first(where: { $0.id == id })
            } else {
                s = Eyes.look(picture: false)
                i = s.items.filter { $0.name.range(of: w, options: .caseInsensitive) != nil }.min(by: { $0.name.count < $1.name.count })
            }
            numbered = nil
            guard let it = i else { return nil }
            _ = try await perform(Step(act: "click", say: it.name), it, it.box, s, 0, false)
            return t("done")
        }
    }
}
