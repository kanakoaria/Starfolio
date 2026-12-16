import AppKit
import Security

enum Codex {
    static let identifier = "com.openai.codex"

    static func verifiedApp() throws -> URL {
        let url = URL(fileURLWithPath: "/Applications/Codex.app", isDirectory: true)
        let flags = SecCSFlags(rawValue: 0)
        var code: SecStaticCode?
        var requirement: SecRequirement?
        let rule = "anchor apple generic and identifier \"\(identifier)\" and certificate leaf[subject.OU] = \"2DC432GLL2\""
        guard SecStaticCodeCreateWithPath(url as CFURL, flags, &code) == errSecSuccess,
              let target = code,
              SecRequirementCreateWithString(rule as CFString, flags, &requirement) == errSecSuccess,
              let req = requirement, SecStaticCodeCheckValidity(target, flags, req) == errSecSuccess
        else { throw LocalProblem.unavailable }
        return url
    }

    static func environment(home: URL, browser: URL) -> [String: String] {
        // Allowlist instead of forwarding a shell's API keys or custom endpoints.
        var env = ["PATH":"/usr/bin:/bin:/usr/sbin:/sbin:/opt/homebrew/bin:/usr/local/bin",
                   "HOME": NSHomeDirectory(), "CODEX_HOME": home.path,
                   "CODEX_ELECTRON_USER_DATA_PATH": browser.path]
        for key in ["USER", "LOGNAME", "TMPDIR", "LANG", "LC_CTYPE"] {
            env[key] = ProcessInfo.processInfo.environment[key]
        }
        return env
    }

    static func launch(_ role: Sister, app: URL) throws -> Process {
        let dirs = try Local.profile(role, create: true)
        guard let executable = Bundle(url: app)?.executableURL else { throw LocalProblem.unavailable }
        let process = Process()
        process.executableURL = executable
        process.currentDirectoryURL = dirs.home.deletingLastPathComponent()
        process.environment = environment(home: dirs.home, browser: dirs.browser)
        process.arguments = ["--user-data-dir=\(dirs.browser.path)", "--force-renderer-accessibility"]
        process.standardInput = FileHandle.nullDevice
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice
        try process.run()
        return process
    }

    static func limits(_ role: Sister, app: URL) throws -> Limits {
        let dirs = try Local.profile(role, create: false)
        let cli = app.appendingPathComponent("Contents/Resources/codex")
        guard FileManager.default.isExecutableFile(atPath: cli.path),
              cli.resolvingSymlinksInPath().path.hasPrefix(app.path + "/") else { throw LocalProblem.unavailable }
        let process = Process(), input = Pipe(), output = Pipe()
        process.executableURL = cli
        process.currentDirectoryURL = dirs.home.deletingLastPathComponent()
        process.environment = environment(home: dirs.home, browser: dirs.browser)
        process.arguments = ["app-server", "--listen", "stdio://"]
        process.standardInput = input
        process.standardOutput = output
        process.standardError = FileHandle.nullDevice
        try process.run()
        let timeout = DispatchWorkItem { if process.isRunning { process.terminate() } }
        DispatchQueue.global().asyncAfter(deadline: .now() + 20, execute: timeout)
        defer {
            timeout.cancel()
            try? input.fileHandleForWriting.close()
            try? output.fileHandleForReading.close()
            if process.isRunning { process.terminate() }
        }
        func send(_ value: [String: Any]) throws {
            var data = try JSONSerialization.data(withJSONObject: value)
            data.append(10)
            try input.fileHandleForWriting.write(contentsOf: data)
        }
        var buffer = Data()
        func reply(_ id: Int) throws -> Data {
            for _ in 0..<100 {
                while !buffer.contains(10) {
                    let chunk = output.fileHandleForReading.availableData
                    guard !chunk.isEmpty, buffer.count + chunk.count <= 1_048_576 else { throw LocalProblem.timeout }
                    buffer.append(chunk)
                }
                guard let end = buffer.firstIndex(of: 10) else { throw LocalProblem.timeout }
                let row = Data(buffer[..<end])
                buffer.removeSubrange(...end)
                guard let message = try JSONSerialization.jsonObject(with: row) as? [String: Any],
                      message["id"] as? Int == id else { continue }
                guard let result = message["result"] as? [String: Any] else { throw LocalProblem.timeout }
                return try JSONSerialization.data(withJSONObject: result)
            }
            throw LocalProblem.timeout
        }
        try send(["id": 1, "method": "initialize",
                  "params": ["clientInfo": ["name":"starfolio", "title":"Starfolio", "version":"1.0"]]])
        _ = try reply(1)
        try send(["method":"initialized", "params": [String: String]()])
        // No account/read request. The display needs only the usage buckets.
        try send(["id": 2, "method":"account/rateLimits/read", "params":[String: String]()])
        return Limits.parse(try reply(2), role: role, now: Date())
    }
}

// A live Process created above is the only source of a window-to-role binding.
final class Sessions {
    private var sessions: [Sister: Process] = [:]
    func live(_ role: Sister) -> Process? {
        guard let p = sessions[role], p.isRunning else { sessions[role] = nil; return nil }
        return p
    }
    func owner(of app: NSRunningApplication) -> Sister? {
        guard !app.isTerminated, app.bundleIdentifier == Codex.identifier else { return nil }
        let matches = Sister.allCases.filter { live($0)?.processIdentifier == app.processIdentifier }
        return matches.count == 1 ? matches[0] : nil
    }
    func activate(_ role: Sister) -> Bool {
        guard let p = live(role) else { return false }
        if let app = NSRunningApplication(processIdentifier: p.processIdentifier), owner(of: app) == role {
            app.unhide()
            app.activate(options: [.activateAllWindows, .activateIgnoringOtherApps])
        }
        return true
    }
    func start(_ role: Sister, verified: URL) throws {
        if !activate(role) { sessions[role] = try Codex.launch(role, app: verified) }
    }
}
