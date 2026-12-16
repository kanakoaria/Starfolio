import AppKit
import SwiftUI

final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private var status: NSStatusItem!
    private var window: NSWindow!
    private var overlay: Overlay?
    private let desk = Desk()

    func applicationDidFinishLaunching(_ notification: Notification) {
        let main = NSMenu()
        let app = main.addItem(withTitle: "星笺", action: nil, keyEquivalent: "")
        app.submenu = NSMenu()
        app.submenu?.addItem(withTitle: "打开星笺", action: #selector(showDesk), keyEquivalent: "1").target = self
        app.submenu?.addItem(withTitle: "隐藏星笺", action: #selector(NSApplication.hide(_:)), keyEquivalent: "h")
        app.submenu?.addItem(withTitle: "退出星笺", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        let edit = main.addItem(withTitle: "编辑", action: nil, keyEquivalent: "")
        edit.submenu = NSMenu(title: "编辑")
        for (name, command, key) in [("撤销","undo:","z"), ("重做","redo:","Z"), ("剪切","cut:","x"),
                                      ("拷贝","copy:","c"), ("粘贴","paste:","v"), ("全选","selectAll:","a")] {
            edit.submenu?.addItem(withTitle: name, action: NSSelectorFromString(command), keyEquivalent: key)
        }
        NSApp.mainMenu = main
        window = NSWindow(contentRect: CGRect(x: 0, y: 0, width: 1000, height: 712),
                          styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
        window.title = "星笺  ·  Starfolio"
        window.isReleasedWhenClosed = false
        window.contentView = NSHostingView(rootView: Dashboard(desk: desk))
        window.center()
        status = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        status.button?.image = NSImage(systemSymbolName: "moon.stars.fill", accessibilityDescription: "星笺")
        let menu = NSMenu()
        menu.delegate = self
        status.menu = menu
        overlay = Overlay(desk)
        desk.start()
        showDesk()
    }
    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        menu.addItem(withTitle: "打开星笺", action: #selector(showDesk), keyEquivalent: "").target = self
        menu.addItem(withTitle: "刷新额度", action: #selector(refresh), keyEquivalent: "").target = self
        for role in Sister.allCases where !desk.settings[role].shown {
            let item = menu.addItem(withTitle: "找回" + role.mini, action: #selector(recover(_:)), keyEquivalent: "")
            item.representedObject = role.id; item.target = self
        }
        menu.addItem(.separator())
        menu.addItem(withTitle: "退出星笺", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
    }
    @objc private func showDesk() {
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }
    @objc private func refresh() { desk.refresh() }
    @objc private func recover(_ item: NSMenuItem) {
        if let raw = item.representedObject as? String, let role = Sister(rawValue: raw) { desk.showPet(role) }
    }
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        showDesk(); return true
    }
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        guard desk.dirty else { return .terminateNow }
        let prompt = NSAlert()
        prompt.messageText = "进度草稿还没保存。"
        prompt.addButton(withTitle: "返回编辑")
        prompt.addButton(withTitle: "放弃草稿并退出")
        return prompt.runModal() == .alertSecondButtonReturn ? .terminateNow : .terminateCancel
    }
}

@main
struct Starfolio {
    @MainActor static func main() {
        let application = NSApplication.shared
        let delegate = AppDelegate()
        application.delegate = delegate
        application.setActivationPolicy(.regular)
        withExtendedLifetime(delegate) { application.run() }
    }
}
