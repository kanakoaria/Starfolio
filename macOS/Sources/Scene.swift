import SwiftUI
import AppKit
import CoreText

enum Art {
    static let images: [String: NSImage] = {
        var items: [String: NSImage] = [:]
        for role in Sister.allCases {
            for key in [role.id, role.id + "Body", "Home" + role.id] {
                if let file = Bundle.main.url(forResource: key, withExtension: "png"),
                   let image = NSImage(contentsOf: file) { items[key] = image }
            }
        }
        return items
    }()
    static func picture(_ name: String) -> Image {
        Image(nsImage: images[name] ?? NSImage(size: NSSize(width: 1, height: 1)))
    }
    static let fontName: String? = {
        guard let url = Bundle.main.url(forResource: "Yozai-Medium", withExtension: "ttf"),
              let provider = CGDataProvider(url: url as CFURL), let font = CGFont(provider),
              let name = font.postScriptName else { return nil }
        CTFontManagerRegisterFontsForURL(url as CFURL, .process, nil)
        return name as String
    }()
    static func title(_ size: CGFloat) -> Font {
        if let name = fontName { return .custom(name, fixedSize: size) }
        return .system(size: size, weight: .medium, design: .rounded)
    }
}

extension Sister {
    var color: Color { self == .pro ? Color(red: 0.46, green: 0.33, blue: 0.78) : Color(red: 0.15, green: 0.48, blue: 0.78) }
}

struct StarScene: View {
    let role: Sister
    let area: PanelArea
    let settings: Settings
    let quota: Limits
    var cursor: CGPoint? = nil
    @Environment(\.colorScheme) private var scheme
    @Environment(\.accessibilityReduceMotion) private var reduceMotion
    private var night: Bool { settings.scheme == 2 || (settings.scheme == 0 && scheme == .dark) }
    private var ink: Color { night ? .white : role.color }
    private var motion: Bool { settings.effects && !reduceMotion }
    var body: some View {
        GeometryReader { geo in
            let side = min(geo.size.width * 0.94, geo.size.height * 1.04)
            ZStack {
                RadialGradient(colors: [role.color.opacity(night ? 0.13 : 0.05), .clear],
                               center: .center, startRadius: 6, endRadius: max(8, side * 0.63))
                Art.picture("Home" + role.id).resizable().scaledToFit().frame(width: side, height: side)
                    .opacity(area.chat ? settings.opacity : (night ? 0.67 : 0.79))
                if settings.effects {
                    TimelineView(.animation(minimumInterval: 1.0/16, paused: !motion)) { clock in
                        Canvas { context, size in
                            let t = motion ? clock.date.timeIntervalSinceReferenceDate : 0
                            let middle = CGPoint(x: size.width/2, y: size.height/2)
                            let tone = Color(red: 0.94, green: 0.71, blue: 0.35)
                            if role == .pro {
                                let box = CGRect(x: middle.x - side*0.35, y: middle.y - side*0.42, width: side*0.7, height: side*0.7)
                                context.stroke(Path(ellipseIn: box), with: .color(tone.opacity(0.35)),
                                               style: StrokeStyle(lineWidth: 0.8, dash: [4, 16], dashPhase: CGFloat(t.truncatingRemainder(dividingBy: 10))*2))
                            }
                            for i in 0..<18 {
                                let angle = Double(i) * 2.4 + (role == .pro ? t * 0.035 : 0)
                                let x = middle.x + CGFloat(cos(angle)) * size.width * (0.31 + CGFloat(i % 5)*0.039)
                                let y = middle.y + CGFloat(sin(angle)) * size.height * 0.43 + CGFloat(sin(Double(i) + t)) * 4
                                let point = CGPoint(x: x, y: y)
                                let tint = i.isMultiple(of: 3) ? tone : role.color
                                let bright = 0.32 + 0.18 * sin(t * 1.6 + Double(i))
                                let light = Text("✦").font(.system(size: i.isMultiple(of: 4) ? 14 : 8)).foregroundColor(tint.opacity(bright))
                                context.draw(light, at: point)
                                if let p = cursor, hypot(p.x - x, p.y - y) < 110 {
                                    var line = Path()
                                    line.move(to: point); line.addLine(to: p)
                                    context.stroke(line, with: .color(tint.opacity(0.31)), lineWidth: 0.65)
                                }
                            }
                            if let p = cursor, role == .plus {
                                context.draw(Text("✧").foregroundColor(tone), at: p)
                            }
                        }
                    }.opacity(area.chat ? 0.38 : 0.9)
                }
            }
            .frame(width: geo.size.width, height: geo.size.height)
            .overlay(alignment: .topTrailing) {
                if settings.badges || (settings.rings && area.usage != nil) {
                    HStack(spacing: 6) {
                        if settings.badges {
                            Image(systemName: role.sign)
                            Text(role.id)
                            if let bucket = quota.lowest {
                                Text("\(bucket.remaining)%").bold().foregroundColor(bucket.remaining <= 20 ? .orange : ink)
                                Text(bucket.reset, style: .time)
                            }
                        }
                        if settings.rings, let n = area.usage {
                            ZStack {
                                Circle().stroke(ink.opacity(0.18), lineWidth: 2)
                                Circle().trim(from: 0, to: CGFloat(n) / 100).stroke(n >= 85 ? Color.orange : ink, lineWidth: 2)
                                    .rotationEffect(.degrees(-90))
                                Text("\(n)").font(.system(size: 9))
                            }.frame(width: 25, height: 25)
                            if n >= 85 { Text("留意上下文").foregroundColor(.orange) }
                        }
                    }
                    .font(.system(size: 12, design: .rounded)).foregroundColor(ink)
                    .padding(.horizontal, 11).padding(.vertical, 7)
                    .background((night ? Color.black : Color.white).opacity(0.87), in: Capsule())
                    .overlay(Capsule().stroke(role.color.opacity(0.35)))
                    .padding(12)
                }
            }
            .clipped()
        }
    }
}

