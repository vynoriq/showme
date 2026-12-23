using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.IO.Pipes; using System.Linq; using System.Security.AccessControl; using System.Security.Principal; using System.Text; using System.Threading; using System.Threading.Tasks; using System.Web.Script.Serialization; using System.Windows;
namespace ShowMe {
    public static class Program {
        public const string Pipe = "vynoriq-showme"; static readonly JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = 64000000 };
        [STAThread] public static int Main(string[] a) {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            if (a.Contains("--mcp")) return Mcp();
            if (a.Contains("--record")) Overlay.Hidden = false; // lets screen recorders see the marker
            int und = Array.IndexOf(a, "--understand"); if (und >= 0 && und + 2 < a.Length) {   // tests: how each line is understood, without doing anything
                var now = new DateTime(2026, 12, 23, 14, 0, 0); File.WriteAllLines(a[und + 2], File.ReadAllLines(a[und + 1]).Where(x => x.Trim() != "").Select(x => { var u = Skills.Understand(x); var t = u != null && u.Value.skill == "remind" ? Skills.Time(u.Value.act == "timer" ? "in " + u.Value.arg : u.Value.act == "alarm" ? "at " + System.Text.RegularExpressions.Regex.Replace(u.Value.arg, "^(at|for) ", "") : u.Value.arg, now) : (null, ""); return x + "  =>  " + (u == null ? "SCREEN" : u.Value.skill + " / " + u.Value.act + " / " + u.Value.arg) + (t.at != null ? "  @ " + t.at.Value.ToString("ddd HH:mm") + " : " + t.what : ""); })); return 0; }
            int tr = Array.IndexOf(a, "--try"); if (tr >= 0 && tr + 2 < a.Length) {   // tests: run sentences through the skills (with --dry nothing on the PC changes; look-ups still go online)
                Skills.NoWindows = true; if (Environment.GetEnvironmentVariable("SHOWME_PAIR") is string pr && pr != "") { var c0 = Config.Load(); c0.Pairing = pr; c0.PhoneUrl = Environment.GetEnvironmentVariable("SHOWME_PHONE") ?? ""; c0.Off.Remove("phone"); c0.Save(); }
                var o = new List<string>(); var c = Config.Load(); var sk = new Skills(c) { Tell = (s, b) => { o.Add("   " + s); return Task.CompletedTask; }, Say = s => o.Add("   SAY " + s), Sure = s => { o.Add("   ASK " + s); return Task.FromResult(false); }, Clipboard = () => Environment.GetEnvironmentVariable("SHOWME_CLIP") ?? "" };
                foreach (var line in File.ReadAllLines(a[tr + 1]).Where(x => x.Trim() != "")) { o.Add(line); try { if (!sk.Try(line).GetAwaiter().GetResult()) o.Add("   SCREEN"); } catch (Exception e) { o.Add("   ERROR " + e.Message); } }
                File.WriteAllLines(a[tr + 2], o); return 0; }
            int hz = Array.IndexOf(a, "--hear"); if (hz >= 0 && hz + 2 < a.Length) { try { File.WriteAllText(a[hz + 2], "wake: " + Wake.Test(a[hz + 1]) + "\nheard: " + Wake.Hear(File.ReadAllBytes(a[hz + 1]), "en") + "\nseal: " + Skills.Open(Skills.Seal("roundtrip ✓ نوٹ", "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"), "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")); } catch (Exception e) { File.WriteAllText(a[hz + 2], e.ToString()); } return 0; }
            int self = Array.IndexOf(a, "--selftest"); if (self >= 0 && self + 1 < a.Length) return SelfTest(a[self + 1]);
            int shots = Array.IndexOf(a, "--pictures"); if (shots >= 0 && shots + 1 < a.Length) return Bar.Pictures(a[shots + 1]);
            var lesson = a.FirstOrDefault(x => x.EndsWith(".showme.json", StringComparison.OrdinalIgnoreCase) && File.Exists(x));   // ShowMe.exe "a lesson.showme.json"
            using (var one = new Mutex(true, "Local\\VynoriqShowMe", out bool first)) {
                if (!first) { Send(lesson != null ? J.Serialize(new { cmd = "play", file = Path.GetFullPath(lesson) }) : "{\"cmd\":\"show\"}"); return 0; }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; app.DispatcherUnhandledException += (s, e) => { e.Handled = true; try { Directory.CreateDirectory(Config.Dir); File.AppendAllText(Path.Combine(Config.Dir, "errors.txt"), DateTime.Now + " " + e.Exception + "\n"); } catch { } };
                var bar = new Bar(Config.Load()); Listen(bar); if (lesson != null) bar.Loaded += (s, e) => bar.Play(Path.GetFullPath(lesson)); app.Run(bar); return 0; }
        }
        /// <summary>Other programs of the same Windows user (a voice assistant, an AI agent) can ask for a lesson here.</summary>
        static void Listen(Bar bar) {
            var t = new Thread(() => { while (true) try {
                    var acl = new PipeSecurity(); acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow)); acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
                    using (var p = new NamedPipeServerStream(Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None, 4096, 65536, acl)) { p.WaitForConnection(); var r = new StreamReader(p, Encoding.UTF8); var line = r.ReadLine(); var w = new StreamWriter(p, new UTF8Encoding(false)) { AutoFlush = true }; w.WriteLine(J.Serialize(Do(bar, line))); p.WaitForPipeDrain(); } } catch { Thread.Sleep(200); } }) { IsBackground = true }; t.Start(); }
        static object Do(Bar bar, string line) {
            Dictionary<string, object> d; try { d = J.Deserialize<Dictionary<string, object>>(line); } catch { return new { ok = false, error = "not JSON" }; }
            string S(string k) => d != null && d.TryGetValue(k, out var v) ? v as string ?? "" : ""; bool? B(string k) => d != null && d.TryGetValue(k, out var v) && v is bool b ? b : (bool?)null; bool test = Environment.GetCommandLineArgs().Contains("--record"); var lang = S("lang"); if (Words.Codes.Contains(lang)) bar.Dispatcher.Invoke(() => { bar.C.Lang = lang; }); if (test && S("model") != "") bar.Dispatcher.Invoke(() => { bar.C.Model = S("model"); });   // tests only, never saved
            switch (S("cmd")) {
                case "teach": case "do": if (S("goal").Trim() == "") return new { ok = false, error = "goal is missing" }; var win = IntPtr.Zero;
                    if (S("window") != "") { win = Window(S("window")); if (win == IntPtr.Zero) return new { ok = false, error = "no open window has that title" }; }
                    bar.Dispatcher.InvokeAsync(() => bar.Run(S("goal"), S("cmd") == "teach", B("background") ?? (win != IntPtr.Zero ? true : (bool?)null), win)); return new { ok = true };
                case "video": case "learn_from_video": var url = S("url"); if (Video.Id(url) == null) return new { ok = false, error = "url must be a public YouTube link" }; var md = S("mode") == "do" ? "do" : "teach";
                    bar.Dispatcher.InvokeAsync(() => bar.Learn(url, S("goal").Trim(), md == "teach", test && B("now") == true)); return new { ok = true, mode = md, note = "Gemini is watching the video. The person sees the steps and presses Start. Ask status for progress." };
                case "mode": if (!test) return new { ok = false, error = "only in test mode" }; bar.Dispatcher.Invoke(() => bar.ShowMode(S("mode"))); return new { ok = true };
                case "hear": if (!test) return new { ok = false, error = "only in test mode" }; var wav = File.ReadAllBytes(S("file")); bar.Dispatcher.InvokeAsync(() => bar.Hear(wav)); return new { ok = true };
                case "say": if (!test) return new { ok = false, error = "only in test mode" }; var said = S("text"); bar.Dispatcher.InvokeAsync(() => bar.Type(said)); return new { ok = true };
                case "main": if (!test) return new { ok = false, error = "only in test mode" }; var at = S("page"); string err = ""; bar.Dispatcher.Invoke(() => { try { if (at == "close") bar.CloseMain(); else bar.Main(at == "" ? null : at); } catch (Exception e) { err = e.ToString(); } }); return new { ok = err == "", error = err };
                case "bar": var said2 = ""; bar.Dispatcher.Invoke(() => said2 = bar.Said); return new { ok = true, text = said2 };
                case "demo": bar.Dispatcher.InvokeAsync(() => bar.Demo(S("mode") != "do")); return new { ok = true };
                case "record": bar.Dispatcher.InvokeAsync(() => bar.Record(true)); return new { ok = true };
                case "record_stop": var into = S("file"); bar.Dispatcher.Invoke(() => bar.Record(false, test ? into : "")); return new { ok = true, steps = bar.Rec.Steps.Count };
                case "play": var file = S("file"); bar.Dispatcher.InvokeAsync(() => bar.Play(file, test)); return new { ok = true };
                case "stop": bar.Dispatcher.Invoke(() => bar.Halt()); return new { ok = true };
                case "next": bar.Coach.Next(); return new { ok = true };
                case "show": bar.Dispatcher.InvokeAsync(() => bar.Activate()); return new { ok = true };
                case "status": string[] log; lock (bar.Coach.Log) log = bar.Coach.Log.ToArray(); return new { ok = true, running = bar.Coach.Running, step = bar.Coach.Now, result = bar.Coach.LastResult, found = bar.Coach.FoundBy, box = bar.Coach.Target is System.Drawing.Rectangle t ? new[] { t.X, t.Y, t.Width, t.Height } : null, plan = bar.Coach.PlanNow, part = bar.Coach.PartNow, replans = bar.Coach.Replans, how = log, heard = bar.Heard, level = bar.Level, video = bar.Coach.VideoSteps, clip = bar.Coach.Clip, at = bar.Coach.ClipAt, lesson = bar.Coach.LessonFile };
                case "look": var s = Eyes.Look(false); return new { ok = true, app = s.App, window = s.Title, texts = s.Texts, things = s.Items.Select(i => new { id = i.Id, kind = i.Kind, name = i.Secret ? "password box" : i.Name, state = i.State, x = i.Box.X, y = i.Box.Y, w = i.Box.Width, h = i.Box.Height }).ToArray() };
                default: return new { ok = false, error = "unknown command" }; } }
        /// <summary>Tests without any window and without changing the PC (run with --dry and SHOWME_DATA): notes, reminders, workflows, the log, app and site lookup, file names, volume reading.</summary>
        static int SelfTest(string outFile) {
            var o = new List<string>(); void Ok(string name, bool pass, string more = "") => o.Add((pass ? "PASS " : "FAIL ") + name + (more != "" ? "  (" + more + ")" : ""));
            if (!Skills.Dry) { File.WriteAllText(outFile, "run with --dry"); return 1; }
            var told = new List<string>(); var sk = new Skills(new Config()) { Tell = (s, b) => { told.Add(s); return Task.CompletedTask; }, Sure = s => { told.Add("ASK " + s); return Task.FromResult(false); } };
            string Last() => told.Count > 0 ? told[told.Count - 1] : "";
            bool R(string t) => sk.Try(t).GetAwaiter().GetResult();
            R("remember my car is a Corolla"); Ok("note kept", sk.Notes.Any(n => n.Text.Contains("Corolla")));
            R("what do you remember about my car"); Ok("note found", Last().Contains("Corolla"), Last());
            R("remember my password is abc123"); Ok("password refused", !sk.Notes.Any(n => n.Text.Contains("abc123")), Last());
            R("remind me in 10 minutes to check the oven"); Ok("reminder added", sk.Reminders.Count == 1 && sk.Reminders[0].Text == "Check the oven", Last());
            R("show my reminders"); Ok("reminder listed", Last().Contains("Check the oven"), Last());
            sk.Reminders[0].At = DateTime.Now.AddSeconds(-1); sk.Tick().GetAwaiter().GetResult(); Ok("reminder fires", Last().Contains("Check the oven") && sk.Reminders.Count == 0, Last());
            R("remind me later to do it"); Ok("reminder without time asks when", Last().StartsWith("When?"), Last());
            sk.Flows.Add(new Skills.Flow { Name = "film time", Steps = new List<string> { "volume to 20", "remember filming started" } }); R("film time"); Ok("workflow runs its steps", sk.Notes.Any(n => n.Text.Contains("filming")) && told.Any(x => x.Contains("set 20")), string.Join(" / ", told.Skip(told.Count - 4)));
            R("shut down the computer"); Ok("power is off by default", Last().Contains("turned off"), Last());
            var c2 = new Config(); c2.Off.Remove("power"); var sk2 = new Skills(c2) { Tell = sk.Tell, Sure = sk.Sure }; sk2.Try("shut down the computer").GetAwaiter().GetResult(); Ok("power asks first, No = nothing", told.Any(x => x.StartsWith("ASK Shut down")) && Last().Contains("did nothing"), Last());
            R("close notepad"); Ok("close without a match does nothing", Last().Contains("could not find") || told.Any(x => x.StartsWith("ASK Close")), Last());
            Ok("unknown goes to the screen", !R("make the text bigger"));
            var calc = Sys.FindApp("calculator"); Ok("app lookup: calculator", calc != null, calc?.name ?? "none");
            var np = Sys.FindApp("notepad"); Ok("app lookup: notepad", np != null, np?.name ?? "none");
            Ok("site: youtube", Sys.Site("youtube", true) == "https://www.youtube.com"); Ok("site: example.org", Sys.Site("example.org", false) == "https://example.org");
            var tmp = Path.Combine(Config.Dir, "files"); Directory.CreateDirectory(Path.Combine(tmp, "Work", "2026")); File.WriteAllText(Path.Combine(tmp, "Work", "2026", "Invoice March 2026.pdf"), "x"); File.WriteAllText(Path.Combine(tmp, "notes.txt"), "x");
            var f = Sys.FindFiles("invoice", 20, new[] { tmp }); Ok("file by name, in a sub folder", f.Count == 1 && f[0].Name.StartsWith("Invoice"), f.Count > 0 ? f[0].Name : "none");
            R("add task send the quote Friday"); Ok("task added with a day", sk.Todos.Count == 1 && sk.Todos[0].Text == "Send the quote" && sk.Todos[0].Due != null, Last());
            R("mark send the quote as done"); Ok("task marked done", sk.Todos[0].Done, Last());
            R("what's the weather"); Ok("weather without a city asks which", Last().StartsWith("Which city"), Last());
            R("any mail from the bank"); Ok("Gmail is off until turned on", Last().Contains("turned off"), Last());
            var c3 = new Config(); c3.Off.Remove("gmail"); var sk3 = new Skills(c3) { Tell = sk.Tell }; sk3.Try("any mail from the bank").GetAwaiter().GetResult(); Ok("Gmail needs a Google sign-in first", Last().StartsWith("Sign in to Google"), Last());
            Ok("volume can be read", Sys.Volume >= -1, Sys.Volume.ToString());
            Ok("activity log chained and intact", Skills.LogIntact() && File.ReadAllLines(Skills.LogFile).Length > 3);
            File.AppendAllText(Skills.LogFile, "2026-01-01 00:00:00 | fake | added by hand | 12345678\n"); Ok("a changed log is noticed", !Skills.LogIntact());
            File.WriteAllLines(outFile, o); return o.Any(x => x.StartsWith("FAIL")) ? 1 : 0; }
        /// <summary>An open window whose title contains these words, for working in it in the background.</summary>
        static IntPtr Window(string title) { IntPtr hit = IntPtr.Zero; Native.EnumWindows((h, l) => { if (Native.IsWindowVisible(h) && Native.Title(h).IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0 && Native.Class(h) != "Shell_TrayWnd") { Native.GetWindowThreadProcessId(h, out uint p); if (p != (uint)System.Diagnostics.Process.GetCurrentProcess().Id) { hit = h; return false; } } return true; }, IntPtr.Zero); return hit; }
        static string Send(string json) { try { using (var p = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut)) { p.Connect(2500); var w = new StreamWriter(p, new UTF8Encoding(false)) { AutoFlush = true }; w.WriteLine(json); return new StreamReader(p, Encoding.UTF8).ReadLine(); } } catch { return "{\"ok\":false,\"error\":\"ShowMe is not open\"}"; } }

        /// <summary>ShowMe.exe --mcp: lets AI agents start lessons through the open app.</summary>
        static int Mcp() {
            var inp = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)); var o = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" }; string line;
            object Tool(string n, string t, object props, params string[] req) => new { name = n, description = t, inputSchema = new { type = "object", properties = props, required = req } }; var goal = new { type = "string", description = "What the person wants to get done, in plain words" };
            var tools = new[] { Tool("teach", "Show the person, step by step on their own screen, how to do something. They do the clicking.", new { goal }, "goal"), Tool("do", "Do a task on the person's screen. Risky steps still wait for their Yes in the app. With window, it works in that window even while the person uses another one, without the mouse where Windows allows it.", new { goal, window = new { type = "string", description = "Optional: words from the title of the window to work in, in the background" } }, "goal"), Tool("learn_from_video", "Learn a task from a public YouTube tutorial and teach it on the person's own screen. Gemini watches the video and writes its steps with their times; the person sees them, presses Start, and ShowMe finds each button on their screen even if it looks different from the video. Needs a Gemini key in ShowMe.", new { url = new { type = "string", description = "A public YouTube link (watch, youtu.be or shorts)" }, goal = new { type = "string", description = "Optional: what the person wants, in their words, for example only the steps for resizing" }, mode = new { type = "string", @enum = new[] { "teach", "do" }, description = "teach (default): the person clicks, ShowMe points. do: ShowMe does the steps; risky ones wait for Yes" } }, "url"), Tool("look", "List the buttons, fields and links in the window the person is using.", new { }), Tool("status", "Say if a lesson is running and how the last one ended.", new { }), Tool("stop", "Stop the lesson.", new { }) };
            while ((line = inp.ReadLine()) != null) { Dictionary<string, object> q; try { q = J.Deserialize<Dictionary<string, object>>(line); } catch { continue; } if (q == null || !q.TryGetValue("id", out var id)) continue; var m = q.TryGetValue("method", out var mm) ? mm as string : ""; var ps = q.TryGetValue("params", out var pp) ? pp as Dictionary<string, object> : null; object res = null, err = null;
                if (m == "initialize") res = new { protocolVersion = ps != null && ps.TryGetValue("protocolVersion", out var v) ? v : "2025-06-18", capabilities = new { tools = new { } }, serverInfo = new { name = "showme", version = Hub.Version } }; else if (m == "ping") res = new { }; else if (m == "tools/list") res = new { tools };
                else if (m == "tools/call") { var n = ps["name"] as string; var args = ps.TryGetValue("arguments", out var aa) ? aa as Dictionary<string, object> : null; if (new[] { "teach", "do", "look", "status", "stop", "learn_from_video" }.Contains(n)) { object A(string k) => args != null && args.TryGetValue(k, out var x) ? x : ""; var ans = Send(n == "learn_from_video" ? J.Serialize(new { cmd = "video", url = A("url"), goal = A("goal"), mode = A("mode") }) : J.Serialize(new { cmd = n, goal = A("goal"), window = n == "do" ? A("window") : "" })); res = new { content = new[] { new { type = "text", text = ans } }, isError = ans.Contains("\"ok\":false") }; } else err = new { code = -32602, message = "unknown tool" }; } else err = new { code = -32601, message = "unknown method" };
                var r = new Dictionary<string, object> { ["jsonrpc"] = "2.0", ["id"] = id }; if (err != null) r["error"] = err; else r["result"] = res; o.WriteLine(J.Serialize(r)); }
            return 0; }
    }
}
