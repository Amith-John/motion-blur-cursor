// Blurr for macOS (motion blur cursor): a frame-blend motion blur for the mouse pointer.
// Copies of the current cursor are drawn along the path it travelled during the last
// "shutter" interval, all equally faint, so together they read as one soft smear.
// Lives in the menu bar; settings in ~/Library/Application Support/MotionBlurCursor/settings.ini
import AppKit
import QuartzCore
import CoreVideo
import ServiceManagement

// MARK: - Settings

struct Settings {
    var auto = true          // pick ShutterMs / Count / LeadMs from the display refresh rate
    var shutterMs = 25.0
    var strength = 45.0
    var count = 16
    var leadMs = 12.0

    static var dir: URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/Application Support/MotionBlurCursor", isDirectory: true)
    }
    static var file: URL { dir.appendingPathComponent("settings.ini") }

    static let template = """
    ; Blurr settings. Save, then choose "Reload Settings" from the menu bar icon.
    ;
    ; Auto=1 picks ShutterMs, Count and LeadMs from your display's refresh rate.
    ; Set Auto=0 to use your own values below.
    Auto=1
    ; How visible the smear is, 10-90 (25 = subtle, 45 = clear, 65 = bold)
    Strength=45
    ; Blur length in ms (17 = one 60 fps frame, 33 = one 30 fps frame). Used when Auto=0.
    ShutterMs=25
    ; Copies used to draw the smear (more = smoother). Used when Auto=0.
    Count=16
    ; Predict ahead (ms) so the smear starts at the cursor tip. Raise if there's a gap,
    ; lower if the smear pokes out in front of the cursor. Used when Auto=0.
    LeadMs=12

    """

    static func load(refreshHz: Double) -> Settings {
        var s = Settings()
        let fm = FileManager.default
        try? fm.createDirectory(at: dir, withIntermediateDirectories: true)
        if !fm.fileExists(atPath: file.path) {
            try? template.write(to: file, atomically: true, encoding: .utf8)
        }
        if let text = try? String(contentsOf: file, encoding: .utf8) {
            for raw in text.components(separatedBy: .newlines) {
                let line = raw.trimmingCharacters(in: .whitespaces)
                if line.isEmpty || line.hasPrefix(";") || line.hasPrefix("#") { continue }
                guard let eq = line.firstIndex(of: "=") else { continue }
                let key = line[..<eq].trimmingCharacters(in: .whitespaces).lowercased()
                let val = line[line.index(after: eq)...].trimmingCharacters(in: .whitespaces)
                let num = Double(val)
                switch key {
                case "auto": s.auto = val != "0" && val.lowercased() != "false"
                case "strength": if let n = num, n > 0 { s.strength = min(n, 95) }
                case "shutterms": if let n = num, n > 0 { s.shutterMs = min(n, 200) }
                case "count": if let n = num, n >= 1 { s.count = min(Int(n), 60) }
                case "leadms": if let n = num, n >= 0 { s.leadMs = min(n, 30) }
                default: break
                }
            }
        }
        if s.auto {
            // macOS draws overlays about one frame behind the cursor (less than Windows),
            // so the prediction is ~1 frame here.
            switch refreshHz {
            case 200...: s.shutterMs = 25; s.count = 20; s.leadMs = 4
            case 140..<200: s.shutterMs = 25; s.count = 16; s.leadMs = 6
            case 100..<140: s.shutterMs = 30; s.count = 16; s.leadMs = 8
            default: s.shutterMs = 33; s.count = 12; s.leadMs = 14
            }
        }
        return s
    }
}

// MARK: - Pointer history

struct History {
    private var t = [Double](repeating: 0, count: 2048)
    private var x = [Double](repeating: 0, count: 2048)
    private var y = [Double](repeating: 0, count: 2048)
    private var head = 0
    private(set) var count = 0

    mutating func push(_ time: Double, _ px: Double, _ py: Double) {
        head = (head + 1) % t.count
        t[head] = time; x[head] = px; y[head] = py
        if count < t.count { count += 1 }
    }

    /// Position at `time`: interpolated in the past, predicted from recent velocity in the future.
    func sample(_ time: Double) -> CGPoint {
        let len = t.count
        var i = head
        if count == 0 { return .zero }
        if time >= t[head] {
            var j = head
            for _ in 1..<max(count, 2) {
                j = (j - 1 + len) % len
                if t[head] - t[j] >= 8 { break }
            }
            let span = t[head] - t[j]
            var px = x[head], py = y[head]
            if span > 0.5 {
                let ahead = min(time - t[head], 30)
                px += (x[head] - x[j]) / span * ahead
                py += (y[head] - y[j]) / span * ahead
            }
            return CGPoint(x: px, y: py)
        }
        var px = x[i], py = y[i]
        for _ in 1..<max(count, 2) {
            let j = (i - 1 + len) % len
            if t[j] <= time {
                let span = t[i] - t[j]
                let f = span > 0 ? (time - t[j]) / span : 0
                return CGPoint(x: x[j] + (x[i] - x[j]) * f, y: y[j] + (y[i] - y[j]) * f)
            }
            i = j; px = x[i]; py = y[i]
        }
        return CGPoint(x: px, y: py)
    }
}

