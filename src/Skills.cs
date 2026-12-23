using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Security.Cryptography; using System.Text; using System.Text.RegularExpressions; using System.Threading.Tasks; using System.Web.Script.Serialization;
namespace ShowMe {
    /// <summary>One thing ShowMe can do besides teaching on the screen. ready: built in this version; the others say "coming soon".</summary>
    public class Skill { public string Id, Name, About, Say, Group, Icon; public string[][] Tags; public bool Ready; }

    /// <summary>Everyday skills that need no AI: apps, sites, windows, sound, reminders, files, screenshots, notes, workflows and power.
    /// A sentence goes here first; what is not one of these goes on to Teach me or Do it for me.</summary>
    public partial class Skills {
        // ---- the list shown on the Skills page
        const string O = "off|Offline", F = "|Free, no key", A = "ask|Asks first", G = "key|Google sign-in", K = "key|Gemini key";
        static Skill S(string id, string group, string icon, string name, string about, string say, bool ready, params string[] tags) => new Skill { Id = id, Group = group, Icon = icon, Name = name, About = about, Say = say, Ready = ready, Tags = tags.Select(t => t.Split('|')).ToArray() };
        public static readonly string[] Groups = { "On this PC", "Look up", "Your accounts", "Voice and memory", "Work tools" };
        public static readonly Skill[] All = {
            S("apps", "On this PC", "app", "Open apps and sites", "Starts any installed app, or a website you name.", "“open Excel” · “open youtube.com”", true, O),
            S("windows", "On this PC", "app", "Windows", "Minimise, maximise, snap left or right, close.", "“snap Notepad to the left”", true, O, "ask|Close asks first"),
            S("sound", "On this PC", "vol", "Music and volume", "Play, pause, next song, louder, quieter, mute.", "“volume to 30” · “next song”", true, O),
            S("remind", "On this PC", "clock", "Reminders and timers", "Speaks and shows a note at the time you set.", "“remind me at 5 to call Ali”", true, O),
            S("files", "On this PC", "file", "Find and open files", "Searches Desktop, Documents, Downloads, Pictures, Videos and Music by name.", "“open my invoice” · “find file budget”", true, O),
            S("screenshot", "On this PC", "mon", "Screenshot", "Saves a picture of the whole screen to Pictures\\ShowMe.", "“take a screenshot”", true, O),
            S("workflows", "On this PC", "flow", "Workflows", "One phrase runs several steps you saved on the Workflows page.", "“film time” → open OBS + volume 20", true, O),
            S("power", "On this PC", "power", "Lock, sleep, shut down", "Off until you turn it on. Always waits for your Yes.", "“lock the computer”", true, O, A),
            S("weather", "Look up", "cloud", "Weather", "Today and tomorrow for your city, from Open-Meteo.", "“will it rain tomorrow?”", true, F),
            S("wiki", "Look up", "search", "Wikipedia and explain", "A short answer with its source.", "“who invented the telephone?”", true, F),
            S("news", "Look up", "list", "News", "The latest headlines on any topic, with links.", "“news about electric cars”", true, F),
            S("github", "Look up", "grid", "GitHub", "Finds open-source projects on GitHub.", "“find a PDF library on GitHub”", true, F),
            S("web", "Look up", "open", "Read a web page", "Reads a page you give it and sums it up.", "“summarise this link” (or copy a link first)", true, K),
            S("videos", "Look up", "play", "New videos", "The latest uploads of YouTube channels you follow. Say “follow channel @name”.", "“any new videos?”", true, F),
            S("gmail", "Your accounts", "file", "Gmail", "Search and read mail, write a draft. Never sends.", "“any mail from the bank today?”", true, G, "ask|Draft only"),
            S("calendar", "Your accounts", "clock", "Calendar", "Reads today's and this week's meetings.", "“what's on my calendar tomorrow?”", true, G),
            S("drive", "Your accounts", "folder", "Drive", "Finds files in your Google Drive by name.", "“find the budget sheet in Drive”", true, G),
            S("channel", "Your accounts", "play", "YouTube channel", "Views and subscribers of your own channel.", "“how is my channel doing?”", true, G),
            S("wake", "Voice and memory", "wave", "“Hey ShowMe”", "Wake word. Off until you turn it on; then Windows' own speech recognizer listens for it on this PC.", "“Hey ShowMe” … then speak", true, "off|Listens offline"),
            S("talk", "Voice and memory", "mic", "Talk", "Talk back and forth: it answers out loud and remembers the talk until you say bye.", "“let's talk” … “bye”", true, K),
            S("voiceoff", "Voice and memory", "vol", "Offline voice", "Hears and speaks with Windows' own speech, without internet and without a key. English is heard best.", "Turn on, then hold Ctrl + Alt + Space", true, O, "|No download"),
            S("memory", "Voice and memory", "brain", "What I remember", "Notes you ask it to keep, only on this PC. Never passwords.", "“remember my car is a Corolla”", true, O),
            S("tasks", "Work tools", "list", "Tasks", "A simple to-do list with due dates.", "“add task send quote Friday”", true, O),
            S("video", "Work tools", "play", "Video helpers", "Cuts the silent parts out of a video, or writes subtitles (.srt) with Gemini. Uses the free ffmpeg.", "“cut the silence from my interview”", true, O, "|Subtitles: Gemini key"),
            S("chats", "Work tools", "book", "Old AI chats", "Searches chats you exported from ChatGPT, Gemini or Claude, kept in Documents\\ShowMe\\Chats.", "“what did I ask about visas?”", true, O),
            S("phone", "Work tools", "mon", "Phone inbox", "Type a note on your phone and it shows here. Locked on the phone; goes through your own free Cloudflare.", "Settings → Phone inbox", true, "|Your Cloudflare") };
        public static Skill Get(string id) => All.First(s => s.Id == id);

