import AppKit
import SwiftUI
import ApplicationServices

final class Desk: ObservableObject {
    let sessions = Sessions()
    @Published var settings = Settings() {
        didSet {
            if let data = try? JSONEncoder().encode(settings) {
                UserDefaults.standard.set(data, forKey: "display")
            }
        }
    }
    @Published var projects: [Project] = []
    @Published var selection: UUID?
    @Published var readingAs: Sister = .pro
    @Published var draft = ""
    @Published var note: Handoff?
    @Published var info = "从下方打开两个独立空间，在官方窗口分别登录。"
    @Published var tracking = "聊天装饰已关闭"
    @Published var access = AXIsProcessTrusted()
    @Published var launching = Set<Sister>()
    @Published var queries = Set<Sister>()
    @Published var limits: [Sister: Limits] = [:]
    private var readOnly = false
    private var warned: [Sister: String] = [:]
    private var nextFetch: [Sister: Date] = [:]
    private var timer: Timer?
    init() {
        if let data = UserDefaults.standard.data(forKey: "display"),
           let value = try? JSONDecoder().decode(Settings.self, from: data) { settings = value }
        do { projects = try Local.projects() }
        catch { readOnly = true; info = "项目列表读取失败，已保护原文件。" }
    }
    var current: Project? { projects.first { $0.id == selection } }
    var dirty: Bool { draft != (note?.text ?? "") }
    var delta: String { note?.delta(since: current?.bookmarks[readingAs.rawValue]) ?? "" }

    func start() {
        timer = Timer.scheduledTimer(withTimeInterval: 5, repeats: true) { [weak self] _ in self?.tick() }
    }
    private func tick() {
        for role in Sister.allCases where sessions.live(role) != nil || nextFetch[role] != nil {
            let now = Date()
            let reset = limits[role]?.rows.contains { $0.reset <= now } == true
            if reset { limits[role] = Limits(note: "等待重置数据") }
            if reset || now >= (nextFetch[role] ?? .distantPast) { refresh([role]) }
        }
    }

    func open(_ role: Sister) {
        guard !launching.contains(role) else { return }
        if sessions.activate(role) { info = "已切回 \(role.rawValue) 空间"; return }
        launching.insert(role)
        DispatchQueue.global(qos: .userInitiated).async {
            let verified = try? Codex.verifiedApp()
            DispatchQueue.main.async {
                self.launching.remove(role)
                guard let url = verified else { self.info = LocalProblem.unavailable.localizedDescription; return }
                do {
                    try self.sessions.start(role, verified: url)
                    self.info = "请在 \(role.rawValue) 官方窗口核对登录。角色标签只表示本地空间。"
                    self.nextFetch[role] = Date().addingTimeInterval(12)
                    DispatchQueue.main.asyncAfter(deadline: .now() + 5) {
                        if self.sessions.live(role) == nil {
                            self.info = "未建立独立窗口。请先正常退出该角色旧窗口，再从星笺打开。"
                        }
                    }
                } catch { self.info = "启动失败，请检查官方应用和本机目录。" }
            }
        }
    }

    func refresh(_ requested: [Sister] = Sister.allCases) {
        let roles = requested.filter { !queries.contains($0) }
        if roles.isEmpty { return }
        queries.formUnion(roles)
        DispatchQueue.global(qos: .utility).async {
            let verified = try? Codex.verifiedApp()
            for role in roles {
                let result: Limits
                if let app = verified, (try? Local.profile(role, create: false)) != nil {
                    result = (try? Codex.limits(role, app: app)) ?? Limits(note: "请检查登录，稍后重试")
                } else {
                    result = Limits(note: verified == nil ? "未找到官方 Codex" : "请先打开此角色")
                }
                DispatchQueue.main.async {
                    self.queries.remove(role)
                    self.limits[role] = result
                    self.nextFetch[role] = Date().addingTimeInterval(300)
                    if let value = result.lowest, value.remaining <= 20 {
                        let level = value.remaining == 0 ? 0 : value.remaining <= 5 ? 5 : 20
                        let key = "\(value.reset.timeIntervalSince1970)-\(level)"
                        if self.warned[role] != key {
                            self.warned[role] = key
                            self.info = "\(role.rawValue) 剩余 \(value.remaining)%，请核对另一空间的额度再切换。"
                            NSApp.requestUserAttention(.informationalRequest)
                        }
                    }
                }
            }
        }
    }
    func updatePet(_ role: Sister, position: PetPosition) { settings[role] = position }
    func showPet(_ role: Sister) {
        settings[role].shown = true
        info = "\(role.mini) 已恢复。切回对应窗口即可查看。"
    }
    func allowDecorations() {
        settings.enabled = true
        if !AXIsProcessTrusted() { ChatReader.requestAccess() }
    }

    @discardableResult private func store(_ items: [Project]) -> Bool {
        guard !readOnly else { info = "项目列表已保护。"; return false }
        do { try Local.save(items); projects = items; return true }
        catch { info = "项目未保存，原列表已保留。"; return false }
    }
    private func change(_ edit: (inout Project) -> Void) {
        guard let i = projects.firstIndex(where: { $0.id == selection }) else { return }
        var copy = projects
        edit(&copy[i])
        store(copy)
    }
    func choose() {
        guard !dirty else { info = "请先保存或放弃进度草稿。"; return }
        let panel = NSOpenPanel()
        panel.canChooseFiles = false
        panel.canChooseDirectories = true
        panel.allowsMultipleSelection = false
        guard panel.runModal() == .OK, let url = panel.url else { return }
        do {
            let path = try Local.folder(url, create: false).path
            if let existing = projects.first(where: { $0.path == path }) { select(existing.id); return }
            let item = Project(path: path)
            if store(projects + [item]) { select(item.id) }
        } catch { info = LocalProblem.unsafe.localizedDescription }
    }
    func select(_ id: UUID) {
        guard !dirty else { info = "进度有未保存的更改。"; return }
        selection = id
        note = nil
        draft = ""
        reload()
    }
    func remove() {
        guard !dirty else { return }
        if store(projects.filter { $0.id != selection }) {
            selection = nil; note = nil; draft = ""
            info = "已从本机列表移除，项目文件保持原样。"
        }
    }
    func addTask(_ title: String) {
        let trimmed = title.trimmingCharacters(in: .whitespacesAndNewlines)
        if !trimmed.isEmpty { change { $0.tasks.append(.init(title: trimmed)) } }
    }
    func toggle(_ task: Project.Task) {
        change { item in
            if let i = item.tasks.firstIndex(where: { $0.id == task.id }) { item.tasks[i].done.toggle() }
        }
    }
    func markRead() {
        guard let note = note, !dirty else { return }
        change { $0.bookmarks[readingAs.rawValue] = note.bookmark }
    }
    func reload() {
        guard let project = current else { return }
        do {
            let latest = try Handoff(directory: project.directory)
            note = latest; draft = latest.text
            info = "项目进度仅在本机读取，发送前请检查内容。"
        } catch { info = "当前进度不可读，请检查目录、链接或文件大小。" }
    }
    func saveNote() {
        guard let note = note else { return }
        do {
            let saved = try note.save(draft)
            self.note = saved; draft = saved.text
            info = "进度已保存到项目目录。请在提交项目之前排除本地交接文件。"
        } catch { info = (error as? LocalProblem)?.errorDescription ?? "写入失败，草稿仍在。" }
    }
}