// MARK: - Overlay (one transparent, click-through window per screen)

/// A window macOS is not allowed to move (by default it pushes windows below the menu bar,
/// which would shift every copy of the cursor).
final class PinnedWindow: NSWindow {
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
}

final class Overlay {
    let window: NSWindow
    let screen: NSScreen
    var layers: [CALayer] = []

    init(screen: NSScreen, copies: Int) {
        self.screen = screen
        window = PinnedWindow(contentRect: screen.frame, styleMask: .borderless, backing: .buffered, defer: false)
        window.isOpaque = false
        window.backgroundColor = .clear
        window.hasShadow = false
        window.ignoresMouseEvents = true
        window.level = .screenSaver
        window.collectionBehavior = [.canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle]
        window.isReleasedWhenClosed = false
        let view = NSView(frame: NSRect(origin: .zero, size: screen.frame.size))
        view.wantsLayer = true
        window.contentView = view
        window.setFrame(screen.frame, display: false)
        let root = view.layer!
        for _ in 0..<copies {
            let l = CALayer()
            l.opacity = 0
            l.contentsGravity = .resize
            l.actions = ["position": NSNull(), "bounds": NSNull(), "opacity": NSNull(), "contents": NSNull(), "frame": NSNull()]
            root.addSublayer(l)
            layers.append(l)
        }
        window.orderFrontRegardless()
    }

    func close() { window.orderOut(nil); window.close() }
}

// MARK: - App

final class AppDelegate: NSObject, NSApplicationDelegate {
    var statusItem: NSStatusItem!
    var pauseItem: NSMenuItem!
    var loginItem: NSMenuItem!
    var overlays: [Overlay] = []
    var settings = Settings()
    var history = History()
    var link: CVDisplayLink?
    var linkRunning = false
    var paused = false
    var lastMove = 0.0
    var lastPos = CGPoint.zero
    var anyVisible = false
    var cursorImage: CGImage?
    var cursorSize = CGSize(width: 32, height: 32)
    var hotSpot = CGPoint.zero
    var lastCursor: NSCursor?
    var pollTimer: Timer?

    func now() -> Double { CACurrentMediaTime() * 1000 }

    func applicationDidFinishLaunching(_ note: Notification) {
        setupMenu()
        reload()
        NotificationCenter.default.addObserver(self, selector: #selector(screensChanged),
            name: NSApplication.didChangeScreenParametersNotification, object: nil)

        CVDisplayLinkCreateWithActiveCGDisplays(&link)
        if let link = link {
            CVDisplayLinkSetOutputCallback(link, { _, _, _, _, _, ctx in
                let me = Unmanaged<AppDelegate>.fromOpaque(ctx!).takeUnretainedValue()
                DispatchQueue.main.async { me.tick() }
                return kCVReturnSuccess
            }, Unmanaged.passUnretained(self).toOpaque())
        }
        lastPos = NSEvent.mouseLocation
        // Cheap 50 Hz poll while idle: wakes the display-link loop as soon as the mouse moves.
        pollTimer = Timer.scheduledTimer(withTimeInterval: 0.02, repeats: true) { [weak self] _ in self?.poll() }
    }

    func refreshHz() -> Double {
        let fps = NSScreen.main?.maximumFramesPerSecond ?? 60
        return Double(fps > 0 ? fps : 60)
    }

    func reload() {
        settings = Settings.load(refreshHz: refreshHz())
        rebuildOverlays()
    }

    @objc func screensChanged() { reload() }

    func rebuildOverlays() {
        overlays.forEach { $0.close() }
        overlays = NSScreen.screens.map { Overlay(screen: $0, copies: settings.count) }
        lastCursor = nil
        updateCursorImage()
    }

    func updateCursorImage() {
        let cur = NSCursor.currentSystem ?? NSCursor.arrow
        if cur === lastCursor { return }
        lastCursor = cur
        let img = cur.image
        var rect = NSRect(origin: .zero, size: img.size)
        cursorImage = img.cgImage(forProposedRect: &rect, context: nil, hints: nil)
        cursorSize = img.size
        hotSpot = cur.hotSpot
        for o in overlays {
            for l in o.layers {
                l.contents = cursorImage
                l.contentsScale = o.screen.backingScaleFactor
                l.bounds = CGRect(origin: .zero, size: cursorSize)
            }
        }
    }

    func poll() {
        let p = NSEvent.mouseLocation
        if p != lastPos && !paused && !linkRunning, let link = link {
            history.push(now() - 1, Double(lastPos.x), Double(lastPos.y))
            CVDisplayLinkStart(link)
            linkRunning = true
        }
    }

