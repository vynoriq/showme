using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.IO.Pipes; using System.Linq; using System.Security.AccessControl; using System.Security.Principal; using System.Text; using System.Threading; using System.Threading.Tasks; using System.Web.Script.Serialization; using System.Windows;
namespace ShowMe {
    public static class Program {
        public const string Pipe = "vynoriq-showme"; static readonly JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = 64000000 };
        [STAThread] public static int Main(string[] a) {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            if (a.Contains("--mcp")) return Mcp();
            if (a.Contains("--record")) Overlay.Hidden = false; // lets screen recorders see the marker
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
            string S(string k) => d != null && d.TryGetValue(k, out var v) ? v as string ?? "" : ""; bool? B(string k) => d != null && d.TryGetValue(k, out var v) && v is bool b ? b : (bool?)null; bool test = Environment.GetCommandLineArgs().Contains("--record"); var lang = S("lang"); if (Words.Codes.Contains(lang)) bar.Dispatcher.Invoke(() => { bar.C.Lang = lang; });
            switch (S("cmd")) {
                case "teach": case "do": if (S("goal").Trim() == "") return new { ok = false, error = "goal is missing" }; var win = IntPtr.Zero;
                    if (S("window") != "") { win = Window(S("window")); if (win == IntPtr.Zero) return new { ok = false, error = "no open window has that title" }; }
                    bar.Dispatcher.InvokeAsync(() => bar.Run(S("goal"), S("cmd") == "teach", B("background") ?? (win != IntPtr.Zero ? true : (bool?)null), win)); return new { ok = true };
                case "mode": if (!test) return new { ok = false, error = "only in test mode" }; bar.Dispatcher.Invoke(() => bar.ShowMode(S("mode"))); return new { ok = true };
                case "hear": if (!test) return new { ok = false, error = "only in test mode" }; var wav = File.ReadAllBytes(S("file")); bar.Dispatcher.InvokeAsync(() => bar.Hear(wav)); return new { ok = true };
                case "demo": bar.Dispatcher.InvokeAsync(() => bar.Demo(S("mode") != "do")); return new { ok = true };
                case "record": bar.Dispatcher.InvokeAsync(() => bar.Record(true)); return new { ok = true };
                case "record_stop": var into = S("file"); bar.Dispatcher.Invoke(() => bar.Record(false, test ? into : "")); return new { ok = true, steps = bar.Rec.Steps.Count };
                case "play": var file = S("file"); bar.Dispatcher.InvokeAsync(() => bar.Play(file, test)); return new { ok = true };
                case "stop": bar.Coach.Stop(); return new { ok = true };
                case "next": bar.Coach.Next(); return new { ok = true };
                case "show": bar.Dispatcher.InvokeAsync(() => bar.Activate()); return new { ok = true };
                case "status": string[] log; lock (bar.Coach.Log) log = bar.Coach.Log.ToArray(); return new { ok = true, running = bar.Coach.Running, step = bar.Coach.Now, result = bar.Coach.LastResult, found = bar.Coach.FoundBy, box = bar.Coach.Target is System.Drawing.Rectangle t ? new[] { t.X, t.Y, t.Width, t.Height } : null, plan = bar.Coach.PlanNow, part = bar.Coach.PartNow, replans = bar.Coach.Replans, how = log, heard = bar.Heard, level = bar.Level };
                case "look": var s = Eyes.Look(false); return new { ok = true, app = s.App, window = s.Title, texts = s.Texts, things = s.Items.Select(i => new { id = i.Id, kind = i.Kind, name = i.Secret ? "password box" : i.Name, state = i.State, x = i.Box.X, y = i.Box.Y, w = i.Box.Width, h = i.Box.Height }).ToArray() };
                default: return new { ok = false, error = "unknown command" }; } }
        /// <summary>An open window whose title contains these words, for working in it in the background.</summary>
        static IntPtr Window(string title) { IntPtr hit = IntPtr.Zero; Native.EnumWindows((h, l) => { if (Native.IsWindowVisible(h) && Native.Title(h).IndexOf(title, StringComparison.OrdinalIgnoreCase) >= 0 && Native.Class(h) != "Shell_TrayWnd") { Native.GetWindowThreadProcessId(h, out uint p); if (p != (uint)System.Diagnostics.Process.GetCurrentProcess().Id) { hit = h; return false; } } return true; }, IntPtr.Zero); return hit; }
        static string Send(string json) { try { using (var p = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut)) { p.Connect(2500); var w = new StreamWriter(p, new UTF8Encoding(false)) { AutoFlush = true }; w.WriteLine(json); return new StreamReader(p, Encoding.UTF8).ReadLine(); } } catch { return "{\"ok\":false,\"error\":\"ShowMe is not open\"}"; } }

        /// <summary>ShowMe.exe --mcp: lets AI agents start lessons through the open app.</summary>
        static int Mcp() {
            var inp = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)); var o = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" }; string line;
            object Tool(string n, string t, object props, params string[] req) => new { name = n, description = t, inputSchema = new { type = "object", properties = props, required = req } }; var goal = new { type = "string", description = "What the person wants to get done, in plain words" };
            var tools = new[] { Tool("teach", "Show the person, step by step on their own screen, how to do something. They do the clicking.", new { goal }, "goal"), Tool("do", "Do a task on the person's screen. Risky steps still wait for their Yes in the app. With window, it works in that window even while the person uses another one, without the mouse where Windows allows it.", new { goal, window = new { type = "string", description = "Optional: words from the title of the window to work in, in the background" } }, "goal"), Tool("look", "List the buttons, fields and links in the window the person is using.", new { }), Tool("status", "Say if a lesson is running and how the last one ended.", new { }), Tool("stop", "Stop the lesson.", new { }) };
            while ((line = inp.ReadLine()) != null) { Dictionary<string, object> q; try { q = J.Deserialize<Dictionary<string, object>>(line); } catch { continue; } if (q == null || !q.TryGetValue("id", out var id)) continue; var m = q.TryGetValue("method", out var mm) ? mm as string : ""; var ps = q.TryGetValue("params", out var pp) ? pp as Dictionary<string, object> : null; object res = null, err = null;
                if (m == "initialize") res = new { protocolVersion = ps != null && ps.TryGetValue("protocolVersion", out var v) ? v : "2025-06-18", capabilities = new { tools = new { } }, serverInfo = new { name = "showme", version = "0.3.0" } }; else if (m == "ping") res = new { }; else if (m == "tools/list") res = new { tools };
                else if (m == "tools/call") { var n = ps["name"] as string; var args = ps.TryGetValue("arguments", out var aa) ? aa as Dictionary<string, object> : null; if (new[] { "teach", "do", "look", "status", "stop" }.Contains(n)) { var ans = Send(J.Serialize(new { cmd = n, goal = args != null && args.TryGetValue("goal", out var g) ? g : "", window = n == "do" && args != null && args.TryGetValue("window", out var wn) ? wn : "" })); res = new { content = new[] { new { type = "text", text = ans } }, isError = ans.Contains("\"ok\":false") }; } else err = new { code = -32602, message = "unknown tool" }; } else err = new { code = -32601, message = "unknown method" };
                var r = new Dictionary<string, object> { ["jsonrpc"] = "2.0", ["id"] = id }; if (err != null) r["error"] = err; else r["result"] = res; o.WriteLine(J.Serialize(r)); }
            return 0; }
    }
}
