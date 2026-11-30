import Cocoa
import CoreGraphics

// Apple virtual key codes identify physical keys independently of the input method.
let physicalKeys: [Int64: String] = [
    0:"KeyA", 1:"KeyS", 2:"KeyD", 3:"KeyF", 4:"KeyH", 5:"KeyG", 6:"KeyZ", 7:"KeyX",
    8:"KeyC", 9:"KeyV", 10:"IntlBackslash", 11:"KeyB", 12:"KeyQ", 13:"KeyW", 14:"KeyE",
    15:"KeyR", 16:"KeyY", 17:"KeyT", 18:"Digit1", 19:"Digit2", 20:"Digit3", 21:"Digit4",
    22:"Digit6", 23:"Digit5", 24:"Equal", 25:"Digit9", 26:"Digit7", 27:"Minus",
    28:"Digit8", 29:"Digit0", 30:"BracketRight", 31:"KeyO", 32:"KeyU", 33:"BracketLeft",
    34:"KeyI", 35:"KeyP", 36:"Enter", 37:"KeyL", 38:"KeyJ", 39:"Quote", 40:"KeyK",
    41:"Semicolon", 42:"Backslash", 43:"Comma", 44:"Slash", 45:"KeyN", 46:"KeyM",
    47:"Period", 48:"Tab", 49:"Space", 50:"Backquote", 51:"Backspace", 53:"Escape",
    54:"MetaRight", 55:"MetaLeft", 56:"ShiftLeft", 57:"CapsLock", 58:"AltLeft",
    59:"ControlLeft", 60:"ShiftRight", 61:"AltRight", 62:"ControlRight", 64:"F17",
    65:"NumpadDecimal", 67:"NumpadMultiply", 69:"NumpadAdd", 71:"NumLock", 72:"AudioVolumeUp",
    73:"AudioVolumeDown", 74:"AudioVolumeMute", 75:"NumpadDivide", 76:"NumpadEnter",
    78:"NumpadSubtract", 79:"F18", 80:"F19", 81:"NumpadEqual", 82:"Numpad0", 83:"Numpad1",
    84:"Numpad2", 85:"Numpad3", 86:"Numpad4", 87:"Numpad5", 88:"Numpad6", 89:"Numpad7",
    90:"F20", 91:"Numpad8", 92:"Numpad9", 93:"IntlYen", 94:"IntlRo",
    96:"F5", 97:"F6", 98:"F7", 99:"F3", 100:"F8", 101:"F9", 103:"F11", 105:"F13",
    106:"F16", 107:"F14", 109:"F10", 111:"F12", 113:"F15", 114:"Insert", 115:"Home",
    116:"PageUp", 117:"Delete", 118:"F4", 119:"End", 120:"F2", 121:"PageDown",
    122:"F1", 123:"ArrowLeft", 124:"ArrowRight", 125:"ArrowDown", 126:"ArrowUp"
]

typealias BuddyEvent = [String: Any]

final class InputMonitor {
    private var tap: CFMachPort?
    private var source: CFRunLoopSource?
    private let deliver: (BuddyEvent) -> Void
    private var lastMove: Double = -.infinity
    private var pendingMove: BuddyEvent?
    private var lastButtons = 0
    private var flushTimer: Timer?

    init(deliver: @escaping (BuddyEvent) -> Void) { self.deliver = deliver }
    var running: Bool { tap != nil }

    func start() -> Bool {
        if running { return true }
        guard CGPreflightListenEventAccess() else { return false }
        let events: [CGEventType] = [.keyDown, .keyUp, .flagsChanged, .mouseMoved, .leftMouseDragged,
            .rightMouseDragged, .otherMouseDragged, .leftMouseDown, .leftMouseUp, .rightMouseDown,
            .rightMouseUp, .otherMouseDown, .otherMouseUp, .scrollWheel]
        let mask = events.reduce(CGEventMask(0)) { $0 | (CGEventMask(1) << $1.rawValue) }
        guard let port = CGEvent.tapCreate(tap: .cgSessionEventTap, place: .tailAppendEventTap,
            options: .listenOnly, eventsOfInterest: mask, callback: { _, type, event, info in
                if let info = info {
                    Unmanaged<InputMonitor>.fromOpaque(info).takeUnretainedValue().handle(type, event)
                }
                return Unmanaged.passUnretained(event)
            }, userInfo: Unmanaged.passUnretained(self).toOpaque()) else { return false }
        let runSource = CFMachPortCreateRunLoopSource(nil, port, 0)
        tap = port; source = runSource
        CFRunLoopAddSource(CFRunLoopGetMain(), runSource, .commonModes)
        CGEvent.tapEnable(tap: port, enable: true)
        return true
    }

