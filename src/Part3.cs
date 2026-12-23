using System; using System.Collections; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Security.Cryptography; using System.Speech.Recognition; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Threading.Tasks; using System.Web.Script.Serialization;
namespace ShowMe {
    /// <summary>Talk, old AI chats, video helpers and the phone inbox.</summary>
    public partial class Skills {
        static (string, string, string)? Understand3(string t) {
            Match m;
            // talk
            if (M(t, @"^(let'?s talk|talk to me|let'?s chat|chat with me|start talking|baat karo|baat karte hain)$").Success) return ("talk", "start", "");
            if (M(t, @"^(stop talking|bye|goodbye|good bye|that'?s all|end (the )?(chat|talk)|stop (the )?chat|khuda hafiz|allah hafiz)$").Success) return ("talk", "stop", "");
            // old chats
            if ((m = M(t, @"^(?:what did i (?:ask|say|tell)(?: chatgpt| claude| gemini| the ai| ai)? (?:about|on|regarding)|search (?:my )?(?:old |ai )?chats (?:for|about)|find (?:in )?(?:my )?(?:old |ai )?chats?(?: about)?|did i (?:ever )?ask (?:about )?)\s+(.+)$")).Success) return ("chats", "find", m.Groups[1].Value);
            // video helpers
            if ((m = M(t, @"^(?:cut|remove|trim) (?:the |all )?(?:silences?|silent parts|pauses|gaps)(?: (?:from|in|of) (.+))?$")).Success) return ("video", "silence", m.Groups[1].Value);
            if ((m = M(t, @"^(?:make|create|add|write|generate) (?:the )?(?:subtitles?|captions?|srt)(?: (?:for|to|of) (.+))?$")).Success) return ("video", "subs", m.Groups[1].Value);
            if (M(t, @"^install ffmpeg$").Success) return ("video", "install", "");
            // phone inbox
            if (M(t, @"^(?:check |any |show )?(?:my )?(?:phone (?:inbox|notes|messages)|notes from (?:my )?phone)$").Success) return ("phone", "check", "");
            return null; }

        // ---- talk: back and forth, the answer shown and spoken. Each turn: hold Ctrl + Alt + Space, or type.
        public bool Talking; readonly List<string> chat = new List<string>();
        async Task<bool> Talk(string act, string text) {
            if (act == "start") { if (!C.Ready) { await Tell("Talking needs your Gemini key or a local AI. Add it in Settings.", false); return true; } Talking = true; chat.Clear(); Log("talk", "Started"); await Tell("Let's talk. Hold Ctrl + Alt + Space and speak, or type. Say “bye” to stop.", false); Say("Let's talk. What is on your mind?"); return true; }
            if (act == "stop") { Talking = false; Log("talk", "Ended"); await Tell("OK, talk ended.", false); Say("Bye for now."); return true; }
            chat.Add("Person: " + text); if (chat.Count > 16) chat.RemoveRange(0, chat.Count - 16);
            var a = (await new Brain(C).Write("You are ShowMe, a warm, helpful assistant on the person's Windows PC, in a spoken conversation. Answer in " + Words.Full(C.Lang) + " in 1 to 3 short sentences, like speaking. No lists, no markdown. If you do not know, say so. Never ask for passwords.", string.Join("\n", chat) + "\nShowMe:", CancellationToken.None)).Trim();
            if (a == "") a = "Sorry, I did not catch that."; chat.Add("ShowMe: " + a); await Tell(a, false); Say(a); return true; }

