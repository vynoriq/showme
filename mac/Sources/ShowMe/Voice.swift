import AVFoundation
import Foundation
import ShowMeCore

/// Speaks each step with a Mac voice of the chosen language, and records the microphone when asked.
@MainActor
final class Voice {
    let config: Config
    private let synth = AVSpeechSynthesizer()
    private var recorder: AVAudioRecorder?
    private var file: URL?

    init(config: Config) { self.config = config }

    var recording: Bool { recorder != nil }

    func hush() {
        if synth.isSpeaking { synth.stopSpeaking(at: .immediate) }
    }

    /// Says the text when speaking is on. Stays quiet when this Mac has no voice for the language.
    func say(_ text: String) {
        hush()
        let t = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if !config.voice || Config.quiet || t.isEmpty { return }
        let u = AVSpeechUtterance(string: t)
        let voices = AVSpeechSynthesisVoice.speechVoices().filter { $0.language.hasPrefix(config.lang) }
        if let v = voices.first(where: { $0.quality == .enhanced }) ?? voices.first {
            u.voice = v
        } else if config.lang != "en" {
            return
        }
        synth.speak(u)
    }

    // ---- microphone, only while the person asked for it

    func start() -> Bool {
        hush()
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("showme_\(UUID().uuidString).wav")
        let settings: [String: Any] = [
            AVFormatIDKey: Int(kAudioFormatLinearPCM),
            AVSampleRateKey: 16000.0,
            AVNumberOfChannelsKey: 1,
            AVLinearPCMBitDepthKey: 16,
            AVLinearPCMIsFloatKey: false,
            AVLinearPCMIsBigEndianKey: false,
        ]
        guard let r = try? AVAudioRecorder(url: url, settings: settings), r.record() else { return false }
        recorder = r
        file = url
        return true
    }

    /// Stops recording and returns the WAV bytes, then deletes the file.
    func finish() -> Data? {
        recorder?.stop()
        recorder = nil
        guard let f = file else { return nil }
        file = nil
        defer { try? FileManager.default.removeItem(at: f) }
        return try? Data(contentsOf: f)
    }
}
