import Foundation
import CryptoKit
import Darwin

enum Local {
    static let fm = FileManager.default
    static let root = fm.homeDirectoryForCurrentUser.appendingPathComponent("Library/Application Support/Starfolio", isDirectory: true)

    @discardableResult static func folder(_ url: URL, create: Bool) throws -> URL {
        if create && !fm.fileExists(atPath: url.path) {
            try fm.createDirectory(at: url, withIntermediateDirectories: true,
                                   attributes: [.posixPermissions: 0o700])
        }
        let flags = try url.resourceValues(forKeys: [.isDirectoryKey, .volumeIsLocalKey, .isSymbolicLinkKey])
        guard flags.isDirectory == true, flags.volumeIsLocal == true, flags.isSymbolicLink != true,
              url.resolvingSymlinksInPath().path == url.standardizedFileURL.path else { throw LocalProblem.unsafe }
        return url
    }

    static func profile(_ role: Sister, create: Bool) throws -> (home: URL, browser: URL) {
        let base = try folder(root, create: create)
        let item = try folder(base.appendingPathComponent(role.rawValue), create: create)
        return (try folder(item.appendingPathComponent("codex"), create: create),
                try folder(item.appendingPathComponent("desktop"), create: create))
    }

    static func read(_ file: URL, limit: Int) throws -> Data? {
        let fd = open(file.path, O_RDONLY | O_NOFOLLOW | O_NONBLOCK | O_CLOEXEC)
        if fd == -1 && errno == ENOENT { return nil }
        guard fd >= 0 else { throw LocalProblem.unsafe }
        let input = FileHandle(fileDescriptor: fd, closeOnDealloc: true)
        defer { try? input.close() }
        var info = stat()
        guard fstat(fd, &info) == 0, (info.st_mode & mode_t(S_IFMT)) == mode_t(S_IFREG),
              info.st_nlink == 1, info.st_size <= limit else { throw LocalProblem.unsafe }
        let bytes = try input.read(upToCount: limit + 1) ?? Data()
        guard bytes.count <= limit else { throw LocalProblem.invalid }
        return bytes
    }

    static func write(_ data: Data, to url: URL) throws {
        let temp = url.deletingLastPathComponent().appendingPathComponent(".starfolio-" + UUID().uuidString)
        let fd = open(temp.path, O_WRONLY | O_CREAT | O_EXCL | O_NOFOLLOW | O_CLOEXEC, 0o600)
        guard fd >= 0 else { throw LocalProblem.invalid }
        let output = FileHandle(fileDescriptor: fd, closeOnDealloc: true)
        defer { try? output.close(); try? fm.removeItem(at: temp) }
        try output.write(contentsOf: data)
        try output.synchronize()
        guard rename(temp.path, url.path) == 0 else { throw LocalProblem.invalid }
    }

    static func projects() throws -> [Project] {
        let file = try folder(root, create: true).appendingPathComponent("projects.json")
        guard let data = try read(file, limit: 2_000_000) else { return [] }
        return try JSONDecoder().decode([Project].self, from: data)
    }

    static func save(_ items: [Project]) throws {
        let file = try folder(root, create: true).appendingPathComponent("projects.json")
        let data = try JSONEncoder().encode(items)
        guard data.count <= 2_000_000 else { throw LocalProblem.invalid }
        try write(data, to: file)
    }
}

struct Handoff {
    let directory: URL
    let original: Data?
    let text: String
    static let limit = 256 * 1024
    static let name = "CODEX_HANDOFF.md"
    static func digest(_ data: Data) -> String {
        SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
    }
    var bookmark: String {
        let data = Data(text.utf8)
        return "\(data.count)-" + Self.digest(data)
    }
    func delta(since bookmark: String?) -> String {
        let parts = (bookmark ?? "").split(separator: "-")
        let data = Data(text.utf8)
        guard parts.count == 2, let count = Int(parts[0]), count >= 0, count <= data.count,
              Self.digest(Data(data.prefix(count))) == String(parts[1]) else { return text }
        return String(decoding: data.dropFirst(count), as: UTF8.self)
    }
    init(directory: URL) throws {
        self.directory = try Local.folder(directory, create: false)
        let raw = try Local.read(directory.appendingPathComponent(Self.name), limit: Self.limit)
        original = raw
        guard let string = String(data: raw ?? Data(), encoding: .utf8) else { throw LocalProblem.invalid }
        text = string
    }
    func save(_ draft: String) throws -> Handoff {
        let data = Data(draft.utf8)
        guard data.count <= Self.limit else { throw LocalProblem.invalid }
        let dir = try Local.folder(directory, create: false)
        let fd = open(dir.path, O_RDONLY | O_DIRECTORY | O_NOFOLLOW | O_CLOEXEC)
        guard fd >= 0 else { throw LocalProblem.unsafe }
        defer { Darwin.close(fd) }
        guard flock(fd, LOCK_EX | LOCK_NB) == 0 else { throw LocalProblem.changed }
        defer { flock(fd, LOCK_UN) }
        let file = directory.appendingPathComponent(Self.name)
        guard try Local.read(file, limit: Self.limit) == original else { throw LocalProblem.changed }
        try Local.write(data, to: file)
        return try Handoff(directory: directory)
    }
}