        // ---- old AI chats: exports from ChatGPT, Claude or Gemini (Google Takeout), read only on this PC
        public static string ChatsFolder => Environment.GetEnvironmentVariable("SHOWME_DATA") is string d && d != "" ? Path.Combine(d, "Chats") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ShowMe", "Chats");
        /// <summary>Tests: never open File Explorer.</summary>
        public static bool NoWindows;
        public class Chat { public string From = "", Title = "", Text = ""; public DateTime At; }
        static List<Chat> chatsCache; static DateTime chatsAt;
        public static List<Chat> LoadChats(string folder = null) {
            folder = folder ?? ChatsFolder; var list = new List<Chat>(); if (!Directory.Exists(folder)) return list;
            var j = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 1000 };
            DateTime Unix(object o) { try { return DateTimeOffset.FromUnixTimeMilliseconds((long)(Convert.ToDouble(o, CultureInfo.InvariantCulture) * 1000)).LocalDateTime; } catch { return DateTime.MinValue; } }
            DateTime Iso(object o) => DateTime.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.MinValue;
            foreach (var f in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories)) {
                object root; try { root = j.DeserializeObject(File.ReadAllText(f)); } catch { continue; } if (!(root is object[] arr)) continue;
                foreach (var item in arr) { if (!(item is Dictionary<string, object> c)) continue;
                    if (c.ContainsKey("mapping")) {   // ChatGPT
                        var sb = new StringBuilder(); if (c["mapping"] is Dictionary<string, object> map) foreach (var n in map.Values) { var parts = At(n, "message", "content", "parts") as object[]; var who = Str(n, "message", "author", "role"); if (parts == null || who == "system") continue; foreach (var p in parts) if (p is string s && s.Trim() != "") sb.Append(who == "user" ? "\nYou: " : "\nAI: ").Append(s); }
                        list.Add(new Chat { From = "ChatGPT", Title = Str(c, "title"), Text = sb.ToString(), At = Unix(At(c, "create_time")) }); }
                    else if (c.ContainsKey("chat_messages")) {   // Claude
                        var sb = new StringBuilder(); foreach (var msg in (At(c, "chat_messages") as object[]) ?? new object[0]) sb.Append(Str(msg, "sender") == "human" ? "\nYou: " : "\nAI: ").Append(Str(msg, "text"));
                        list.Add(new Chat { From = "Claude", Title = Str(c, "name"), Text = sb.ToString(), At = Iso(At(c, "created_at")) }); }
                    else if (Str(c, "header").Contains("Gemini") || Str(c, "title").StartsWith("Prompted")) {   // Gemini, Google Takeout My Activity
                        var t = Regex.Replace(Str(c, "title"), @"^Prompted\s*", ""); var html = string.Join(" ", ((At(c, "safeHtmlItem") as object[]) ?? new object[0]).Select(h => Str(h, "html")));
                        list.Add(new Chat { From = "Gemini", Title = t.Length > 80 ? t.Substring(0, 80) + "…" : t, Text = "You: " + t + "\nAI: " + System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), At = Iso(At(c, "time")) }); } } }
            return list; }
        async Task<bool> Chats(string q) {
            if (chatsCache == null || DateTime.Now - chatsAt > TimeSpan.FromMinutes(10)) { await Busy("Reading your old chats"); chatsCache = await Task.Run(() => LoadChats()); chatsAt = DateTime.Now; }
            if (chatsCache.Count == 0) { Directory.CreateDirectory(ChatsFolder); await Tell("No chats yet. Put your ChatGPT, Claude or Gemini export (the .json file) in Documents\\ShowMe\\Chats. They stay on this PC.", false); if (!Dry && !NoWindows) Process.Start("explorer.exe", "\"" + ChatsFolder + "\"")?.Dispose(); return true; }
            var words = Regex.Split(q.ToLower(), @"\W+").Where(w => w.Length > 2 && !new[] { "the", "and", "for", "about", "what", "did", "ask" }.Contains(w)).Select(w => w.Length > 4 && w.EndsWith("ies") ? w.Substring(0, w.Length - 3) + "y" : w.Length > 4 && w.EndsWith("es") && !w.EndsWith("ses") ? w.Substring(0, w.Length - 1) : w.Length > 3 && w.EndsWith("s") && !w.EndsWith("ss") ? w.Substring(0, w.Length - 1) : w).ToList(); if (words.Count == 0) words.Add(q.ToLower());
            var hits = chatsCache.Select(c => (c, s: words.Sum(w => Regex.Matches(c.Title.ToLower(), Regex.Escape(w)).Count * 5 + Math.Min(10, Regex.Matches(c.Text.ToLower(), Regex.Escape(w)).Count)))).Where(x => x.s > 0).OrderByDescending(x => x.s).ThenByDescending(x => x.c.At).Take(6).ToList();
            if (hits.Count == 0) { await Tell("Nothing in your " + chatsCache.Count + " old chats about “" + q + "”.", false); return true; }
            string Snip(Chat c) { var t = c.Text; int i = words.Select(w => t.ToLower().IndexOf(w)).Where(x => x >= 0).DefaultIfEmpty(0).Min(); var s = t.Substring(Math.Max(0, i - 60)); return Short(s.Replace("\n", "  "), 260); }
            Keep("chats", hits.Select(h => new Answer { Title = h.c.From + ": " + (h.c.Title == "" ? "(no title)" : h.c.Title), Text = (h.c.At > DateTime.MinValue ? h.c.At.ToString("d MMM yyyy") + " · " : "") + Snip(h.c) }));
            await Show("chats", hits.Count + " found. " + string.Join("   ·   ", hits.Take(3).Select(h => h.c.From + ": " + Short(h.c.Title, 50) + (h.c.At > DateTime.MinValue ? " (" + h.c.At.ToString("MMM yyyy") + ")" : ""))) + "   (more: main window → Answers)", "I found " + hits.Count + ". The best one is " + hits[0].c.Title, "Chats: " + q); return true; }

        // ---- video helpers, with ffmpeg on this PC
        public static string FFmpeg() { var own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Links", "ffmpeg.exe"); if (File.Exists(own)) return own;
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')) { try { var f = Path.Combine(d.Trim(), "ffmpeg.exe"); if (File.Exists(f)) return f; } catch { } } return null; }
        static readonly string[] VideoExt = { ".mp4", ".mov", ".mkv", ".avi", ".webm", ".m4v", ".mp3", ".wav", ".m4a" };
        FileInfo PickVideo(string arg) {
            var a = Regex.Replace(arg.Trim().Trim('"'), @"^(this|the|my|that)\s+(video|clip|file|recording)$", "", RegexOptions.IgnoreCase).Trim();
            if (a != "" && File.Exists(a)) return new FileInfo(a);
            var clip = (Clipboard() ?? "").Trim().Trim('"'); if (File.Exists(clip) && VideoExt.Contains(Path.GetExtension(clip).ToLower())) return new FileInfo(clip);
            if (a != "") return Sys.FindFiles(Regex.Replace(a, @"\b(video|clip)\b", "").Trim()).FirstOrDefault(f => VideoExt.Contains(f.Extension.ToLower()));
            return null; }
        static async Task<(int code, string err)> Run(string exe, string args, int maxSecs = 1800) {
            var p = new Process { StartInfo = new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true } }; var err = new StringBuilder();
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (err) err.AppendLine(e.Data); }; p.Start(); p.BeginErrorReadLine(); p.BeginOutputReadLine();
            await Task.Run(() => { if (!p.WaitForExit(maxSecs * 1000)) try { p.Kill(); } catch { } }); return (p.ExitCode, err.ToString()); }
        static string Q(string f) => "\"" + f + "\"";
        /// <summary>Times to keep, from ffmpeg's silence report.</summary>
        public static List<(double a, double b)> Kept(string report, double total, double pad = 0.15) {
            var keep = new List<(double, double)>(); double at = 0;
            foreach (Match m in Regex.Matches(report, @"silence_start: (-?[\d.]+)[\s\S]*?silence_end: ([\d.]+)")) { double s = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) + pad, e = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) - pad; if (s - at > 0.05) keep.Add((at, s)); at = Math.Max(at, e); }
            if (total - at > 0.05) keep.Add((at, total)); return keep; }
        async Task<bool> VideoTool(string act, string arg) {
            if (act == "install") { if (FFmpeg() != null) { await Tell("ffmpeg is already installed.", false); return true; } if (!await Sure("Install ffmpeg, the free video tool, with Windows' own winget? It is about 100 MB.")) { await Tell("OK, not installed.", false); return true; } if (Dry) { await Tell("Test: install", false); return true; }
                await Busy("Installing ffmpeg, this takes a minute"); var r = await Run("winget", "install --id Gyan.FFmpeg -e --silent --accept-source-agreements --accept-package-agreements", 900); await Done("video", r.code == 0 || FFmpeg() != null ? "Installed ffmpeg" : "ffmpeg install failed (" + r.code + ")"); return true; }
            var ff = FFmpeg(); if (ff == null) { await Tell("Video helpers need ffmpeg, a free tool. Say “install ffmpeg”, then try again.", false); return true; }
            var f = PickVideo(arg); if (f == null) { await Tell("Which video? Say its name, like “cut the silence from my interview”, or copy the file (Ctrl + C on it in File Explorer: Copy as path) and say it again.", false); return true; }
            if (act == "silence") {
                await Busy("Finding the silent parts of " + f.Name); var r = await Run(ff, "-hide_banner -i " + Q(f.FullName) + " -af silencedetect=noise=-35dB:d=0.6 -f null -");
                var dur = Regex.Match(r.err, @"Duration: (\d+):(\d+):([\d.]+)"); if (!dur.Success) { await Tell("ffmpeg could not read that file.", false); return true; }
                double total = int.Parse(dur.Groups[1].Value) * 3600 + int.Parse(dur.Groups[2].Value) * 60 + double.Parse(dur.Groups[3].Value, CultureInfo.InvariantCulture); var keep = Kept(r.err, total); var cut = total - keep.Sum(k => k.b - k.a);
                if (keep.Count <= 1 && cut < 1) { await Tell("There is almost no silence in " + f.Name + ".", false); return true; }
                var outFile = Path.Combine(f.DirectoryName, Path.GetFileNameWithoutExtension(f.Name) + " (no silence)" + f.Extension); var sel = string.Join("+", keep.Select(k => "between(t," + k.a.ToString("0.###", CultureInfo.InvariantCulture) + "," + k.b.ToString("0.###", CultureInfo.InvariantCulture) + ")"));
                bool audioOnly = new[] { ".mp3", ".wav", ".m4a" }.Contains(f.Extension.ToLower()); var script = Path.Combine(Path.GetTempPath(), "showme_cut.txt");
                File.WriteAllText(script, (audioOnly ? "" : "[0:v]select='" + sel + "',setpts=N/FRAME_RATE/TB[v];") + "[0:a]aselect='" + sel + "',asetpts=N/SR/TB[a]");
                if (Dry) { await Done("video", "Test: would cut " + Math.Round(cut, 1) + " s of silence from " + f.Name); return true; }
                await Busy("Cutting " + Math.Round(cut) + " seconds of silence"); string Args(string opt) => "-hide_banner -y -i " + Q(f.FullName) + " " + opt + " " + Q(script) + (audioOnly ? " -map [a] " : " -map [v] -map [a] -c:v libx264 -crf 18 -preset veryfast -c:a aac -b:a 192k ") + Q(outFile);
                var w = await Run(ff, Args("-/filter_complex")); if (w.code != 0 && w.err.Contains("Option not found") || w.err.Contains("Unrecognized option")) w = await Run(ff, Args("-filter_complex_script"));
                if (w.code != 0 || !File.Exists(outFile)) { await Tell("ffmpeg could not cut it: " + Short(w.err.Split('\n').Reverse().FirstOrDefault(x => x.Trim() != "") ?? "", 160), false); return true; }
                await Done("video", "Cut " + Math.Round(cut, 1) + " s of silence: " + Path.GetFileName(outFile), "Done. I removed " + Math.Round(cut) + " seconds of silence. The new file is next to the old one."); if (!Dry && !NoWindows) Process.Start("explorer.exe", "/select," + Q(outFile))?.Dispose(); return true; }
            // subtitles: the sound goes to the person's own Gemini, which writes an .srt file
            if (C.Service == "local" || C.Key == "") { await Tell("Subtitles need your Gemini key (Settings).", false); return true; }
            await Busy("Taking the sound out of " + f.Name); var mp3 = Path.Combine(Path.GetTempPath(), "showme_" + Guid.NewGuid().ToString("N") + ".mp3");
            var x = await Run(ff, "-hide_banner -y -i " + Q(f.FullName) + " -vn -ac 1 -ar 16000 -b:a 32k " + Q(mp3)); if (x.code != 0 || !File.Exists(mp3)) { await Tell("ffmpeg could not read the sound of that file.", false); return true; }
            var bytes = File.ReadAllBytes(mp3); File.Delete(mp3); if (bytes.Length > 18_000_000) { await Tell("That video is too long for subtitles in one go (about 70 minutes is the most).", false); return true; }
            await Busy("Writing subtitles with Gemini");
            var srt = (await new Brain(C).Listen("Write subtitles for this recording as an SRT file, in the language that is spoken. Lines of at most 42 characters, at most 2 lines per subtitle, 1 to 6 seconds each, times exactly as spoken (HH:MM:SS,mmm). Answer only with the SRT text.", "Make the subtitles.", bytes, "audio/mp3", CancellationToken.None)).Trim();
            srt = Regex.Replace(srt, @"^```\w*\s*|\s*```$", "").Trim(); if (!Regex.IsMatch(srt, @"\d\d:\d\d:\d\d,\d{3} --> ")) { await Tell("Gemini gave no subtitles. Please try again.", false); return true; }
            var srtFile = Path.Combine(f.DirectoryName, Path.GetFileNameWithoutExtension(f.Name) + ".srt"); if (!Dry) File.WriteAllText(srtFile, srt + "\r\n", new UTF8Encoding(false));
            int n = Regex.Matches(srt, @" --> ").Count; await Done("video", "Subtitles: " + Path.GetFileName(srtFile) + " (" + n + " lines)", "Done. " + n + " subtitles saved next to the video."); return true; }

        // ---- phone inbox: notes typed on the phone go to the person's own Cloudflare Worker, locked with a key only the phone and this PC know
        public static string NewPairing() { var b = new byte[48]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        static byte[] Unb64(string s) { s = s.Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4)); }
        /// <summary>The pairing: 16 bytes of mailbox name, 32 bytes split into an AES key and a MAC key.</summary>
        public static (string box, byte[] enc, byte[] mac) Keys(string pairing) { var b = Unb64(pairing); using (var h = SHA256.Create()) { var enc = h.ComputeHash(b.Skip(16).Concat(Encoding.ASCII.GetBytes("enc")).ToArray()); var mac = h.ComputeHash(b.Skip(16).Concat(Encoding.ASCII.GetBytes("mac")).ToArray()); return (BitConverter.ToString(b, 0, 16).Replace("-", "").ToLower(), enc, mac); } }
        /// <summary>A note sealed by the phone page: base64url(iv 16 | AES-256-CBC text | HMAC-SHA256 of iv+text). Null when it was changed.</summary>
        public static string Open(string sealedNote, string pairing) {
            try { var k = Keys(pairing); var b = Unb64(sealedNote); if (b.Length < 16 + 16 + 32) return null; var body = b.Take(b.Length - 32).ToArray(); var tag = b.Skip(b.Length - 32).ToArray();
                using (var h = new HMACSHA256(k.mac)) { var want = h.ComputeHash(body); int diff = 0; for (int i = 0; i < 32; i++) diff |= want[i] ^ tag[i]; if (diff != 0) return null; }
                using (var a = Aes.Create()) { a.Key = k.enc; a.IV = body.Take(16).ToArray(); a.Mode = CipherMode.CBC; a.Padding = PaddingMode.PKCS7; using (var d = a.CreateDecryptor()) { var c = body.Skip(16).ToArray(); return Encoding.UTF8.GetString(d.TransformFinalBlock(c, 0, c.Length)); } } } catch { return null; } }
        public static string Seal(string text, string pairing) { var k = Keys(pairing); using (var a = Aes.Create()) { a.Key = k.enc; a.GenerateIV(); a.Mode = CipherMode.CBC; byte[] c; using (var e = a.CreateEncryptor()) { var p = Encoding.UTF8.GetBytes(text); c = e.TransformFinalBlock(p, 0, p.Length); } var body = a.IV.Concat(c).ToArray(); using (var h = new HMACSHA256(k.mac)) return Convert.ToBase64String(body.Concat(h.ComputeHash(body)).ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_'); } }
        DateTime phoneAt = DateTime.MinValue;
        /// <summary>Asks the worker for new notes, at most every 30 seconds while the skill is on.</summary>
        public async Task<int> Phone(bool now = false) {
            if (!C.Has("phone") || C.PhoneUrl == "" || C.Pairing == "" || (!now && DateTime.Now - phoneAt < TimeSpan.FromSeconds(30))) return -1; phoneAt = DateTime.Now;
            var k = Keys(C.Pairing); var d = J.Deserialize<Dictionary<string, object>>(await Fetch(C.PhoneUrl.TrimEnd('/') + "/take?box=" + k.box)); int n = 0;
            foreach (var o in (d != null && d.TryGetValue("notes", out var v) && v is ArrayList l ? l.Cast<object>() : new object[0])) { var t = Open(Convert.ToString(o), C.Pairing); if (t == null) { Log("phone", "A note that was changed on the way was dropped"); continue; } n++;
                Keep("phone", new[] { new Answer { Title = "From your phone", Text = t } }); Log("phone", "Note from the phone (" + t.Length + " letters)"); System.Media.SystemSounds.Asterisk.Play(); await Tell("📱  " + Short(t, 300), false); Say("A note from your phone: " + t); }
            return n; }
    }

    /// <summary>"Hey ShowMe": Windows' own speech recognizer listens for the wake words only, on this PC. Off until turned on.</summary>
    public class Wake : IDisposable {
        SpeechRecognitionEngine eng; public event Action Heard;
        public static string Ready() { try { var r = SpeechRecognitionEngine.InstalledRecognizers(); return r.Count == 0 ? "No Windows speech recognizer is installed (Settings → Time & language → Speech)." : ""; } catch (Exception e) { return e.Message; } }
        public bool Start() { try { var info = SpeechRecognitionEngine.InstalledRecognizers().OrderByDescending(r => r.Culture.Name == "en-US").ThenByDescending(r => r.Culture.TwoLetterISOLanguageName == "en").FirstOrDefault(); if (info == null) return false;
                eng = new SpeechRecognitionEngine(info); eng.LoadGrammar(Words(info));
                eng.SetInputToDefaultAudioDevice(); eng.SpeechRecognized += (s, e) => { if (e.Result.Confidence >= 0.72f) Heard?.Invoke(); }; eng.RecognizeAsync(RecognizeMode.Multiple); return true; } catch { Dispose(); return false; } }
        static Grammar Words(RecognizerInfo info) => new Grammar(new GrammarBuilder(new Choices("hey show me", "hi show me", "okay show me", "show me")) { Culture = info.Culture });
        /// <summary>Tests: are the wake words heard in this recording?</summary>
        public static string Test(string wav) { var info = SpeechRecognitionEngine.InstalledRecognizers().OrderByDescending(r => r.Culture.Name == "en-US").FirstOrDefault(); using (var e = new SpeechRecognitionEngine(info)) { e.LoadGrammar(Words(info)); e.SetInputToWaveFile(wav); var r = e.Recognize(); return r == null ? "nothing" : r.Text + " " + r.Confidence.ToString("0.00"); } }
        public void Pause(bool p) { try { if (eng == null) return; if (p) eng.RecognizeAsyncCancel(); else eng.RecognizeAsync(RecognizeMode.Multiple); } catch { } }
        public void Dispose() { try { eng?.RecognizeAsyncCancel(); eng?.Dispose(); } catch { } eng = null; }
        /// <summary>Offline hearing: Windows' dictation on a recording. English is heard best.</summary>
        public static string Hear(byte[] wav, string lang) {
            var f = Path.Combine(Path.GetTempPath(), "showme_off_" + Guid.NewGuid().ToString("N") + ".wav"); File.WriteAllBytes(f, wav);
            try { var info = SpeechRecognitionEngine.InstalledRecognizers().OrderByDescending(r => r.Culture.TwoLetterISOLanguageName == lang).ThenByDescending(r => r.Culture.Name == "en-US").FirstOrDefault(); if (info == null) throw new Exception("No Windows speech recognizer is installed.");
                using (var e = new SpeechRecognitionEngine(info)) { e.LoadGrammar(new DictationGrammar()); e.SetInputToWaveFile(f); var parts = new List<string>(); while (true) { RecognitionResult r; try { r = e.Recognize(); } catch (InvalidOperationException) { break; } if (r == null) break; parts.Add(r.Text); } return string.Join(" ", parts).Trim(); } }
            finally { try { File.Delete(f); } catch { } } }
    }
}
