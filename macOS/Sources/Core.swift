import Foundation
import CoreGraphics

enum Sister: String, CaseIterable, Identifiable, Codable {
    case pro = "Pro", plus = "Plus"
    var id: String { rawValue }
    var name: String { self == .pro ? "白龙姐姐" : "白龙妹妹" }
    var mini: String { self == .pro ? "迷你姐姐" : "迷你妹妹" }
    var sign: String { self == .pro ? "moon.stars.fill" : "sparkles" }
    var other: Sister { self == .pro ? .plus : .pro }
}

struct Meter: Equatable {
    let remaining: Int
    let minutes: Int
    let reset: Date
    var period: String {
        if minutes.isMultiple(of: 1440) { return "\(minutes / 1440) 天" }
        if minutes.isMultiple(of: 60) { return "\(minutes / 60) 小时" }
        return "\(minutes) 分钟"
    }
}

struct Limits {
    var rows: [Meter] = []
    var note = "打开对应窗口后自动刷新"
    var lowest: Meter? { rows.min { $0.remaining < $1.remaining } }

    struct Reply: Decodable {
        struct Bucket: Decodable {
            struct Interval: Decodable {
                var usedPercent: Int?
                var windowDurationMins: Int?
                var resetsAt: Int?
            }
            var primary: Interval?
            var secondary: Interval?
            var planType: String?
        }
        var rateLimits: Bucket?
        var rateLimitsByLimitId: [String: Bucket]?
    }

    static func parse(_ data: Data, role: Sister, now: Date) -> Limits {
        guard let result = try? JSONDecoder().decode(Reply.self, from: data),
              let bucket = result.rateLimitsByLimitId?["codex"] ?? result.rateLimits else {
            return Limits(note: "暂无可用额度")
        }
        if let plan = (bucket.planType ?? result.rateLimits?.planType)?.lowercased(),
           ["plus", "pro", "free"].contains(plan), plan != role.rawValue.lowercased() {
            return Limits(note: "套餐与角色不符，请核对登录")
        }
        let rows = [bucket.primary, bucket.secondary].compactMap { part -> Meter? in
            guard let p = part, let used = p.usedPercent, (0...100).contains(used),
                  let minutes = p.windowDurationMins, minutes > 0,
                  let timestamp = p.resetsAt, Double(timestamp) > now.timeIntervalSince1970 else { return nil }
            return Meter(remaining: 100 - used, minutes: minutes,
                         reset: Date(timeIntervalSince1970: Double(timestamp)))
        }
        return Limits(rows: rows, note: rows.isEmpty ? "等待官方额度更新" : "")
    }
}

// All geometry below uses Accessibility's screen coordinates (top left origin).
struct PanelArea: Equatable {
    var rect: CGRect
    var chat: Bool
    var busy = false
    var waiting = false
    var usage: Int?

    static func locate(window: CGRect, pane: CGRect, dock: CGRect, editor: CGRect, chat: Bool) -> PanelArea? {
        let area = window.intersection(pane)
        guard !area.isNull, window.width >= 400, area.width >= 285, area.contains(editor),
              dock.contains(editor), editor.width >= 140, dock.width >= area.width * 0.36,
              abs(editor.midX - area.midX) <= area.width * 0.23, dock.height < area.height * 0.70,
              !chat || dock.maxY > area.minY + 0.54 * area.height else { return nil }
        let top = max(window.minY + 56, area.minY + 6)
        let height = dock.minY - top - 12
        guard height >= 135, height <= window.height * 0.88 else { return nil }
        return PanelArea(rect: CGRect(x: area.minX, y: top, width: area.width, height: height), chat: chat)
    }

    func cocoa(primaryHeight: CGFloat) -> CGRect {
        CGRect(x: rect.minX, y: primaryHeight - rect.maxY, width: rect.width, height: rect.height)
    }

    static func percent(_ label: String) -> Int? {
        guard label.count < 48, let split = label.firstIndex(where: { $0 == ":" || $0 == "：" }),
              ["上下文用量","上下文使用情况","上下文使用量","context usage"].contains(label[..<split].lowercased().trimmingCharacters(in: .whitespaces)) else { return nil }
        let suffix = label[label.index(after: split)...].trimmingCharacters(in: .whitespaces)
        guard suffix.last == "%" || suffix.last == "％",
              let n = Int(suffix.dropLast().trimmingCharacters(in: .whitespaces)), (0...100).contains(n) else { return nil }
        return n
    }
}

struct PetPosition: Codable, Equatable {
    var shown = true
    var x = 0.985
    var y = 0.021
    static func clamp(_ v: CGFloat) -> CGFloat { min(1, max(0, v)) }
    func frame(in rect: CGRect) -> CGRect {
        let w = min(86, rect.width), h = min(120, rect.height)
        return CGRect(x: rect.minX + Self.clamp(x) * (rect.width - w),
                      y: rect.minY + Self.clamp(y) * (rect.height - h), width: w, height: h)
    }
    mutating func move(_ origin: CGPoint, in rect: CGRect) {
        let f = frame(in: rect)
        x = Self.clamp((origin.x - rect.minX) / max(1, rect.width - f.width))
        y = Self.clamp((origin.y - rect.minY) / max(1, rect.height - f.height))
    }
}

struct Settings: Codable {
    var enabled = false
    var effects = true
    var badges = true
    var rings = true
    var opacity = 0.14
    var scheme = 0
    var elder = PetPosition()
    var younger = PetPosition()
    subscript(role: Sister) -> PetPosition {
        get { role == .pro ? elder : younger }
        set { if role == .pro { elder = newValue } else { younger = newValue } }
    }
}

// Local tasks and per-role reading positions stay outside the selected repository.
struct Project: Identifiable, Codable {
    struct Task: Identifiable, Codable {
        var id = UUID()
        var title: String
        var done = false
    }
    var id = UUID()
    var path: String
    var tasks: [Task] = []
    var bookmarks: [String: String] = [:]
    var directory: URL { URL(fileURLWithPath: path, isDirectory: true) }
}

enum LocalProblem: LocalizedError {
    case unsafe, changed, invalid, unavailable, timeout
    var errorDescription: String? {
        switch self {
        case .unsafe: return "请选择本机普通目录，文件不能是链接。"
        case .changed: return "进度已被修改，请先保留草稿，再重新读取。"
        case .invalid: return "无法读取文件，已保留原件。"
        case .unavailable: return "请在「应用程序」安装签名有效的官方 Codex。"
        case .timeout: return "暂时无法获取额度，请检查官方登录。"
        }
    }
}
