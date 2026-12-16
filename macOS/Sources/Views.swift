import SwiftUI

private struct RoleCard: View {
    @ObservedObject var desk: Desk
    let role: Sister
    var body: some View {
        let status = desk.limits[role] ?? Limits()
        HStack(spacing: 18) {
            VStack(spacing: 6) {
                Art.picture(role.id).resizable().scaledToFill().frame(width: 90, height: 90)
                    .clipShape(Circle()).overlay(Circle().stroke(role.color.opacity(0.35), lineWidth: 2))
                Text(role.name).font(Art.title(21)).foregroundColor(role.color)
            }
            VStack(alignment: .leading, spacing: 9) {
                HStack {
                    Label(role.id, systemImage: role.sign).bold().foregroundColor(role.color)
                    Spacer()
                    if desk.queries.contains(role) { ProgressView().controlSize(.small) }
                }
                if status.rows.isEmpty {
                    Text(status.note).font(.callout).foregroundColor(.secondary).frame(minHeight: 53)
                } else {
                    ForEach(Array(status.rows.enumerated()), id: \.offset) { _, item in
                        VStack(alignment: .leading, spacing: 3) {
                            HStack {
                                Text("\(item.period)  ·  \(item.remaining)%").bold()
                                Spacer()
                                Text(item.reset.formatted(.dateTime.month(.twoDigits).day(.twoDigits).hour().minute()) + " 重置")
                                    .foregroundColor(.secondary)
                            }.font(.caption).monospacedDigit()
                            GeometryReader { g in
                                ZStack(alignment: .leading) {
                                    Capsule().fill(role.color.opacity(0.12))
                                    Capsule().fill(item.remaining <= 20 ? Color.orange : role.color)
                                        .frame(width: g.size.width * CGFloat(item.remaining) / 100)
                                    Text("✦").offset(x: (g.size.width - 9) * CGFloat(item.remaining) / 100)
                                        .foregroundColor(.yellow).font(.caption)
                                }
                            }.frame(height: 6)
                        }
                    }
                }
                Button {
                    desk.open(role)
                } label: {
                    Text(desk.launching.contains(role) ? "正在核对应用…" : "打开或切回 \(role.id)  ↗").frame(maxWidth: .infinity)
                }.disabled(desk.launching.contains(role)).buttonStyle(.borderedProminent).tint(role.color)
            }
        }
        .padding(18).frame(maxWidth: .infinity, minHeight: 176)
        .background(role.color.opacity(0.075), in: RoundedRectangle(cornerRadius: 19))
        .overlay(RoundedRectangle(cornerRadius: 19).stroke(role.color.opacity(0.16)))
    }
}