final class MiniDragon: NSView {
    weak var desk: Desk?
    var role: Sister = .pro
    var area = CGRect.zero
    var state = ""
    var dragging = false
    private var start = CGPoint.zero, offset = CGPoint.zero
    private var tapped: TimeInterval = 0
    private var moved = false
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func draw(_ dirtyRect: NSRect) {
        let now = ProcessInfo.processInfo.systemUptime
        let live = desk?.settings.effects == true && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
        let wave = live ? 2 * sin(now * 2.2) + max(0, 1 - (now - tapped)) * 7 : 0
        Art.images[role.id + "Body"]?.draw(in: CGRect(x: 13, y: 24 + wave, width: 60, height: 88),
                                            from: .zero, operation: .sourceOver, fraction: 1,
                                            respectFlipped: true, hints: [.interpolation: NSImageInterpolation.high])
        let text = now - tapped < 1.4 ? (role == .pro ? "我在呢" : "来啦～") : state
        if !text.isEmpty {
            let label = NSAttributedString(string: text, attributes: [.font: NSFont.systemFont(ofSize: 11, weight: .medium),
                                                                     .foregroundColor: NSColor.white])
            NSColor(role.color).withAlphaComponent(0.87).setFill()
            NSBezierPath(roundedRect: CGRect(x: 7, y: 2, width: 72, height: 19), xRadius: 9, yRadius: 9).fill()
            label.draw(at: CGPoint(x: (86 - label.size().width)/2, y: 5))
        }
    }
    override func mouseDown(with event: NSEvent) {
        start = NSEvent.mouseLocation; offset = event.locationInWindow; dragging = true; moved = false
    }
    override func mouseDragged(with event: NSEvent) {
        let mouse = NSEvent.mouseLocation
        guard dragging, hypot(mouse.x - start.x, mouse.y - start.y) > 3, var pos = desk?.settings[role] else { return }
        moved = true
        pos.move(CGPoint(x: mouse.x - offset.x, y: mouse.y - offset.y), in: area)
        window?.setFrameOrigin(pos.frame(in: area).origin)
    }
    override func mouseUp(with event: NSEvent) {
        guard dragging else { return }
        dragging = false
        if moved, var value = desk?.settings[role], let origin = window?.frame.origin {
            value.move(origin, in: area); desk?.updatePet(role, position: value)
        } else { tapped = ProcessInfo.processInfo.systemUptime; needsDisplay = true }
    }
    override func rightMouseDown(with event: NSEvent) {
        guard !dragging else { return }
        let menu = NSMenu()
        menu.addItem(withTitle: "移回右下角", action: #selector(resetPet), keyEquivalent: "").target = self
        menu.addItem(withTitle: "隐藏" + role.mini, action: #selector(hidePet), keyEquivalent: "").target = self
        menu.addItem(.separator())
        menu.addItem(withTitle: "可从星笺菜单栏找回", action: nil, keyEquivalent: "")
        NSMenu.popUpContextMenu(menu, with: event, for: self)
    }
    @objc private func resetPet() {
        desk?.updatePet(role, position: PetPosition())
        window?.setFrameOrigin(PetPosition().frame(in: area).origin)
    }
    @objc private func hidePet() {
        var value = desk?.settings[role] ?? PetPosition()
        value.shown = false
        desk?.updatePet(role, position: value); window?.orderOut(nil)
    }
}
