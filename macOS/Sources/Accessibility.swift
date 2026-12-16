import AppKit
import ApplicationServices

// Only inspect the frontmost window of a process owned by Sessions. No window
// titles, message bodies, editor values, login fields or screen captures.
final class ChatReader {
    private let app: AXUIElement
    private let deadline = ProcessInfo.processInfo.systemUptime + 0.85
    private var expired: Bool { ProcessInfo.processInfo.systemUptime >= deadline }

    init(pid: pid_t) {
        app = AXUIElementCreateApplication(pid)
        AXUIElementSetMessagingTimeout(app, 0.12)
    }
    static func requestAccess() {
        let key = kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String
        _ = AXIsProcessTrustedWithOptions([key: true] as CFDictionary)
    }
    private func attr(_ e: AXUIElement, _ key: String) -> CFTypeRef? {
        var v: CFTypeRef?
        guard !expired, AXUIElementCopyAttributeValue(e, key as CFString, &v) == .success else { return nil }
        return v
    }
    private func element(_ e: AXUIElement, _ key: String) -> AXUIElement? {
        guard let v = attr(e, key), CFGetTypeID(v) == AXUIElementGetTypeID() else { return nil }
        return (v as! AXUIElement)
    }
    private func frame(_ e: AXUIElement) -> CGRect? {
        var origin = CGPoint.zero, size = CGSize.zero
        guard let p = attr(e, "AXPosition"), let s = attr(e, "AXSize"),
              CFGetTypeID(p) == AXValueGetTypeID(), CFGetTypeID(s) == AXValueGetTypeID(),
              AXValueGetValue(p as! AXValue, .cgPoint, &origin),
              AXValueGetValue(s as! AXValue, .cgSize, &size), size.width > 0, size.height > 0 else { return nil }
        return CGRect(origin: origin, size: size)
    }
    private func classes(_ e: AXUIElement) -> Set<String> {
        if let names = attr(e, "AXDOMClassList") as? [String] { return Set(names) }
        return []
    }
    private func children(_ e: AXUIElement) -> [AXUIElement] {
        attr(e, "AXChildren") as? [AXUIElement] ?? []
    }
    private struct Signals {
        var waiting = false, busy = false, sending = false
        var context: Int?
    }
    private func controls(_ dock: AXUIElement) -> Signals {
        var stack = [dock], state = Signals(), remaining = 95
        while let e = stack.popLast(), !expired, remaining > 0 {
            remaining -= 1
            guard let role = attr(e, "AXRole") as? String else { continue }
            if role == "AXButton" || role == "AXImage" {
                let label = (attr(e, "AXDescription") as? String) ?? ""
                if ["停止","停止生成","Stop","Stop generating","Interrupt","中断"].contains(label) { state.busy = true }
                if ["发送","发送消息","Send","Send message"].contains(label) { state.sending = true }
                if let n = PanelArea.percent(label) { state.context = n }
            } else if ["AXGroup","AXScrollArea","AXToolbar","AXSplitGroup"].contains(role) {
                let css = classes(e)
                if css.contains("@container/approval-card") || css.contains("composer-question-open") { state.waiting = true }
                stack += children(e)
            }
        }
        return state
    }
    private func locate(_ editor: AXUIElement, window: CGRect) -> PanelArea? {
        guard let box = frame(editor), window.contains(box), box.width >= 140 else { return nil }
        let isMirror = classes(editor).contains("ProseMirror")
        var node = editor, centered = false
        var dock: (AXUIElement, CGRect)?
        var pane: CGRect?
        for _ in 0..<32 {
            guard let parent = element(node, "AXParent"),
                  let kind = attr(parent, "AXRole") as? String, kind != "AXWindow" else { break }
            let css = classes(parent)
            if css.contains("home-composer-anchor") || css.contains("sm:home-composer-centered") { centered = true }
            if let r = frame(parent), r.contains(box) {
                if r.width >= box.width, r.height >= box.height + 28,
                   r.height < 0.52 * window.height, r.width < window.width * 0.99 {
                    if dock == nil || css.contains("thread-composer-column") || css.contains("conversation-footer") {
                        dock = (parent, r)
                    }
                }
                let home = !css.isDisjoint(with: ["group/home-composer-layout","group/work-home-content"])
                let thread = !css.isDisjoint(with: ["group/thread-scroll-layout","thread-scroll-container","conversation-viewport"])
                if isMirror && (home || thread), let (footer, rect) = dock {
                    guard var area = PanelArea.locate(window: window, pane: r, dock: rect, editor: box,
                                                      chat: !home && !centered) else { return nil }
                    let state = controls(footer)
                    area.usage = state.context
                    area.waiting = state.waiting
                    area.busy = state.busy
                    return area
                }
                if pane == nil, r.height >= window.height * 0.68, r.width >= 285,
                   abs(r.midX - box.midX) < r.width * 0.10 { pane = r }
            }
            if kind == "AXWebArea" { break }
            node = parent
        }
        // Some Electron releases omit DOM classes. Require an actual composer
        // control in a bounded footer and use only the faint in-chat style.
        guard let (footer, rect) = dock, let page = pane,
              var area = PanelArea.locate(window: window, pane: page, dock: rect, editor: box, chat: true)
        else { return nil }
        let state = controls(footer)
        guard state.busy || state.sending else { return nil }
        area.busy = state.busy
        area.waiting = state.waiting
        area.usage = state.context
        return area
    }

    func read() -> PanelArea? {
        guard let win = element(app, "AXFocusedWindow"), let window = frame(win),
              attr(win, "AXMinimized") as? Bool != true,
              attr(win, "AXSubrole") as? String == "AXStandardWindow" else { return nil }
        // In long threads the composer can be much cheaper to reach from focus.
        // Still require a known editor and its own validated window and dock.
        if let editor = element(app, "AXFocusedUIElement"),
           let editorWindow = element(editor, "AXWindow"), CFEqual(win, editorWindow),
           classes(editor).contains("ProseMirror"),
           let area = locate(editor, window: window), !expired,
           let current = element(app, "AXFocusedWindow"), CFEqual(win, current), frame(win) == window {
            return area
        }
        var stack = [win], found: PanelArea?, remaining = 600
        while let item = stack.popLast() {
            if expired || remaining == 0 { return nil }
            remaining -= 1
            guard let role = attr(item, "AXRole") as? String else { continue }
            if ["AXSheet","AXDialog","AXPopover"].contains(role) { return nil }
            if role == "AXTextArea" || (role == "AXTextField" && classes(item).contains("ProseMirror")) {
                if let area = locate(item, window: window) {
                    if found != nil { return nil }
                    found = area
                }
                continue
            }
            if !["AXWindow","AXGroup","AXWebArea","AXScrollArea","AXSplitGroup","AXGenericContainer","AXLayoutArea","AXTabGroup"].contains(role) { continue }
            if role == "AXGroup" {
                let css = classes(item)
                if !css.isDisjoint(with: ["thread-turn","group/turn","conversation-turn","group/sidebar"]) { continue }
            }
            stack += children(item)
        }
        guard !expired, let current = element(app, "AXFocusedWindow"),
              CFEqual(win, current), frame(win) == window else { return nil }
        return found
    }
}