private struct ProjectView: View {
    @ObservedObject var desk: Desk
    @State private var task = ""
    @State private var showChanges = false
    @State private var confirmDiscard = false
    @State private var confirmRemove = false
    var body: some View {
        VStack(spacing: 12) {
            HStack {
                Text("项目接力").font(Art.title(22))
                Menu(desk.current?.directory.lastPathComponent ?? "选择项目") {
                    ForEach(desk.projects) { project in
                        Button(project.path) { desk.select(project.id) }
                    }
                }.frame(maxWidth: 185).disabled(desk.projects.isEmpty || desk.dirty)
                Button("添加项目…") { desk.choose() }.disabled(desk.dirty)
                if desk.current != nil {
                    Button("移出列表") { confirmRemove = true }.disabled(desk.dirty)
                }
                Spacer()
                if desk.current != nil {
                    Picker("阅读角色", selection: $desk.readingAs) {
                        ForEach(Sister.allCases) { Text($0.id).tag($0) }
                    }.pickerStyle(.segmented).frame(width: 194)
                }
            }
            if let project = desk.current {
                HStack(alignment: .top, spacing: 18) {
                    VStack(alignment: .leading, spacing: 10) {
                        Text("本机任务").bold()
                        HStack {
                            TextField("新建任务", text: $task).onSubmit { add() }
                            Button("添加") { add() }.disabled(task.isEmpty)
                        }
                        ScrollView {
                            LazyVStack(alignment: .leading) {
                                ForEach(project.tasks) { item in
                                    Toggle(item.title, isOn: Binding(get: { item.done }, set: { _ in desk.toggle(item) }))
                                }
                            }.frame(maxWidth: .infinity, alignment: .leading)
                        }
                    }.frame(width: 236)
                    Divider()
                    VStack(alignment: .leading, spacing: 8) {
                        HStack {
                            Text("CODEX_HANDOFF.md").font(.system(.callout, design: .monospaced))
                            Spacer()
                            Picker("", selection: $showChanges) {
                                Text("全文").tag(false); Text("待读").tag(true)
                            }.pickerStyle(.segmented).frame(width: 136)
                        }
                        if showChanges {
                            ScrollView {
                                Text(desk.delta.isEmpty ? "没有新增进度" : desk.delta)
                                    .textSelection(.enabled).frame(maxWidth: .infinity, alignment: .leading)
                            }.frame(maxHeight: .infinity)
                        } else {
                            TextEditor(text: $desk.draft).font(.body).padding(6)
                                .background(Color(nsColor: .textBackgroundColor), in: RoundedRectangle(cornerRadius: 8))
                                .disabled(desk.note == nil)
                        }
                        HStack {
                            Button("重新读取") { if desk.dirty { confirmDiscard = true } else { desk.reload() } }
                            Spacer()
                            Button("标记已读") { desk.markRead() }.disabled(desk.dirty || desk.delta.isEmpty)
                            Button("保存进度") { desk.saveNote() }.disabled(!desk.dirty || showChanges)
                        }
                        Text("保存将写入项目根目录的明文文件。请勿写入密码，并在公开项目前排除该文件。")
                            .font(.caption).foregroundColor(.secondary)
                    }
                }
            } else {
                VStack(spacing: 12) {
                    Image(systemName: "folder.badge.plus").font(.system(size: 32)).foregroundColor(.secondary)
                    Text("选择本机项目后，两边可在这里查看进度。").foregroundColor(.secondary)
                }.frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
        .padding(18)
        .background(Color(nsColor: .controlBackgroundColor), in: RoundedRectangle(cornerRadius: 18))
        .onChange(of: desk.selection) { _ in task = ""; showChanges = false }
        .confirmationDialog("放弃当前草稿并重新读取？", isPresented: $confirmDiscard) {
            Button("放弃草稿", role: .destructive) { desk.reload() }
        }
        .confirmationDialog("移除本机任务和阅读进度？项目文件会保留。", isPresented: $confirmRemove) {
            Button("移出列表", role: .destructive) { desk.remove() }
        }
    }
    private func add() { desk.addTask(task); task = "" }
}

private struct DécorView: View {
    @ObservedObject var desk: Desk
    @State private var chat = false
    var body: some View {
        VStack(spacing: 16) {
            HStack {
                Toggle("启用聊天装饰", isOn: $desk.settings.enabled)
                if !desk.access { Button("允许辅助功能…") { desk.allowDecorations() } }
                Spacer()
                Picker("预览", selection: $chat) {
                    Text("新聊天").tag(false); Text("对话中").tag(true)
                }.pickerStyle(.segmented).frame(width: 200)
                Picker("外观", selection: $desk.settings.scheme) {
                    Text("跟随系统").tag(0); Text("日间").tag(1); Text("夜间").tag(2)
                }.frame(width: 150)
            }
            HStack(spacing: 16) {
                ForEach(Sister.allCases) { role in
                    VStack {
                        ZStack {
                            StarScene(role: role, area: PanelArea(rect: .zero, chat: chat),
                                      settings: desk.settings, quota: desk.limits[role] ?? Limits())
                            if desk.settings[role].shown {
                                Art.picture(role.id + "Body").resizable().scaledToFit().frame(height: 77)
                                    .padding(14).frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottomTrailing)
                            }
                        }
                        .background(desk.settings.scheme == 2 ? Color(white: 0.106) :
                                    desk.settings.scheme == 1 ? Color.white : Color(nsColor: .textBackgroundColor))
                        .clipShape(RoundedRectangle(cornerRadius: 17))
                        HStack {
                            Text(role.name).font(Art.title(22)).foregroundColor(role.color)
                            Spacer()
                            Toggle(role.mini, isOn: Binding(get: { desk.settings[role].shown },
                                                            set: { desk.settings[role].shown = $0 }))
                            Button("移回右下角") { desk.updatePet(role, position: PetPosition()) }
                        }.padding(.horizontal, 6)
                    }
                }
            }
            HStack(spacing: 18) {
                Toggle("星光动效", isOn: $desk.settings.effects)
                Toggle("额度徽章", isOn: $desk.settings.badges)
                Toggle("上下文圆环", isOn: $desk.settings.rings)
                Spacer()
                Text("对话浓度")
                Slider(value: $desk.settings.opacity, in: 0.06...0.22, step: 0.01)
                    .frame(width: 154).onChange(of: desk.settings.opacity) { _ in chat = true }
                Text("\(Int((desk.settings.opacity * 100).rounded()))%").monospacedDigit()
            }
            Text("拖动白龙可调整位置，右键打开菜单。隐藏后可从菜单栏找回。辅助功能仅用于识别聊天区和控件状态。")
                .font(.callout).foregroundColor(.secondary)
        }.padding(8)
    }
}

struct Dashboard: View {
    @ObservedObject var desk: Desk
    @State private var page = 0
    var body: some View {
        VStack(spacing: 16) {
            HStack(spacing: 12) {
                Image(systemName: "sparkles").font(.title).foregroundColor(Sister.pro.color)
                Text("星笺").font(Art.title(34))
                Text("Starfolio  ·  Mac").font(.caption).foregroundColor(.secondary)
                Spacer()
                Picker("", selection: $page) {
                    Text("工作台").tag(0); Text("聊天背景").tag(1)
                }.pickerStyle(.segmented).frame(width: 213)
                Button("刷新额度") { desk.refresh() }.disabled(!desk.queries.isEmpty)
            }
            if page == 0 {
                HStack(spacing: 16) {
                    ForEach(Sister.allCases) { RoleCard(desk: desk, role: $0) }
                }
                ProjectView(desk: desk)
            } else { DécorView(desk: desk) }
            HStack {
                Text(desk.info).lineLimit(2)
                Spacer()
                Label(desk.tracking, systemImage: "moon.stars")
            }.font(.callout).foregroundColor(.secondary)
        }
        .padding(22).frame(minWidth: 925, minHeight: 666)
        .background(Color(nsColor: .windowBackgroundColor)).tint(Sister.pro.color)
    }
}