        // ---- what ShowMe needs from the bar
        public Func<string, bool, Task> Tell = (s, b) => Task.CompletedTask; public Action<string> Say = s => { }; public Func<string, Task<bool>> Sure = s => Task.FromResult(false);
        public Func<string, Task> Screen = g => Task.CompletedTask; public Func<IntPtr> LastWindow = () => IntPtr.Zero; public Func<Task> HideBar = () => Task.CompletedTask, ShowBar = () => Task.CompletedTask;
        public Action Changed = () => { }; public Action<string> OpenMain = p => { };
        readonly Config C; public Skills(Config c) { C = c; Load(); }
        /// <summary>Tests: understand and log, but change nothing on the PC.</summary>
        public static bool Dry = Environment.GetCommandLineArgs().Contains("--dry");

        // ---- saved data, in the settings folder
        static readonly JavaScriptSerializer J = new JavaScriptSerializer();
        public class Reminder { public string Id = Guid.NewGuid().ToString("N").Substring(0, 8), Text = ""; public DateTime At; }
        public class Note { public string Text = ""; public DateTime At = DateTime.Now; }
        public class Flow { public string Name = ""; public List<string> Steps = new List<string>(); }
        public List<Reminder> Reminders = new List<Reminder>(); public List<Note> Notes = new List<Note>(); public List<Flow> Flows = new List<Flow>();
        static string P(string n) => Path.Combine(Config.Dir, n + ".json");
        static T Read<T>(string n) where T : new() { try { if (File.Exists(P(n))) return J.Deserialize<T>(File.ReadAllText(P(n))) ?? new T(); } catch { } return new T(); }
        void Load() { Reminders = Read<List<Reminder>>("reminders"); Notes = Read<List<Note>>("notes"); Flows = Read<List<Flow>>("workflows"); Todos = Read<List<Todo>>("tasks"); Answers = Read<List<Answer>>("answers"); }
        public void Save() { Directory.CreateDirectory(Config.Dir); File.WriteAllText(P("reminders"), J.Serialize(Reminders)); File.WriteAllText(P("notes"), J.Serialize(Notes)); File.WriteAllText(P("workflows"), J.Serialize(Flows)); File.WriteAllText(P("tasks"), J.Serialize(Todos)); File.WriteAllText(P("answers"), J.Serialize(Answers)); Changed(); }

