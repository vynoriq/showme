import AppKit
import ApplicationServices
import ShowMeCore

/// ShowMe for Mac. Menu-bar app with a floating bar.
///   ShowMe            opens the bar (a second start only shows the open one)
///   ShowMe --mcp      MCP server over stdio for AI agents; passes calls to the open app
///   ShowMe --record   lets screen recorders see the marker and the bar
///   ShowMe --quiet    never speaks
@main
@MainActor
final class ShowMeApp: NSObject, NSApplicationDelegate {
    static var shared: ShowMeApp?
    var bar: Bar?
    var item: NSStatusItem?

    static func main() {
        let args = CommandLine.arguments
        if args.contains("--mcp") { exit(Bridge.runMcp()) }
        if args.contains("--record") { Overlay.hiddenFromCapture = false }
        if Bridge.isRunningElsewhere {
            _ = Bridge.send(#"{"cmd":"show"}"#)
            exit(0)
        }
        let app = NSApplication.shared
        let d = ShowMeApp()
        shared = d
        app.delegate = d
        app.setActivationPolicy(.accessory)
        app.run()
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        Bridge.serve()
        let b = Bar(config: Config.load())
        bar = b
        b.show()

        let it = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        it.button?.image = NSImage(systemSymbolName: "hand.point.up.left", accessibilityDescription: "ShowMe")
        it.button?.toolTip = "ShowMe"
        let menu = NSMenu()
        menu.addItem(withTitle: "Show ShowMe", action: #selector(showBar), keyEquivalent: "").target = self
        menu.addItem(withTitle: "Settings…", action: #selector(openSettings), keyEquivalent: ",").target = self
        menu.addItem(withTitle: "Permissions…", action: #selector(openPermissions), keyEquivalent: "").target = self
        menu.addItem(NSMenuItem.separator())
        menu.addItem(withTitle: "Quit ShowMe", action: #selector(quit), keyEquivalent: "q").target = self
        it.menu = menu
        item = it

        if !Permissions.ok { Permissions.explain() }
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }

    @objc func showBar() { bar?.show() }
    @objc func openSettings() { bar?.openSettings() }
    @objc func openPermissions() { Permissions.explain() }
    @objc func quit() { bar?.quit() }
}

/// The two Mac permissions ShowMe needs, with plain words about why.
@MainActor
enum Permissions {
    static var accessibility: Bool { AXIsProcessTrusted() }
    static var screen: Bool { CGPreflightScreenCaptureAccess() }
    static var ok: Bool { accessibility && screen }

    static func explain() {
        let a = NSAlert()
        a.messageText = ok ? "ShowMe has both permissions" : "ShowMe needs two permissions"
        a.informativeText = """
            Accessibility (\(accessibility ? "allowed" : "not allowed yet")): to read the names of buttons and fields in the window you are using, and, only in "Do it for me", to move the mouse and type. Password fields are never read.

            Screen Recording (\(screen ? "allowed" : "not allowed yet")): to take a picture of that window when you start a lesson. The picture goes only to the AI you chose in Settings.

            Turn ShowMe on in System Settings, Privacy & Security, then quit and open ShowMe again.
            """
        a.addButton(withTitle: "Open Accessibility")
        a.addButton(withTitle: "Open Screen Recording")
        a.addButton(withTitle: "Later")
        NSApp.activate(ignoringOtherApps: true)
        let r = a.runModal()
        if r == .alertFirstButtonReturn {
            _ = AXIsProcessTrustedWithOptions(["AXTrustedCheckOptionPrompt": true] as CFDictionary)
            open("x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility")
        } else if r == .alertSecondButtonReturn {
            if !screen { _ = CGRequestScreenCaptureAccess() }
            open("x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture")
        }
    }

    static func open(_ s: String) {
        if let u = URL(string: s) { NSWorkspace.shared.open(u) }
    }
}
