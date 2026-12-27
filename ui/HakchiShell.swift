import Cocoa
import WebKit

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var window: NSWindow!
    private var webView: WKWebView!
    private var server: Process?
    private let port = ProcessInfo.processInfo.environment["HAKCHI_PORT"] ?? "4789"

    func applicationDidFinishLaunching(_ notification: Notification) {
        startServer()
        buildWindow()
        waitForServer(attempts: 80)
        NSApp.activate(ignoringOtherApps: true)
    }

    private func startServer() {
        guard let url = Bundle.main.resourceURL?.appendingPathComponent("server/hakchi-server"),
              FileManager.default.isExecutableFile(atPath: url.path) else {
            return
        }

        let process = Process()
        process.executableURL = url
        var arguments = ["--port", port, "--parent", "\(ProcessInfo.processInfo.processIdentifier)"]
        if ProcessInfo.processInfo.environment["HAKCHI_DEMO"] == "1" {
            arguments.append("--demo")
        }
        process.arguments = arguments
        process.standardOutput = FileHandle.nullDevice
        process.standardError = FileHandle.nullDevice

        try? process.run()
        server = process
    }

    private func buildWindow() {
        window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 1180, height: 760),
            styleMask: [.titled, .closable, .miniaturizable, .resizable],
            backing: .buffered,
            defer: false)

        window.title = "hakchi"
        window.titlebarAppearsTransparent = true
        window.titleVisibility = .hidden
        window.backgroundColor = NSColor(calibratedRed: 0.039, green: 0.043, blue: 0.055, alpha: 1)
        window.minSize = NSSize(width: 980, height: 680)

        let configuration = WKWebViewConfiguration()
        configuration.preferences.setValue(true, forKey: "developerExtrasEnabled")

        webView = WKWebView(frame: .zero, configuration: configuration)
        webView.setValue(false, forKey: "drawsBackground")
        webView.allowsMagnification = false

        window.contentView = webView
        window.center()
        window.makeKeyAndOrderFront(nil)
    }

    private func waitForServer(attempts: Int) {
        guard attempts > 0 else {
            load()
            return
        }

        guard let url = URL(string: "http://127.0.0.1:\(port)/api/health") else { return }

        URLSession.shared.dataTask(with: url) { [weak self] _, response, _ in
            if let http = response as? HTTPURLResponse, http.statusCode == 200 {
                DispatchQueue.main.async { self?.load() }
            } else {
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.25) {
                    self?.waitForServer(attempts: attempts - 1)
                }
            }
        }.resume()
    }

    private func load() {
        guard let url = URL(string: "http://127.0.0.1:\(port)/?app=1") else { return }
        webView.load(URLRequest(url: url))
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {
        true
    }

    func applicationWillTerminate(_ notification: Notification) {
        server?.terminate()
    }
}

@main
struct HakchiApp {
    static func main() {
        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.regular)
        app.run()
    }
}