        // ---- the activity log: one line per action, each line chained to the one before, so a changed line shows
        public static string LogFile => Path.Combine(Config.Dir, "activity.log");
        static readonly object LogLock = new object();
        public static void Log(string skill, string what) { try { lock (LogLock) { Directory.CreateDirectory(Config.Dir); var last = File.Exists(LogFile) ? File.ReadLines(LogFile).LastOrDefault() ?? "" : ""; var prev = last.Length >= 8 ? last.Substring(last.Length - 8) : "00000000";
                    var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " + skill + " | " + what.Replace("\n", " ") + (Dry ? " (test, nothing done)" : ""); string h; using (var s = SHA256.Create()) h = BitConverter.ToString(s.ComputeHash(Encoding.UTF8.GetBytes(prev + line))).Replace("-", "").Substring(0, 8).ToLowerInvariant();
                    File.AppendAllText(LogFile, line + " | " + h + "\n"); } } catch { } }
        /// <summary>True when no line of the log was changed or removed in the middle.</summary>
        public static bool LogIntact() { try { if (!File.Exists(LogFile)) return true; var prev = "00000000"; foreach (var l in File.ReadLines(LogFile)) { int i = l.LastIndexOf(" | "); if (i < 0) return false; var line = l.Substring(0, i); var h = l.Substring(i + 3); string want; using (var s = SHA256.Create()) want = BitConverter.ToString(s.ComputeHash(Encoding.UTF8.GetBytes(prev + line))).Replace("-", "").Substring(0, 8).ToLowerInvariant(); if (h != want) return false; prev = h; } return true; } catch { return false; } }