    func stop() {
        flushTimer?.invalidate(); flushTimer = nil; pendingMove = nil
        if let source = source { CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes) }
        if let tap = tap { CGEvent.tapEnable(tap: tap, enable: false); CFMachPortInvalidate(tap) }
        source = nil; tap = nil; lastButtons = 0; lastMove = -.infinity
    }

    private func handle(_ type: CGEventType, _ event: CGEvent) {
        if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
            deliver(["kind":"reset"])
            if let tap = tap, CGPreflightListenEventAccess() { CGEvent.tapEnable(tap: tap, enable: true) }
            return
        }
        if type == .keyDown || type == .keyUp || type == .flagsChanged {
            let key = event.getIntegerValueField(.keyboardEventKeycode)
            guard let code = physicalKeys[key] else { return }
            let down: Bool
            if type == .flagsChanged {
                down = key == 57 ? event.flags.contains(.maskAlphaShift)
                                  : CGEventSource.keyState(.combinedSessionState, key: CGKeyCode(key))
            } else { down = type == .keyDown }
            deliver(["kind":"key","code":code,"down":down])
        } else if type == .scrollWheel {
            let x = event.getDoubleValueField(.scrollWheelEventPointDeltaAxis2)
            let y = event.getDoubleValueField(.scrollWheelEventPointDeltaAxis1)
            let dx = x != 0 ? x : Double(event.getIntegerValueField(.scrollWheelEventDeltaAxis2))
            let dy = y != 0 ? y : Double(event.getIntegerValueField(.scrollWheelEventDeltaAxis1))
            if dx != 0 || dy != 0 { deliver(["kind":"wheel","dx":-dx,"dy":-dy]) }
        } else {
            let p = event.location
            var screen = CGMainDisplayID(), count: UInt32 = 0
            if CGGetDisplaysWithPoint(p, 1, &screen, &count) != .success || count == 0 { screen = CGMainDisplayID() }
            let bounds = CGDisplayBounds(screen)
            var buttons = 0
            for (button, mask) in [(CGMouseButton.left, 1), (.right, 2), (.center, 4)] {
                if CGEventSource.buttonState(.combinedSessionState, button:button) { buttons |= mask }
            }
            switch type {
            case .leftMouseDown: buttons |= 1
            case .leftMouseUp: buttons &= ~1
            case .rightMouseDown: buttons |= 2
            case .rightMouseUp: buttons &= ~2
            case .otherMouseDown, .otherMouseUp:
                if event.getIntegerValueField(.mouseEventButtonNumber)==2 {
                    if type == .otherMouseDown { buttons |= 4 } else { buttons &= ~4 }
                }
            default: break
            }
            let packet: BuddyEvent = ["kind":"pointer","buttons":buttons,
                "x":min(1,max(0,(p.x-bounds.minX)/max(1,bounds.width))),
                "y":min(1,max(0,(p.y-bounds.minY)/max(1,bounds.height)))]
            pendingMove = packet
            let now = ProcessInfo.processInfo.systemUptime
            if buttons != lastButtons || now-lastMove >= 1/30.0 {
                flushMove()
            } else if flushTimer == nil {
                let timer=Timer(timeInterval:max(0.001,1/30.0-(now-lastMove)),repeats:false){ [weak self] _ in self?.flushMove() }
                flushTimer=timer; RunLoop.main.add(timer,forMode:.common)
            }
            lastButtons = buttons
        }
    }

    private func flushMove() {
        flushTimer?.invalidate(); flushTimer=nil
        if let packet=pendingMove { deliver(packet); lastMove=ProcessInfo.processInfo.systemUptime }
        pendingMove=nil
    }
}
