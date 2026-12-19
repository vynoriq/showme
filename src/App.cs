using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.IO.Pipes; using System.Linq; using System.Security.AccessControl; using System.Security.Principal; using System.Text; using System.Threading; using System.Threading.Tasks; using System.Web.Script.Serialization; using System.Windows;
namespace ShowMe {
    public static class Program {
        public const string Pipe = "vynoriq-showme"; static readonly JavaScriptSerializer J = new JavaScriptSerializer { MaxJsonLength = 64000000 };
        [STAThread] public static int Main(string[] a) {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            if (a.Contains("--mcp")) return Mcp();
            if (a.Contains("--record")) Overlay.Hidden = false; // lets screen recorders see the marker
            int shots = Array.IndexOf(a, "--pictures"); if (shots >= 0 && shots + 1 < a.Length) return Bar.Pictures(a[shots + 1]);
            using (var one = new Mutex(true, "Local\\VynoriqShowMe", out bool first)) {
                if (!first) { Send("{\"cmd\":\"show\"}"); return 0; }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; app.DispatcherUnhandledException += (s, e) => { e.Handled = true; try { Directory.CreateDirectory(Config.Dir); File.AppendAllText(Path.Combine(Config.Dir, "errors.txt"), DateTime.Now + " " + e.Exception + "\n"); } catch { } };
                var bar = new Bar(Config.Load()); Listen(bar); app.Run(bar); return 0; }
        }
        /// <summary>Other programs of the same Windows user (a voice assistant, an AI agent) can ask for a lesson here.</summary>
        static void Listen(Bar bar) {
            var t = new Thread(() => { while (true) try {
                    var acl = new PipeSecurity(); acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow)); acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
                    using (var p = new NamedPipeServerStream(Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None, 4096, 65536, acl)) { p.WaitForConnection(); var r = new StreamReader(p, Encoding.UTF8); var line = r.ReadLine(); var w = new StreamWriter(p, new UTF8Encoding(false)) { AutoFlush = true }; w.WriteLine(J.Serialize(Do(bar, line))); p.WaitForPipeDrain(); } } catch { Thread.Sleep(200); } }) { IsBackground = true }; t.Start(); }
        static object Do(Bar bar, string line) {
            Dictionary<string, object> d; try { d = J.Deserialize<Dictionary<string, object>>(line); } catch { return new { ok = false, error = "not JSON" }; }
            string S(string k) => d != null && d.TryGetValue(k, out var v) ? v as string ?? "" : ""; var lang = S("lang"); if (Words.Codes.Contains(lang)) bar.Dispatcher.Invoke(() => { bar.C.Lang = lang; });
            switch (S("cmd")) {
                case "teach": case "do": if (S("goal").Trim() == "") return new { ok = false, error = "goal is missing" }; bar.Dispatcher.InvokeAsync(() => bar.Run(S("goal"), S("cmd") == "teach")); return new { ok = true };
                case "demo": bar.Dispatcher.InvokeAsync(() => bar.Demo(S("mode") != "do")); return new { ok = true };
                case "stop": bar.Coach.Stop(); return new { ok = true };
                case "next": bar.Coach.Next(); return new { ok = true };
                case "show": bar.Dispatcher.InvokeAsync(() => bar.Activate()); return new { ok = true };
                case "status": return new { ok = true, running = bar.Coach.Running, step = bar.Coach.Now, result = bar.Coach.LastResult };
                case "look": var s = Eyes.Look(false); return new { ok = true, app = s.App, window = s.Title, texts = s.Texts, things = s.Items.Select(i => new { id = i.Id, kind = i.Kind, name = i.Secret ? "password box" : i.Name, x = i.Box.X, y = i.Box.Y, w = i.Box.Width, h = i.Box.Height }).ToArray() };
                default: return new { ok = false, error = "unknown command" }; } }
        static string Send(string json) { try { using (var p = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut)) { p.Connect(2500); var w = new StreamWriter(p, new UTF8Encoding(false)) { AutoFlush = true }; w.WriteLine(json); return new StreamReader(p, Encoding.UTF8).ReadLine(); } } catch { return "{\"ok\":false,\"error\":\"ShowMe is not open\"}"; } }

        /// <summary>ShowMe.exe --mcp: lets AI agents start lessons through the open app.</summary>
        static int Mcp() {
            var inp = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)); var o = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" }; string line;
            object Tool(string n, string t, object props, params string[] req) => new { name = n, description = t, inputSchema = new { type = "object", properties = props, required = req } }; var goal = new { type = "string", description = "What the person wants to get done, in plain words" };
            var tools = new[] { Tool("teach", "Show the person, step by step on their own screen, how to do something. They do the clicking.", new { goal }, "goal"), Tool("do", "Do a task on the person's screen. Risky steps still wait for their Yes in the app.", new { goal }, "goal"), Tool("look", "List the buttons, fields and links in the window the person is using.", new { }), Tool("status", "Say if a lesson is running and how the last one ended.", new { }), Tool("stop", "Stop the lesson.", new { }) };
            while ((line = inp.ReadLine()) != null) { Dictionary<string, object> q; try { q = J.Deserialize<Dictionary<string, object>>(line); } catch { continue; } if (q == null || !q.TryGetValue("id", out var id)) continue; var m = q.TryGetValue("method", out var mm) ? mm as string : ""; var ps = q.TryGetValue("params", out var pp) ? pp as Dictionary<string, object> : null; object res = null, err = null;
                if (m == "initialize") res = new { protocolVersion = ps != null && ps.TryGetValue("protocolVersion", out var v) ? v : "2025-06-18", capabilities = new { tools = new { } }, serverInfo = new { name = "showme", version = "0.2.0" } }; else if (m == "ping") res = new { }; else if (m == "tools/list") res = new { tools };
                else if (m == "tools/call") { var n = ps["name"] as string; var args = ps.TryGetValue("arguments", out var aa) ? aa as Dictionary<string, object> : null; if (new[] { "teach", "do", "look", "status", "stop" }.Contains(n)) { var ans = Send(J.Serialize(new { cmd = n, goal = args != null && args.TryGetValue("goal", out var g) ? g : "" })); res = new { content = new[] { new { type = "text", text = ans } }, isError = ans.Contains("\"ok\":false") }; } else err = new { code = -32602, message = "unknown tool" }; } else err = new { code = -32601, message = "unknown method" };
                var r = new Dictionary<string, object> { ["jsonrpc"] = "2.0", ["id"] = id }; if (err != null) r["error"] = err; else r["result"] = res; o.WriteLine(J.Serialize(r)); }
            return 0; }
    }
}
