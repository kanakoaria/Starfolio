import AppKit
import SwiftUI
import ApplicationServices

private final class PassivePanel: NSPanel {
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
    init(interactive: Bool) {
        super.init(contentRect: CGRect(x: 0, y: 0, width: 86, height: 120),
                   styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        hidesOnDeactivate = false
        isReleasedWhenClosed = false
        ignoresMouseEvents = !interactive
        level = .floating
        animationBehavior = .none
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
    }
}

final class Overlay {
    private let desk: Desk
    private let glass = PassivePanel(interactive: false)
    private let mini = PassivePanel(interactive: true)
    private let dragon = MiniDragon()
    private var owner: pid_t?
    private var worker = false
    private var generation = 0
    private var timer: Timer?
    private var next = 0.0, validUntil = 0.0, finished = 0.0
    private var last: PanelArea?
    private var currentRole: Sister?
    private var previousCursor: CGPoint?
    private var observer: NSObjectProtocol?
    private let host: NSHostingView<StarScene>

    init(_ desk: Desk) {
        self.desk = desk
        let sample = StarScene(role: .pro, area: PanelArea(rect: .zero, chat: false), settings: Settings(), quota: Limits())
        host = NSHostingView(rootView: sample)
        host.sizingOptions = []
        glass.contentView = host
        dragon.desk = desk; mini.contentView = dragon
        observer = NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didActivateApplicationNotification,
                                                                    object: nil, queue: .main) { [weak self] _ in self?.clear() }
        timer = Timer.scheduledTimer(withTimeInterval: 0.10, repeats: true) { [weak self] _ in self?.tick() }
    }
    deinit {
        timer?.invalidate()
        if let observer = observer { NSWorkspace.shared.notificationCenter.removeObserver(observer) }
    }
    private func report(_ status: String) {
        if desk.tracking != status { desk.tracking = status }
    }
    private func hide() {
        if glass.isVisible { glass.orderOut(nil) }
        if mini.isVisible { mini.orderOut(nil) }
        dragon.dragging = false
        last = nil; previousCursor = nil; finished = 0
    }
    private func clear() {
        hide(); owner = nil; currentRole = nil; generation += 1; next = 0
    }
    private func tick() {
        let now = ProcessInfo.processInfo.systemUptime
        let trusted = AXIsProcessTrusted()
        if desk.access != trusted { desk.access = trusted }
        guard desk.settings.enabled && trusted else {
            if owner != nil { clear() }
            report(desk.settings.enabled ? "请允许辅助功能" : "聊天装饰已关闭"); return
        }
        guard let target = NSWorkspace.shared.frontmostApplication,
              let role = desk.sessions.owner(of: target) else {
            if owner != nil { clear() }
            report("等待切回星笺启动的 Codex"); return
        }
        let pid = target.processIdentifier
        if owner != pid || role != currentRole { clear(); owner = pid; currentRole = role }
        if now > validUntil && last != nil { hide() }
        if let area = last {
            if mini.isVisible { dragon.needsDisplay = true }
            if desk.settings.effects && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion {
                let p = NSEvent.mouseLocation, bounds = glass.frame
                let point = bounds.contains(p) ? CGPoint(x: p.x - bounds.minX, y: bounds.maxY - p.y) : nil
                if point != previousCursor {
                    previousCursor = point
                    host.rootView = scene(role, area)
                }
            }
        }
        guard !worker, now >= next else { return }
        worker = true; next = now + 0.42
        let version = generation
        DispatchQueue.global(qos: .userInitiated).async {
            let result = ChatReader(pid: pid).read()
            DispatchQueue.main.async {
                self.worker = false
                guard version == self.generation, self.desk.settings.enabled, AXIsProcessTrusted(),
                      let active = NSWorkspace.shared.frontmostApplication,
                      active.processIdentifier == pid, self.desk.sessions.owner(of: active) == role
                else { self.clear(); return }
                guard let area = result else {
                    self.hide(); self.report("未识别聊天区，保持原样"); return
                }
                self.present(role, area)
            }
        }
    }
    private func scene(_ role: Sister, _ area: PanelArea) -> StarScene {
        StarScene(role: role, area: area, settings: desk.settings,
                  quota: desk.limits[role] ?? Limits(), cursor: previousCursor)
    }
    private func present(_ role: Sister, _ area: PanelArea) {
        guard let primary = NSScreen.screens.first else { hide(); return }
        let frame = area.cocoa(primaryHeight: primary.frame.height)
        guard NSScreen.screens.contains(where: { $0.frame.intersects(frame) }) else { hide(); return }
        let now = ProcessInfo.processInfo.systemUptime
        if last?.busy == true && !area.busy { finished = now + 3.5 }
        last = area; validUntil = now + 1.15
        host.rootView = scene(role, area)
        glass.setFrame(frame, display: true)
        if !glass.isVisible { glass.orderFrontRegardless() }
        report(role.id + (area.chat ? " · 对话中" : " · 新聊天"))
        let pos = desk.settings[role]
        guard pos.shown, frame.height >= 162 else { mini.orderOut(nil); dragon.dragging = false; return }
        dragon.role = role; dragon.area = frame
        dragon.state = area.waiting ? "等你确认" : area.busy ? "工作中" : now < finished ? "本轮结束" : ""
        if !dragon.dragging { mini.setFrame(pos.frame(in: frame), display: true) }
        if !mini.isVisible { mini.orderFrontRegardless() }
        dragon.needsDisplay = true
    }
}
