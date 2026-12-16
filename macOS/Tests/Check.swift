import Foundation
import CoreGraphics

@main
enum Check {
    static func main() throws {
        let window = CGRect(x: -1200, y: 80, width: 1080, height: 810)
        let pane = CGRect(x: -970, y: 120, width: 850, height: 770)
        let dock = CGRect(x: -940, y: 730, width: 790, height: 145)
        let editor = dock.insetBy(dx: 24, dy: 42)
        let result = PanelArea.locate(window: window, pane: pane, dock: dock, editor: editor, chat: true)
        guard let area = result else { fatalError("chat area") }
        precondition(area.rect.maxY <= dock.minY - 12 && area.rect.minX >= pane.minX)
        let screen = area.cocoa(primaryHeight: 1050)
        precondition(screen.minY == 1050 - area.rect.maxY)
        precondition(PanelArea.locate(window: window, pane: pane, dock: dock, editor: .zero, chat: true) == nil)
        let center = dock.offsetBy(dx: 0, dy: -310)
        precondition(PanelArea.locate(window: window, pane: pane, dock: center,
                                     editor: center.insetBy(dx: 10, dy: 25), chat: false) != nil)
        precondition(PanelArea.percent("上下文使用情况：85%") == 85)
        precondition(PanelArea.percent("Context usage: 101%") == nil && PanelArea.percent("67%") == nil)

        var settings = Settings()
        settings[.plus].move(CGPoint(x: -9000, y: 8000), in: screen)
        settings[.plus].shown = false
        let encoded = try JSONEncoder().encode(settings)
        var restored = try JSONDecoder().decode(Settings.self, from: encoded)
        precondition(restored[.pro] == PetPosition() && !restored[.plus].shown)
        restored[.plus].shown = true
        precondition(restored[.plus].frame(in: screen).minX == screen.minX)
        precondition(restored[.plus].frame(in: screen).maxY == screen.maxY)
        let data = Data(#"{"rateLimitsByLimitId":{"codex":{"planType":"plus","primary":{"usedPercent":83,"windowDurationMins":300,"resetsAt":250}}}}"#.utf8)
        let time = Date(timeIntervalSince1970: 200)
        precondition(Limits.parse(data, role: .plus, now: time).lowest?.remaining == 17)
        precondition(Limits.parse(data, role: .pro, now: time).rows.isEmpty)
        precondition(Limits.parse(data, role: .plus, now: time.addingTimeInterval(60)).rows.isEmpty)
        precondition(Limits.parse(Data(), role: .pro, now: time).rows.isEmpty)

        let fm = FileManager.default
        let temp = fm.temporaryDirectory.resolvingSymlinksInPath().appendingPathComponent(UUID().uuidString)
        try fm.createDirectory(at: temp, withIntermediateDirectories: false)
        defer { try? fm.removeItem(at: temp) }
        let initial = try Handoff(directory: temp)
        let first = try initial.save("月\n")
        let second = try first.save("月\n星\n")
        precondition(second.delta(since: first.bookmark) == "星\n")
        precondition(second.delta(since: second.bookmark) == "")
        do { _ = try first.save("过期"); fatalError("stale write") } catch LocalProblem.changed {}
        let replaced = try second.save("换页")
        precondition(replaced.delta(since: first.bookmark) == "换页")
        let file = temp.appendingPathComponent(Handoff.name)
        let target = temp.appendingPathComponent("original")
        try fm.moveItem(at: file, to: target)
        try fm.createSymbolicLink(at: file, withDestinationURL: target)
        do { _ = try Handoff(directory: temp); fatalError("link") } catch LocalProblem.unsafe {}
        let unchanged = try String(contentsOf: target, encoding: .utf8)
        precondition(unchanged == "换页")
        print("OK · geometry, editor exclusion, pets, usage, resets, incremental notes, conflicts, symlinks")
    }
}