    func tick() {
        let t = now()
        let p = NSEvent.mouseLocation
        if p != lastPos { lastMove = t }
        lastPos = p
        history.push(t, Double(p.x), Double(p.y))
        if !paused { updateCursorImage() }

        let n = settings.count
        var pts = [CGPoint](repeating: .zero, count: n)
        for i in 0..<n {
            let delay = Double(i) * settings.shutterMs / Double(n) - settings.leadMs
            pts[i] = history.sample(t - delay)
        }
        // Opacity per copy: only copies within about one cursor-width overlap at any spot.
        var spread = 0.0
        if n > 1 { spread = hypot(Double(pts[0].x - pts[n - 1].x), Double(pts[0].y - pts[n - 1].y)) }
        let spacing = n > 1 ? spread / Double(n - 1) : 1
        let overlap = spacing > 0.01 ? max(1, min(Double(n), Double(cursorSize.width) * 0.6 / spacing)) : Double(n)
        let total = max(0.01, min(0.99, settings.strength / 100))
        let copyAlpha = Float(1 - pow(1 - total, 1 / overlap.rounded()))

        CATransaction.begin()
        CATransaction.setDisableActions(true)
        anyVisible = false
        for o in overlays {
            // Where the overlay really is (not where we asked it to be), so copies line up exactly.
            let f = o.window.frame
            for (i, l) in o.layers.enumerated() where i < n {
                let q = pts[i]
                let dist = hypot(Double(q.x - p.x), Double(q.y - p.y))
                let onScreen = f.insetBy(dx: -cursorSize.width, dy: -cursorSize.height).contains(q)
                let a: Float = (paused || dist < 1 || !onScreen) ? 0 : copyAlpha
                if a > 0 {
                    anyVisible = true
                    // Layer coords: origin bottom-left of this screen; hotspot is from the image's top-left.
                    l.position = CGPoint(x: q.x - f.minX - hotSpot.x + cursorSize.width / 2,
                                         y: q.y - f.minY + hotSpot.y - cursorSize.height / 2)
                }
                if l.opacity != a { l.opacity = a }
            }
        }
        CATransaction.commit()

        if !anyVisible && t - lastMove > 100, let link = link {
            CVDisplayLinkStop(link)
            linkRunning = false
        }
    }

    // MARK: Menu

    // Soft rounded pointer, drawn as a template image so macOS tints it for light/dark menu bars.
    static func menuBarIcon() -> NSImage {
        let img = NSImage(size: NSSize(width: 18, height: 18), flipped: true) { r in
            let s: CGFloat = 13.5
            let ox = r.midX - s * 0.52, oy = r.midY - s * 0.50
            let u: [(CGFloat, CGFloat)] = [(0.10, 0.06), (0.30, 0.94), (0.46, 0.60), (0.94, 0.52)]
            let p = NSBezierPath()
            for (i, pt) in u.enumerated() {
                let q = NSPoint(x: ox + pt.0 * s, y: oy + pt.1 * s)
                if i == 0 { p.move(to: q) } else { p.line(to: q) }
            }
            p.close()
            p.lineJoinStyle = .round
            p.lineWidth = s * 0.13
            NSColor.black.setFill(); NSColor.black.setStroke()
            p.fill(); p.stroke()
            return true
        }
        img.isTemplate = true
        img.accessibilityDescription = "Blurr"
        return img
    }

    func setupMenu() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let b = statusItem.button {
            b.image = Self.menuBarIcon()
        }
        let menu = NSMenu()
        menu.addItem(withTitle: "Blurr", action: nil, keyEquivalent: "").isEnabled = false
        menu.addItem(.separator())
        pauseItem = menu.addItem(withTitle: "Pause", action: #selector(togglePause), keyEquivalent: "p")
        menu.addItem(withTitle: "Edit Settings…", action: #selector(editSettings), keyEquivalent: ",")
        menu.addItem(withTitle: "Reload Settings", action: #selector(reloadSettings), keyEquivalent: "r")
        loginItem = menu.addItem(withTitle: "Open at Login", action: #selector(toggleLogin), keyEquivalent: "")
        loginItem.state = SMAppService.mainApp.status == .enabled ? .on : .off
        menu.addItem(.separator())
        menu.addItem(withTitle: "Quit", action: #selector(quit), keyEquivalent: "q")
        for item in menu.items { item.target = self }
        statusItem.menu = menu
    }

    @objc func togglePause() {
        paused.toggle()
        pauseItem.title = paused ? "Resume" : "Pause"
        for o in overlays { for l in o.layers { l.opacity = 0 } }
    }

    @objc func editSettings() {
        _ = Settings.load(refreshHz: refreshHz()) // make sure the file exists
        NSWorkspace.shared.open(Settings.file)
    }

    @objc func reloadSettings() { reload() }

    @objc func toggleLogin() {
        do {
            if SMAppService.mainApp.status == .enabled { try SMAppService.mainApp.unregister() }
            else { try SMAppService.mainApp.register() }
        } catch {
            let alert = NSAlert()
            alert.messageText = "Couldn't change Open at Login"
            alert.informativeText = "Move the app to your Applications folder and try again.\n\n\(error.localizedDescription)"
            alert.runModal()
        }
        loginItem.state = SMAppService.mainApp.status == .enabled ? .on : .off
    }

    @objc func quit() { NSApp.terminate(nil) }
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
