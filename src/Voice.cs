using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Media; using System.Net.WebSockets; using System.Runtime.InteropServices; using System.Speech.Synthesis; using System.Text; using System.Threading; using System.Threading.Tasks; using System.Web.Script.Serialization;
namespace ShowMe {
    /// <summary>Speaks with a Windows voice when there is one for the language, otherwise with Gemini Live.</summary>
    public class Voice {
        readonly Config C; SpeechSynthesizer synth; SoundPlayer player; CancellationTokenSource now; public Voice(Config c) { C = c; }
        static readonly JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = 64000000 };
        public void Hush() { try { now?.Cancel(); synth?.SpeakAsyncCancelAll(); player?.Stop(); } catch { } }
        public void Say(string text) {
            Hush(); if (!C.Voice || Config.Quiet || string.IsNullOrWhiteSpace(text)) return;
            try { synth = synth ?? new SpeechSynthesizer(); var v = synth.GetInstalledVoices().FirstOrDefault(x => x.Enabled && x.VoiceInfo.Culture.TwoLetterISOLanguageName == C.Lang && x.VoiceInfo.Gender == VoiceGender.Female) ?? synth.GetInstalledVoices().FirstOrDefault(x => x.Enabled && x.VoiceInfo.Culture.TwoLetterISOLanguageName == C.Lang);
                if (v != null) { synth.SelectVoice(v.VoiceInfo.Name); synth.SpeakAsync(text); return; } } catch { }
            if (C.Service == "local" || C.Key == "") return;
            var t = now = new CancellationTokenSource(TimeSpan.FromSeconds(25)); Task.Run(async () => { try { var w = await Live(text, t.Token); if (w != null && !t.IsCancellationRequested) { player = new SoundPlayer(new MemoryStream(w)); player.Play(); } } catch { } });
        }
        async Task<byte[]> Live(string text, CancellationToken stop) {
            using (var ws = new ClientWebSocket()) {
                await ws.ConnectAsync(new Uri("wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.v1beta.GenerativeService.BidiGenerateContent?key=" + Uri.EscapeDataString(C.Key)), stop);
                Task Send(object o) => ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(J.Serialize(o))), WebSocketMessageType.Text, true, stop);
                await Send(new { setup = new { model = "models/gemini-live-1", generationConfig = new { responseModalities = new[] { "AUDIO" } }, systemInstruction = new { parts = new[] { new { text = "Read the given sentence aloud in " + Words.Full(C.Lang) + ", warm and clear, word for word. Say nothing else." } } } } });
                var pcm = new MemoryStream(); var buf = new byte[65536]; bool asked = false;
                while (ws.State == WebSocketState.Open) {
                    var m = new MemoryStream(); WebSocketReceiveResult r; do { r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), stop); m.Write(buf, 0, r.Count); } while (!r.EndOfMessage); if (r.MessageType == WebSocketMessageType.Close) break;
                    var d = J.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(m.ToArray()));
                    if (d.ContainsKey("setupComplete") && !asked) { asked = true; await Send(new { clientContent = new { turns = new[] { new { role = "user", parts = new[] { new { text } } } }, turnComplete = true } }); }
                    if (d.TryGetValue("serverContent", out var o) && o is Dictionary<string, object> sc) {
                        if (sc.TryGetValue("modelTurn", out var mt)) foreach (Dictionary<string, object> p in (System.Collections.ArrayList)((Dictionary<string, object>)mt)["parts"]) if (p.TryGetValue("inlineData", out var i)) { var b = Convert.FromBase64String((string)((Dictionary<string, object>)i)["data"]); pcm.Write(b, 0, b.Length); }
                        if (sc.ContainsKey("turnComplete")) break; }
                }
                return pcm.Length == 0 ? null : Wav(pcm.ToArray(), 24000);
            }
        }
        static byte[] Wav(byte[] p, int hz) { var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + p.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(hz); w.Write(hz * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(p.Length); w.Write(p); return m.ToArray(); }

        // microphone, only while the person asked for it
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int mciSendString(string c, StringBuilder r, int n, IntPtr h);
        static int Mci(string c) => mciSendString(c, null, 0, IntPtr.Zero);
        public bool Recording;
        public bool Start() { Hush(); Mci("close rec"); if (Mci("open new Type waveaudio Alias rec") != 0) return false; Mci("set rec time format ms bitspersample 16 channels 1 samplespersec 16000 bytespersec 32000 alignment 2"); return Recording = Mci("record rec") == 0; }
        /// <summary>Loudest sample of a 16-bit recording, 0..32767. Very quiet means the microphone is off or muted.</summary>
        public static int Peak(byte[] wav) {
            int at = 12; while (at + 8 <= wav.Length) { var id = Encoding.ASCII.GetString(wav, at, 4); int n = BitConverter.ToInt32(wav, at + 4); if (id == "data") { at += 8; break; } at += 8 + n + (n & 1); }
            int peak = 0; for (int i = at; i + 1 < wav.Length; i += 2) { int v = Math.Abs((int)BitConverter.ToInt16(wav, i)); if (v > peak) peak = v; } return peak; }
        public byte[] Finish() { Recording = false; var f = Path.Combine(Path.GetTempPath(), "showme_" + Guid.NewGuid().ToString("N") + ".wav"); try { Mci("stop rec"); Mci("save rec \"" + f + "\" wait"); Mci("close rec"); return File.Exists(f) ? File.ReadAllBytes(f) : null; } finally { try { File.Delete(f); } catch { } } }
    }
}