        // ---- understanding a sentence
        static Match M(string t, string p) => Regex.Match(t, p, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// <summary>What a sentence asks for, without doing it: (skill, action, words). Null when it is a job for the screen.</summary>
        public static (string skill, string act, string arg)? Understand(string text) {
            var t = Regex.Replace(text.Trim(), @"^(hey\s+showme[,!. ]*|please\s+|can you\s+|could you\s+|showme[,:]\s*)", "", RegexOptions.IgnoreCase).Trim().TrimEnd('.', '!', '?').Trim(); Match m;
            t = Regex.Replace(t, @"\s+(please|for me|now)$", "", RegexOptions.IgnoreCase);
            // notes
            if ((m = M(t, @"^(?:remember|note|make a note)\s+(?:that\s+)?(.+)$")).Success && !M(t, @"^remember to\b").Success) return ("memory", "save", m.Groups[1].Value);
            if ((m = M(t, @"^(?:what do you (?:remember|know)(?: about)?|what did i (?:tell you|say) about|what is my|what's my|whats my)\s*(.*)$")).Success) return ("memory", "find", m.Groups[1].Value);
            if (M(t, @"^(forget everything|clear (my )?notes)$").Success) return ("memory", "clear", "");
            // reminders and timers
            if (M(t, @"^(show|list|what are) (my )?(reminders|timers|alarms)$").Success) return ("remind", "list", "");
            if (M(t, @"^(cancel|delete|clear|remove) (all )?(my )?(reminders?|timers?|alarms?)$").Success) return ("remind", "clear", "");
            if ((m = M(t, @"^(?:set (?:a |an )?)?(timer|alarm)\s+(?:for\s+|at\s+)?(.+)$")).Success) return ("remind", m.Groups[1].Value.ToLower(), m.Groups[2].Value);
            if ((m = M(t, @"^remind me\s+(.+)$")).Success || (m = M(t, @"^(.+?)\s+(?:ki|ka)\s+yaad dila(?:na|o|ana)?$")).Success) return ("remind", "add", m.Groups[1].Value);
            // sound
            if ((m = M(t, @"^(?:set |turn )?(?:the )?volume (?:to |at )?(\d{1,3})\s*(%|percent)?$")).Success || (m = M(t, @"^(?:set )?(?:the )?volume (?:up|down)? ?(?:to )?(\d{1,3})")).Success) return ("sound", "set", m.Groups[1].Value);
            if (M(t, @"^((turn |make it |volume )?(up|louder)|turn (the )?(volume|sound) up|louder|volume up)$").Success) return ("sound", "up", "");
            if (M(t, @"^((turn |make it |volume )?(down|quieter|softer)|turn (the )?(volume|sound) down|quieter|volume down)$").Success) return ("sound", "down", "");
            if (M(t, @"^(mute|silence)( (the )?(sound|volume|pc|computer|speakers))?$").Success) return ("sound", "mute", "");
            if (M(t, @"^(unmute|sound on)( (the )?(sound|volume|pc|computer|speakers))?$").Success) return ("sound", "unmute", "");
            if (M(t, @"^(play|pause|resume|stop)( the)?( music| song| video| track| media)?$").Success) return ("sound", "play", "");
            if (M(t, @"^(next|skip)( the)?( song| track| video)?$|^play (the )?next( song| track)?$").Success) return ("sound", "next", "");
            if (M(t, @"^(previous|last|go back)( the)?( song| track| video)$|^play (the )?previous( song| track)?$").Success) return ("sound", "prev", "");
            // a picture of the screen
            if (M(t, @"^(take |make |grab |save )?(a |the )?(screenshot|screen shot|print ?screen|picture of (the |my )?screen)$").Success) return ("screenshot", "take", "");
            // power
            if (M(t, @"^lock( the| my)?( computer| pc| screen| laptop)?$").Success) return ("power", "lock", "");
            if (M(t, @"^(cancel|stop|abort) (the )?(shut ?down|restart)$").Success) return ("power", "cancel", "");
            if (M(t, @"^(put (the |my )?(computer|pc|laptop) to sleep|(go to )?sleep|sleep( the| my)? (computer|pc|laptop))$").Success) return ("power", "sleep", "");
            if (M(t, @"^(shut ?down|turn off|switch off|power off)( the| my)?( computer| pc| laptop)?$").Success) return ("power", "shutdown", "");
            if (M(t, @"^(restart|reboot)( the| my)?( computer| pc| laptop)?$").Success) return ("power", "restart", "");
            // look up, accounts and tasks (before windows and files, which also start with find and show)
            var more = Understand3(t) ?? Understand2(t, text); if (more != null) return more;
            // windows
            if ((m = M(t, @"^snap\s+(.*?)\s*(?:to (?:the )?)?(left|right)(?: side)?$")).Success) return ("windows", "snap-" + m.Groups[2].Value.ToLower(), m.Groups[1].Value);
            if ((m = M(t, @"^(minimi[sz]e|maximi[sz]e|restore|close)\s*(.*)$")).Success && !M(m.Groups[2].Value, @"^(the |this )?(tab|file|document|menu|dialog|popup)\b").Success) { var a = m.Groups[1].Value.ToLower(); return ("windows", a.StartsWith("minimi") ? "min" : a.StartsWith("maximi") ? "max" : a, m.Groups[2].Value); }
            if ((m = M(t, @"^(?:switch to|go to|show)\s+(?:the\s+)?(.+?)\s+window$")).Success) return ("windows", "restore", m.Groups[1].Value);
            // files
            if ((m = M(t, @"^(?:find|search for|look for|where is|where's)\s+(?:the |my )?(?:files?|documents?|pdf|photos?|pictures?)\s+(?:called |named |about |with )?(.+)$")).Success) return ("files", "find", m.Groups[1].Value);
            if ((m = M(t, @"^(?:find|where is|where's|look for)\s+my\s+(.+)$")).Success) return ("files", "find", m.Groups[1].Value);
            if ((m = M(t, @"^open\s+(?:the |my )?(?:file|document|pdf)\s+(?:called |named )?(.+)$")).Success || (m = M(t, @"^open\s+my\s+(.+)$")).Success) return ("files", "open", m.Groups[1].Value);
            // apps and sites
            if ((m = M(t, @"^(?:open|start|launch|run|go to)\s+(?:the\s+)?(.+?)(\s+(?:website|site|app|application|program))?$")).Success || (m = M(t, @"^(.+?)\s+(?:kholo|khol do|chalao|चालू करो|खोलो|کھولو)$")).Success)
                return ("apps", m.Groups[2].Value.Trim().ToLower().StartsWith("web") || m.Groups[2].Value.Trim().ToLower() == "site" || M(text, @"^go to").Success ? "site" : "open", m.Groups[1].Value);
            if ((m = M(t, @"^(?:search|google)\s+(?:for\s+)?(.+)$")).Success && !M(t, @"^search (for )?(the |my )?files?").Success) return ("apps", "search", m.Groups[1].Value);
            return null; }

        /// <summary>Does what the sentence asks if it is one of the skills. False: it is a job for the screen (or a workflow name was not found).</summary>
        public async Task<bool> Try(string text) {
            var flow = Flows.FirstOrDefault(f => string.Equals(f.Name.Trim(), Regex.Replace(text.Trim(), @"^(run|start|do)\s+(the\s+)?(workflow\s+)?", "", RegexOptions.IgnoreCase).Trim().TrimEnd('.', '!'), StringComparison.OrdinalIgnoreCase));
            if (flow != null) { if (!C.Has("workflows")) { await Off("workflows"); return true; } await RunFlow(flow); return true; }
            var u = Understand(text); if (u == null) { if (Talking) { try { return await Talk("say", text); } catch (Exception e) { await Tell(e.Message, false); return true; } } return false; } var (skill, act, arg) = u.Value;
            if (Talking && (skill == "wiki" || skill == "memory" && act == "find")) { try { return await Talk("say", text); } catch (Exception e) { await Tell(e.Message, false); return true; } }
            if (!C.Has(skill)) { await Off(skill); return true; }
            try { return await Do(skill, act, arg.Trim()); } catch (Exception e) { await Tell("That did not work: " + e.Message, false); Log(skill, act + " failed: " + e.Message); return true; } }
        Task Off(string id) => Tell("“" + Get(id).Name + "” is turned off. Turn it on in the main window, on the Skills page.", false);
        async Task Done(string skill, string what, string say = null) { Log(skill, what); await Tell(say ?? what, false); Say(say ?? what); }

        async Task<bool> Do(string skill, string act, string arg) {
            switch (skill) {
                case "memory":
                    if (act == "save") { if (Regex.IsMatch(arg, @"pass(word|code)|\bpin\b|otp|cvv|card number|iban|پاس ورڈ|पासवर्ड", RegexOptions.IgnoreCase)) { await Tell("I do not keep passwords, PINs or card numbers. Please keep them in a password manager.", false); return true; } Notes.Add(new Note { Text = arg }); Save(); await Done("memory", "Remembered: " + arg, "I will remember that."); return true; }
                    if (act == "clear") { if (!await Sure("Forget all " + Notes.Count + " notes?")) { await Tell("Kept them.", false); return true; } Notes.Clear(); Save(); await Done("memory", "Forgot all notes"); return true; }
                    { var hits = arg == "" ? Notes.AsEnumerable().Reverse().Take(3).ToList() : Notes.Select(n => (n, s: Sys.Score(n.Text, arg))).Where(x => x.s > 0).OrderByDescending(x => x.s).Select(x => x.n).Take(3).ToList();
                      if (hits.Count == 0 && arg != "") hits = Notes.Where(n => Regex.Split(arg.ToLower(), @"\W+").Any(w => w.Length > 2 && n.Text.ToLower().Contains(w))).Take(3).ToList();
                      await Tell(hits.Count == 0 ? (Notes.Count == 0 ? "I have no notes yet. Say “remember …” to keep one." : "I have no note about that.") : string.Join("   ·   ", hits.Select(n => n.Text)), false); if (hits.Count > 0) Say(hits[0].Text); return true; }
                case "remind":
                    if (act == "list") { var l = Reminders.OrderBy(r => r.At).ToList(); await Tell(l.Count == 0 ? "No reminders." : string.Join("   ·   ", l.Select(r => When(r.At) + ": " + r.Text)), false); return true; }
                    if (act == "clear") { int n = Reminders.Count; Reminders.Clear(); Save(); await Done("remind", "Cancelled " + n + " reminder" + (n == 1 ? "" : "s")); return true; }
                    { var (at, what) = act == "timer" ? (Time("in " + arg).at, "Timer: " + Regex.Replace(arg, @"^for\s+", "")) : act == "alarm" ? (Time("at " + Regex.Replace(arg, @"^(at|for)\s+", "")).at, "Alarm") : Time(arg);
                      if (at == null) { await Tell("When? For example: “remind me in 10 minutes to check the oven” or “remind me at 5 pm to call Ali”.", false); return true; }
                      if (act == "add" && what == "") what = "Reminder";
                      Reminders.Add(new Reminder { Text = Cap(what), At = at.Value }); Save(); await Done("remind", "Reminder " + When(at.Value) + ": " + Cap(what), "OK. " + When(at.Value) + ", I will remind you: " + what); return true; }
                case "sound":
                    if (Dry) { await Done("sound", act + " " + arg); return true; }
                    if (act == "set") { var v = int.Parse(arg); Sys.Volume = v; await Done("sound", "Volume " + Math.Min(100, v) + "%"); return true; }
                    if (act == "up" || act == "down") { var v = Sys.Volume; if (v < 0) { await Tell("No speakers found.", false); return true; } Sys.Volume = v + (act == "up" ? 10 : -10); await Done("sound", "Volume " + Sys.Volume + "%"); return true; }
                    if (act == "mute" || act == "unmute") { Sys.Mute(act == "mute"); Log("sound", act); await Tell(act == "mute" ? "Muted." : "Sound on.", false); return true; }
                    Sys.Key(act == "next" ? Sys.NextTrack : act == "prev" ? Sys.PrevTrack : Sys.PlayPause); Log("sound", act); await Tell(act == "next" ? "Next." : act == "prev" ? "Previous." : "Play / pause.", false); return true;
                case "screenshot": {
                    if (Dry) { await Done("screenshot", "Screenshot"); return true; }
                    await HideBar(); await Task.Delay(250); string path; try { path = Sys.Screenshot(); } finally { await ShowBar(); }
                    await Done("screenshot", "Saved " + Path.GetFileName(path) + " in Pictures\\ShowMe", "Screenshot saved."); return true; }
                case "power": {
                    var say = act == "lock" ? "Lock the computer?" : act == "sleep" ? "Put the computer to sleep?" : act == "shutdown" ? "Shut down the computer in 40 seconds? You can say “cancel shutdown” until then." : act == "restart" ? "Restart the computer in 40 seconds? You can say “cancel restart” until then." : null;
                    if (act == "cancel") { if (!Dry) Sys.CancelShutdown(); await Done("power", "Cancelled the shutdown or restart."); return true; }
                    if (!await Sure(say)) { await Tell("OK, I did nothing.", false); Log("power", act + " declined"); return true; }
                    Log("power", act + " approved"); if (Dry) { await Tell("Test: " + act, false); return true; }
                    if (act == "lock") Sys.Lock(); else if (act == "sleep") Sys.Sleep(); else Sys.Shutdown(act == "restart"); await Tell(act == "shutdown" || act == "restart" ? "In 40 seconds. Say “cancel shutdown” to stop it." : "", false); return true; }
                case "windows": {
                    var h = Sys.FindWindow(arg, LastWindow()); if (h == IntPtr.Zero) { await Tell(arg == "" ? "Which window? For example: “minimise Notepad”." : "I could not find an open window called “" + arg + "”.", false); return true; }
                    var name = Sys.WindowName(h);
                    if (act == "close") { if (!await Sure("Close “" + name + "”? If it has unsaved work, it will ask you first.")) { await Tell("OK, I left it open.", false); return true; } }
                    if (!Dry) { if (act == "min") Sys.Minimise(h); else if (act == "max") Sys.Maximise(h); else if (act == "restore") Sys.Restore(h); else if (act == "close") Sys.Close(h); else Sys.Snap(h, act == "snap-left"); }
                    var verb = act == "min" ? "Minimised" : act == "max" ? "Maximised" : act == "restore" ? "Showing" : act == "close" ? "Closed" : act == "snap-left" ? "Snapped to the left:" : "Snapped to the right:"; Log("windows", verb + " " + name); await Tell(verb + " " + name, false); return true; }
                case "files": {
                    var found = await Task.Run(() => Sys.FindFiles(arg)); if (found.Count == 0) { if (act == "open" && Sys.FindApp(arg) is var app && app != null) return await Do("apps", "open", arg); await Tell("I found no file called “" + arg + "” in Desktop, Documents, Downloads, Pictures, Videos or Music.", false); return true; }
                    var f = found[0]; if (act == "open") { if (!Dry) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f.FullName) { UseShellExecute = true })?.Dispose(); await Done("files", "Opened " + f.Name + (found.Count > 1 ? " (" + (found.Count - 1) + " more found)" : ""), "Opening " + Path.GetFileNameWithoutExtension(f.Name)); return true; }
                    if (!Dry) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + f.FullName + "\"")?.Dispose(); Log("files", "Found " + f.Name);
                    await Tell("Found " + found.Count + (found.Count == 20 ? "+" : "") + ": " + string.Join("   ·   ", found.Take(4).Select(x => x.Name)) + ". The first one is shown in File Explorer.", false); return true; }
                case "apps": {
                    if (act == "search") { var q = "https://www.google.com/search?q=" + Uri.EscapeDataString(arg); if (!Dry) Sys.Start(q); await Done("apps", "Searching the web for " + arg); return true; }
                    if (Regex.IsMatch(arg, @"^(the )?(file|folder|document)s?$", RegexOptions.IgnoreCase)) return false;
                    var site = Sys.Site(arg, act == "site"); if (site != null) { if (!Dry) Sys.Start(site); await Done("apps", "Opening " + site.Replace("https://", "").Replace("www.", "")); return true; }
                    var a = await Task.Run(() => Sys.FindApp(arg)); if (a == null) { if (act == "site") { await Tell("I do not know that website. Say its address, like “open example.com”.", false); return true; } return false; }   // not an app: the screen lesson tries it
                    if (!Dry) Sys.Start(a.Value.start); await Done("apps", "Opening " + a.Value.name); return true; }
                default: return await Do2(skill, act, arg);
            }
            return false; }

        public async Task RunFlow(Flow f) {
            Log("workflows", "Run " + f.Name); await Tell("Workflow “" + f.Name + "”: " + f.Steps.Count + " steps", false);
            foreach (var step in f.Steps.Where(s => s.Trim() != "")) { await Tell("“" + f.Name + "”: " + step, false); if (!await Try(step)) await Screen(step); await Task.Delay(600); }
            await Tell("Workflow “" + f.Name + "” done.", false); }

        // ---- reminders: due ones are spoken and shown
        public async Task Tick() { var due = Reminders.Where(r => r.At <= DateTime.Now).ToList(); if (due.Count == 0) return; foreach (var r in due) Reminders.Remove(r); Save();
            foreach (var r in due) { Log("remind", "Reminded: " + r.Text); System.Media.SystemSounds.Exclamation.Play(); await Tell("⏰  " + r.Text, false); Say(r.Text); } }

        // ---- times like "in 10 minutes", "at 5 pm", "tomorrow at 7:30", "at 17:45"
        static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1);
        public static string When(DateTime t) { var d = t.Date == DateTime.Today ? "today" : t.Date == DateTime.Today.AddDays(1) ? "tomorrow" : t.ToString("ddd d MMM", CultureInfo.InvariantCulture); var left = t - DateTime.Now; return left.TotalMinutes < 90 && left.TotalMinutes >= 0 ? "in " + Math.Max(1, (int)Math.Round(left.TotalMinutes)) + " min" : d + " at " + t.ToString("h:mm tt", CultureInfo.InvariantCulture).ToLower(); }
        /// <summary>Takes the time out of a sentence and gives the rest as what to remind.</summary>
        public static (DateTime? at, string what) Time(string s, DateTime? now = null) {
            var n = now ?? DateTime.Now; s = " " + s.Trim() + " "; DateTime? at = null; Match m; double Num(string x) => Regex.IsMatch(x, @"^(a|an|one)$", RegexOptions.IgnoreCase) ? 1 : x.ToLower() == "half an" ? .5 : double.Parse(x, CultureInfo.InvariantCulture);
            if ((m = M(s, @"\s(?:in|after|for)\s+(\d+(?:\.\d+)?|an?|one|half an)\s*(seconds?|secs?|minutes?|mins?|hours?|hrs?|days?)\b")).Success) { var v = Num(m.Groups[1].Value); var u = m.Groups[2].Value.ToLower(); at = u.StartsWith("s") ? n.AddSeconds(v) : u.StartsWith("m") ? n.AddMinutes(v) : u.StartsWith("h") ? n.AddHours(v) : n.AddDays(v); }
            else if ((m = M(s, @"\s(?:(today|tomorrow|tonight)\s+)?at\s+(\d{1,2})(?:[:.](\d{2}))?\s*(am|pm|a\.m\.|p\.m\.)?(?:\s+(today|tomorrow|tonight))?(?=\W)")).Success
                  || (m = M(s, @"\s(?:(today|tomorrow|tonight)\s+)?(\d{1,2})(?:[:.](\d{2}))?\s*(am|pm|a\.m\.|p\.m\.)(?:\s+(today|tomorrow|tonight))?(?=\W)")).Success
                  || (m = M(s, @"\s(?:(today|tomorrow|tonight)\s+)?(\d{1,2})[:.](\d{2})()(?:\s+(today|tomorrow|tonight))?(?=\W)")).Success) {
                int h = int.Parse(m.Groups[2].Value), mi = m.Groups[3].Success && m.Groups[3].Value != "" ? int.Parse(m.Groups[3].Value) : 0; var ap = m.Groups[4].Value.ToLower().Replace(".", ""); var day = (m.Groups[1].Value + m.Groups[5].Value).ToLower();
                if (h > 23 || mi > 59) return (null, s.Trim()); if (ap == "pm" && h < 12) h += 12; if (ap == "am" && h == 12) h = 0; if (day == "tonight" && h < 12) h += 12;
                var t = n.Date.AddHours(h).AddMinutes(mi); if (day == "tomorrow") t = t.AddDays(1);
                else if (t <= n) { if (ap == "" && h < 12 && t.AddHours(12) > n) t = t.AddHours(12); else if (day != "today") t = t.AddDays(1); } at = t; }
            if (at == null) return (null, s.Trim());
            var rest = (s.Substring(0, m.Index) + " " + s.Substring(m.Index + m.Length)).Trim(); rest = Regex.Replace(rest, @"^(to|that|about)\s+|\s+(today|tomorrow|tonight)$", "", RegexOptions.IgnoreCase).Trim(); rest = Regex.Replace(rest, @"^(to|that|about)\s+", "", RegexOptions.IgnoreCase).Trim();
            return (at, rest); }
    }
}
