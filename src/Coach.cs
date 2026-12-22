using System; using System.Collections.Generic; using System.Drawing; using System.Linq; using System.Text.RegularExpressions; using System.Threading; using System.Threading.Tasks;
namespace ShowMe {
    /// <summary>Runs a lesson: look, show one step, wait until the person did it (or do it), look again.</summary>
    public partial class Coach {
        public Config C; public Brain Mind; public Voice Talk; public Overlay Page; public Action<string, bool> Status; public Func<string, Task<bool>> Confirm; public Func<string, Task<string>> Question; public Action<bool> Busy; public Action Release;
        CancellationTokenSource run; volatile bool next; public bool Running => run != null; public string LastResult = "idle", Now = ""; public Rectangle? Target; public string FoundBy = "";
        /// <summary>The parts of a long goal (finished ones first), the part being done now, and how each step was done: mouse, uia or keys.</summary>
        public string[] PlanNow = new string[0]; public int PartNow; public int Replans; public readonly List<string> Log = new List<string>();
        /// <summary>Background mode: keep working in the window that was in front at the start, without the mouse, when the person switches away.</summary>
        public bool Background; public IntPtr Window;
        string T(string k) => Words.T(k, C.Lang);
        public void Stop() { run?.Cancel(); } public void Next() { next = true; }
        Task Ui(Action a) => Page.Dispatcher.InvokeAsync(a).Task;

        /// <summary>video: a YouTube link to learn from; goal is then the person's own words next to it.</summary>
        public async Task Begin(string goal, bool teach, Lesson lesson = null, string video = null) {
            if (run != null) { Stop(); for (int i = 0; i < 40 && run != null; i++) await Task.Delay(50); }
            var mine = run = new CancellationTokenSource(); var stop = mine.Token; stop.Register(() => Release?.Invoke()); Busy(true); LastResult = "running"; Now = ""; string end = T("stopped"); PlanNow = new string[0]; PartNow = 0; Replans = 0; Clip = ""; ClipAt = ""; if (video != null || !string.IsNullOrEmpty(lesson?.video)) { VideoSteps = new string[0]; LessonFile = ""; } lock (Log) Log.Clear();
            Eyes.Lock = Background && !teach && lesson == null ? (Window != IntPtr.Zero && Native.IsWindow(Window) ? Window : Eyes.Current()) : IntPtr.Zero;
            try { end = video != null ? await Learn(video, goal, teach, stop) : !string.IsNullOrEmpty(lesson?.video) ? await Follow(lesson, true, stop) : lesson != null && lesson.showme == 1 ? await Shared(lesson, stop) : lesson != null ? await Offline(lesson, teach, stop) : await Simple(goal, teach, stop) ?? await Guided(goal, teach, stop); LastResult = "done"; Talk.Say(end); }
            catch (OperationCanceledException) { LastResult = "stopped"; Talk.Hush(); }
            catch (BrainError e) { end = e.Message; LastResult = "error: " + e.Message; }
            catch (Exception e) { end = "Something went wrong: " + e.Message; LastResult = "error: " + e.Message; }
            finally { Clip = ""; ClipAt = ""; await Ui(() => Page.Clear()); Eyes.Lock = IntPtr.Zero; Window = IntPtr.Zero; run = null; Busy(false); Status(end, false); }
        }

        /// <summary>Goals with several actions are split into parts. Each part ends with a check of the screen; a failed check plans the rest again.</summary>
        static bool Long(string g) => g.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length >= 12 || Regex.IsMatch(g, @"\b(and|then|after that|afterwards)\b|,|;|\s(اور|پھر|और|फिर|ثم)\s", RegexOptions.IgnoreCase);
        async Task<string> Guided(string goal, bool teach, CancellationToken stop) {
            if (!C.Ready) throw new BrainError(T("nokey"));
            var past = new List<string>(); string same = ""; int again = 0, checks = 0, fails = 0, inPart = 0, blocked = 0;
            List<string[]> plan = null; var finished = new List<string>(); int part = 0; string start = null;
            void Show() { PlanNow = finished.Concat(plan.Skip(part).Select(p => p[0])).ToArray(); PartNow = finished.Count; }
            async Task Again(Shot at, string why) {
                if (++Replans > 3) throw new BrainError("I lost my way in this task, so I stopped. Please try a shorter goal.");
                Status(T("look"), false); plan = await Mind.Plan(goal, at, finished, why, stop); part = 0; fails = 0; inPart = 0; Show(); lock (Log) Log.Add("new plan: " + string.Join(" / ", plan.Select(p => p[0]))); past.Add("New plan for the rest: " + string.Join(" / ", plan.Select(p => p[0])));
            }
            for (int n = 1; n <= 80; n++) {
                stop.ThrowIfCancellationRequested(); Status(T("look"), false);
                var shot = await Task.Run(() => Eyes.Look(true)); if (shot.Window == IntPtr.Zero) shot.Jpeg = Eyes.Picture(shot.Area = Native.MonitorArea(Native.Cursor));
                if (start == null) start = Brain.Brief(shot);
                if (plan == null) { plan = Long(goal) ? await Mind.Plan(goal, shot, finished, "", stop) : new List<string[]> { new[] { goal, "" } }; Show(); lock (Log) Log.Add("plan: " + string.Join(" / ", plan.Select(p => p[0] + (p[1] == "" ? "" : " => " + p[1])))); }
                bool many = plan.Count > 1 || finished.Count > 0; var cur = plan[Math.Min(part, plan.Count - 1)];
                var s = await Mind.Next(goal, past, shot, teach, stop, many ? (finished.Count + part + 1) + " of " + (finished.Count + plan.Count) + ": " + cur[0] : "", start);
                if (s.done) {
                    bool last = part >= plan.Count - 1;
                    var recent = past.Where(x => char.IsDigit(x[0])).Skip(Math.Max(0, past.Count(x => char.IsDigit(x[0])) - 10)).ToList();
                    var miss = checks++ < (many ? 12 : 4) ? await Mind.Check(many ? (cur[1] != "" ? cur[1] : cur[0]) : goal, shot, stop, recent, start) : "";
                    if (miss == "" && many && last) miss = checks++ < 12 ? await Mind.Check(goal, shot, stop, recent, start) : "";   // the last part is done: is the whole goal?
                    lock (Log) Log.Add("check: " + (miss == "" ? "ok" : miss));
                    if (miss == "") {
                        if (!many || last) return s.say;
                        finished.Add(cur[0]); past.Add("Part " + finished.Count + " finished and checked: " + cur[0]); part++; inPart = 0; fails = 0; Show(); Status(finished.Count + 1 + "/" + (finished.Count + plan.Count - part) + "  " + plan[part][0], false); continue;
                    }
                    if (many && !last && plan[part + 1][1] != "" && checks++ < 12 && await Mind.Check(plan[part + 1][1], shot, stop, recent, start) == "") {   // one step may have finished this part and the next
                        lock (Log) Log.Add("check: the next part is finished too"); finished.Add(cur[0]); finished.Add(plan[part + 1][0]); part += 2; inPart = 0; fails = 0;
                        if (part >= plan.Count) { if (await Mind.Check(goal, shot, stop, recent, start) == "") return s.say; plan.Add(new[] { goal, "" }); } Show(); continue; }
                    past.Add("NOT DONE yet. " + miss + ". Choose the next step. If the list shows by its state that this is already finished (for example ticked), set done instead of clicking again.");
                    if (many && ++fails >= 3) await Again(shot, miss);
                    continue;
                }
                if (s.ask) { Talk.Say(s.say); LastResult = "waiting for an answer: " + s.say; var a = await Question(s.say); LastResult = ""; stop.ThrowIfCancellationRequested(); past.Add("You asked: " + s.say + " The person answered: " + a); continue; }
                var item = s.id > 0 ? shot.Items.FirstOrDefault(i => i.Id == s.id) : null; if (s.thing != "" && !string.Equals(item?.Name, s.thing, StringComparison.OrdinalIgnoreCase)) { var named = shot.Items.Where(i => string.Equals(i.Name, s.thing, StringComparison.OrdinalIgnoreCase)).ToList(); if (named.Count == 1) item = named[0]; } Rectangle? box = item?.Box;
                if (s.act == "choose") { if (item == null || item.Kind != "dropdown") { var dd = shot.Items.Where(i => i.Kind == "dropdown").ToList(); if (item?.Kind == "item" || item?.Kind == "menu") { s.act = "click"; } else if (dd.Count == 1) { item = dd[0]; box = item.Box; } } if (s.act == "choose" && item == null) { past.Add("Step not possible: choose needs the id of a dropdown. Choose another."); if (++again > 3) throw new BrainError("I could not find the next step on this screen."); continue; } }
                if (s.act == "choose" && teach) { var opt = item.State == "expanded" ? shot.Items.FirstOrDefault(i => (i.Kind == "item" || i.Kind == "menu") && string.Equals(i.Name, s.text, StringComparison.OrdinalIgnoreCase)) : null; if (opt != null) { item = opt; box = opt.Box; } s.act = "click"; }
                if (box == null && s.act.Contains("click")) { if (s.x < 0 || s.y < 0 || s.x > 1000 || s.y > 1000) { past.Add("Step not possible: no such thing on the screen. Choose another."); if (++again > 3) throw new BrainError("I could not find the next step on this screen."); continue; } box = new Rectangle(shot.Area.X + s.x * shot.Area.Width / 1000 - 22, shot.Area.Y + s.y * shot.Area.Height / 1000 - 16, 44, 32); }
                if (s.act == "type" && item != null && (item.Kind == "button" || item.Kind == "link" || item.Kind == "tab" || item.Kind == "menu")) s.act = "click";
                var key = s.act + s.id + s.text + s.x + s.y + Eyes.Mark(shot); if (key == same && ++again >= 3) throw new BrainError("The screen is not changing, so I stopped."); if (key != same) again = 0; same = key;
                var did = await Perform(s, item, box, shot, n, teach, stop);
                past.Add(n + ". " + s.act + " " + (item?.Name ?? "") + (item != null && item.State != "" ? " [" + item.State + "]" : "") + (s.act == "type" || s.act == "key" || s.act == "choose" ? " \"" + s.text + "\"" : "") + ": " + did);
                if (did.StartsWith("NEEDS FRONT")) { if (++blocked >= 2) { await Front(shot, stop); blocked = 0; } } else blocked = 0;
                if (many && ++inPart > 14) await Again(shot, "part " + cur[0] + " took too many steps");
            }
            return T("stopped");
        }
        /// <summary>Background mode reached a step that needs the mouse: wait until the person brings the window to the front.</summary>
        async Task Front(Shot shot, CancellationToken stop) {
            var say = "This step needs the mouse. Click on " + (shot.App == "" ? "the window" : shot.App) + " to bring it to the front, and I will go on."; Status(say, false); Talk.Say(say); LastResult = "waiting for the window";
            for (int i = 0; i < 600 && Eyes.Behind(shot.Window); i++) await Task.Delay(200, stop);
            LastResult = "running"; if (Eyes.Behind(shot.Window)) throw new BrainError("The window did not come to the front, so I stopped.");
        }

        async Task<string> Offline(Lesson l, bool teach, CancellationToken stop) {
            for (int n = 0; n < l.steps.Count; n++) {
                var st = l.steps[n]; Item item = null; Shot shot = null;
                for (int i = 0; i < (st.orKey != "" ? 3 : 20); i++) { shot = await Task.Run(() => Eyes.Look(false)); item = Lesson.Find(st, shot) ?? ((st.find == "" && st.auto == "") && st.kind != "" ? shot.Items.FirstOrDefault(x => x.Kind == st.kind || st.kind == "document" && x.Kind == "textbox" && x.Box.Height > 120) : null); if (item != null || (st.find == "" && st.auto == "") && (st.kind == "" || i > 8)) break; await Task.Delay(300, stop); }
                bool other = item == null && (st.find != "" || st.auto != "") && st.orKey != ""; if (item == null && (st.find != "" || st.auto != "") && !other) throw new BrainError("This step was not found on your screen.");
                var did = await Perform(new Step { act = other ? "key" : st.act, text = other ? st.orKey : st.text, say = Lesson.In(st.say, C.Lang) }, item, item?.Box, shot, n + 1, teach, stop);
                if (!teach && did != "done by you" && st.orKey != "" && !other) did = await Perform(new Step { act = "key", text = st.orKey, say = Lesson.In(st.say, C.Lang) }, null, null, shot, n + 1, false, stop);
                if (!teach && did != "done by you") throw new BrainError("I stopped: " + did + ".");
            }
            return T("done");
        }

        /// <summary>A lesson somebody else recorded. The learner always does the clicking; a wrong click brings the same step again.</summary>
        async Task<string> Shared(Lesson l, CancellationToken stop) {
            for (int n = 0; n < l.steps.Count; n++) {
                var st = l.steps[n];
                for (int go = 1; ; go++) {
                    Target = null; FoundBy = ""; Shot shot = null; Item item = null; Rectangle? box = null;
                    if (st.act == "key") { shot = await Task.Run(() => Eyes.Look(false)); FoundBy = "keys"; }
                    else {
                        bool named = st.name != "" || st.auto != "", asked = false;
                        for (int i = 0; i < 80 && item == null; i++) {   // the learner may still be opening the program, so wait about a minute
                            shot = await Task.Run(() => Eyes.Look(false)); item = Recorder.Find(st, shot); if (item != null || !named) break;
                            bool there = st.app == "" || string.Equals(st.app, shot.App, StringComparison.OrdinalIgnoreCase);
                            if (i >= 6 && there && !asked && C.Ready) {   // the right program, but the name is different here: let the AI look
                                asked = true; Status(T("look"), false); shot = await Task.Run(() => Eyes.Look(true)); item = await Mind.Match(st, shot, stop); if (item != null) FoundBy = "ai"; else break;
                            }
                            else if (i == 6 && !there) { var open = File_.Open(st.app, C.Lang); Status(open, false); Talk.Say(open); }
                            await Task.Delay(400, stop);
                        }
                        if (item != null) { box = item.Box; if (FoundBy == "") FoundBy = "name"; }
                        else if (st.name == "" && st.auto == "" && st.act != "type") { var w = shot.Area; box = new Rectangle(w.X + (int)(st.rx * w.Width) - 22, w.Y + (int)(st.ry * w.Height) - 16, 44, 32); FoundBy = "place"; }
                        if (item == null && box == null && st.act != "type") throw new BrainError((st.app == "" || string.Equals(st.app, shot.App, StringComparison.OrdinalIgnoreCase) ? "" : "Open " + st.app + " first. ") + "I could not find \"" + st.name + "\" on this screen.");
                    }
                    var did = await Perform(new Step { act = st.act, text = st.text, say = File_.Say(FoundBy == "ai" ? new LessonStep { act = st.act, name = File_.Clean(item.Name) } : st, C.Lang) }, item, box, shot, n + 1, true, stop);
                    if (!did.StartsWith("NOT DONE")) break;
                    if (go >= 6) throw new BrainError("Let us start again from the beginning.");
                }
            }
            Target = null; return T("done");
        }

        async Task<string> Perform(Step s, Item item, Rectangle? box, Shot shot, int n, bool teach, CancellationToken stop) {
            if (s.act == "wait") { await Task.Delay(1500, stop); return "waited"; }
            bool secret = s.act == "type" && (item?.Secret == true || shot.Items.Any(i => i.Secret && i.Focused)); string say = secret ? T("secret") : s.say;
            var hint = secret ? "" : s.act == "type" ? s.text : s.act == "key" ? string.Join("\u0001", s.text.Split('+').Select(x => Cap(x.Trim()))) : "";
            bool behind = !teach && Eyes.Behind(shot.Window);   // background mode: never draw over the window the person is using
            if (!behind) await Ui(() => Page.Point(box, shot.Area, say, hint, n, C.Lang)); Target = box; Now = n + ". " + s.act + " " + (item?.Name ?? "") + " | " + say; Status(say, teach || secret); Talk.Say(say); next = false;
            if (teach || secret) return await Wait(secret ? "secret" : s.act, s.text, box, shot, stop);
            if (Brain.Risky(s, item)) { LastResult = "waiting for yes"; bool yes = await Confirm(say + (item != null && item.Name != "" && say.IndexOf(item.Name, StringComparison.OrdinalIgnoreCase) < 0 ? "  (" + item.Name + ")" : "")); LastResult = "running"; if (!yes) { stop.ThrowIfCancellationRequested(); return "the person said no to this step"; } }
            await Task.Delay(650, stop); bool Halt() => stop.IsCancellationRequested;
            if (behind || Eyes.Behind(shot.Window)) {   // the person works in another window: only what UI Automation can do
                var mine = Native.GetForegroundWindow();
                string u = await Task.Run(() => s.act == "choose" ? Reach.Choose(item, s.text, false, Halt) : s.act == "type" ? Reach.Fill(item, s.text) : Reach.Press(item, s.act));
                await Task.Delay(250, stop);
                if (!Eyes.Behind(shot.Window) && Native.IsWindow(mine)) {   // the program pulled itself to the front: give the front back at once, so the person's typing never lands here
                    Native.Give(mine); lock (Log) Log.Add("front taken by " + shot.App + ", given back");
                    if (u != null && u.StartsWith("opened")) u = null; else if (u != null) u += " (the program came to the front for a moment; it was given back)"; }
                stop.ThrowIfCancellationRequested(); lock (Log) Log.Add("uia " + s.act + " " + (item?.Name ?? "") + ": " + (u ?? "needs front"));
                if (u == null) return "NEEDS FRONT: this step needs the mouse or the keyboard, and the person is using another window. Choose a step that works without them, or wait";
                await Settle(stop); return u; }
            if (s.act == "choose") { var u = await Task.Run(() => Reach.Choose(item, s.text, true, Halt)); stop.ThrowIfCancellationRequested(); lock (Log) Log.Add("choose " + (item?.Name ?? "") + ": " + u); await Ui(() => Page.Clear()); await Settle(stop); return u; }
            if (Native.GetForegroundWindow() != shot.Window && shot.Window != IntPtr.Zero) { Native.SetForegroundWindow(shot.Window); await Task.Delay(120, stop); }
            if (s.act == "click" && item?.Kind == "dropdown" && item.Can.Contains("expand")) {   // some dropdowns ignore a click in their middle; opening them through Windows always works
                var u = await Task.Run(() => Reach.Press(item, "click")); if (u != null) { lock (Log) Log.Add("uia click " + item.Name + ": " + u); await Ui(() => Page.Clear()); await Settle(stop); return u; } }
            lock (Log) Log.Add("mouse " + s.act + " " + (item?.Name ?? ""));
            string r = await Task.Run(() => {
                if (box.HasValue && s.act != "key") { var p = Center(box.Value, item); if (item == null ? !Same(Native.TopAt(p), shot) : !Same(Native.TopAt(p), shot) && Native.Class(Native.TopAt(p)) != "Shell_TrayWnd") return "another window is covering it, so nothing was clicked"; Hands.Glide(p, Halt); if (Halt()) return ""; var c = Native.Cursor; if (Math.Abs(c.X - p.X) + Math.Abs(c.Y - p.Y) > 12) return "the person moved the mouse, so nothing was clicked"; }
                switch (s.act) { case "click": Hands.Click(false, false); break; case "doubleclick": Hands.Click(true, false); break; case "rightclick": Hands.Click(false, true); break; case "scroll_down": Hands.Wheel(true); break; case "scroll_up": Hands.Wheel(false); break;
                    case "type": if (box.HasValue && item?.Focused != true) { Hands.Click(false, false); Thread.Sleep(150); } for (int i = 0; i < 12 && !Eyes.CanType(out _); i++) Thread.Sleep(120); if (!Eyes.CanType(out bool pw)) return "the cursor is not in a text box, so nothing was typed. Click a text box first, or click the buttons"; if (pw) return "this is a password box, the person must type it"; if (Eyes.WouldErase()) return "some text is selected and typing would erase it, so nothing was typed"; Hands.Type(s.text, Halt); break; case "key": if (!Hands.Keys(s.text)) return "these keys are not known"; break; default: return "unknown step"; }
                return "done by you"; });
            stop.ThrowIfCancellationRequested(); await Ui(() => Page.Clear()); if (r.StartsWith("the person moved")) throw new BrainError("You moved the mouse, so I stopped."); await Settle(stop); return r;
        }
        static bool Same(IntPtr top, Shot s) { if (top == s.Window) return true; Native.GetWindowThreadProcessId(top, out uint a); Native.GetWindowThreadProcessId(s.Window, out uint b); return a == b || a == (uint)System.Diagnostics.Process.GetCurrentProcess().Id; }
        static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1);
        static Point Center(Rectangle b, Item i) => i != null && (i.Kind == "document" || i.Box.Height > 300) ? new Point(b.X + Math.Min(b.Width / 2, 200), b.Y + Math.Min(b.Height / 2, 90)) : new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
        async Task Settle(CancellationToken stop) { string a = ""; for (int i = 0; i < 7; i++) { await Task.Delay(i == 0 ? 450 : 260, stop); var b = await Task.Run(() => Eyes.Mark(Eyes.Look(false))); if (b == a) return; a = b; } }

        static readonly int[] Letters = Enumerable.Range(8, 247).Where(v => v != 16 && v != 17 && v != 18 && v != 91 && v != 92 && !(v >= 160 && v <= 165)).ToArray();
        static bool Down(int v) => (Native.GetAsyncKeyState(v) & 0x8000) != 0;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Native.POINT p);
        static bool OnUs(Point p) { Native.GetWindowThreadProcessId(WindowFromPoint(new Native.POINT { X = p.X, Y = p.Y }), out uint id); return id == System.Diagnostics.Process.GetCurrentProcess().Id; }
        /// <summary>Waits for the person. It only notices that a key was pressed, never which letters were typed.</summary>
        async Task<string> Wait(string act, string text, Rectangle? box, Shot shot, CancellationToken stop) {
            bool was = true; int typed = 0; DateTime quiet = DateTime.MaxValue, looked = DateTime.MinValue; string mark = null; var held = new HashSet<int>(); var want = act == "key" ? text.ToLower().Split('+').Select(x => x.Trim()).ToArray() : null; bool combo = false;
            while (true) {
                await Task.Delay(14, stop); if (next) { next = false; await Settle(stop); return "the person says it is done"; }
                bool now = Down(act == "rightclick" ? 2 : 1); if (now && !was) { var p = Native.Cursor; if (!OnUs(p)) {
                        if (act.Contains("click") && box.HasValue) { var b = box.Value; b.Inflate(10, 10); if (act == "doubleclick") await Task.Delay(350, stop); await Task.Delay(120, stop); await Ui(() => Page.Clear()); if (b.Contains(p)) { await Settle(stop); return "done"; } Status(T("other"), true); await Settle(stop); var hit = shot.Items.Where(i => i.Box.Contains(p)).OrderBy(i => i.Box.Width * i.Box.Height).FirstOrDefault(); return "NOT DONE. The person clicked " + (hit == null ? "somewhere else" : "\"" + hit.Name + "\"") + " by mistake. Undo that mistake first, then do this step"; } } }
                was = now;
                if (act == "type" || act == "secret") { foreach (var v in Letters) { bool d = Down(v); if (d && held.Add(v)) { typed++; quiet = DateTime.Now; } else if (!d) held.Remove(v); } if (typed >= (act == "secret" ? 3 : Math.Max(1, Math.Min(text.Length * 2 / 3, 12))) && (DateTime.Now - quiet).TotalMilliseconds > 1100) { await Ui(() => Page.Clear()); return "the person typed something"; } }
                if (act == "key") { if (want.All(w => Pressed(w))) combo = true; else if (combo) { await Ui(() => Page.Clear()); await Settle(stop); return "done"; } }
                if (act.StartsWith("scroll") && box == null && Math.Abs((Native.GetAsyncKeyState(34) & 1)) == 1) { await Settle(stop); return "done"; }
                if (act.StartsWith("scroll") && (DateTime.Now - looked).TotalMilliseconds > 700) { looked = DateTime.Now; var m = await Task.Run(() => Eyes.Mark(Eyes.Look(false))); if (mark == null) mark = m; else if (m != mark) { await Ui(() => Page.Clear()); await Settle(stop); return "done"; } }   // the wheel cannot be watched, but what it moves can
            }
        }
        static bool Pressed(string k) { switch (k) { case "ctrl": case "control": return Down(17); case "alt": return Down(18); case "shift": return Down(16); case "win": return Down(91) || Down(92); case "enter": return Down(13); case "tab": return Down(9); case "esc": return Down(27); case "space": return Down(32); case "backspace": return Down(8); case "delete": return Down(46); case "home": return Down(36); case "end": return Down(35); case "pageup": return Down(33); case "pagedown": return Down(34); case "left": return Down(37); case "up": return Down(38); case "right": return Down(39); case "down": return Down(40); } if (k.Length == 1) return Down(char.ToUpper(k[0])); if (k.StartsWith("f") && int.TryParse(k.Substring(1), out int f)) return Down(111 + f); return false; }

        /// <summary>Short commands that need no AI: show numbers, click 5, click Save, scroll down, open notepad.</summary>
        async Task<string> Simple(string g, bool teach, CancellationToken stop) {
            g = g.Trim().TrimEnd('.', '!'); Match m;
            if (Regex.IsMatch(g, "^(show )?numbers$", RegexOptions.IgnoreCase)) { var s = await Task.Run(() => Eyes.Look(false)); await Ui(() => Page.Numbers(s)); Status("Say or type: click 5", false); numbered = s; await Task.Delay(12000, stop); return "Say or type: click 5"; }
            if (teach) return null;
            if (Regex.IsMatch(g, "^scroll (down|up)$", RegexOptions.IgnoreCase)) { var s = await Task.Run(() => Eyes.Look(false)); Native.SetForegroundWindow(s.Window); Hands.Glide(new Point(s.Area.X + s.Area.Width / 2, s.Area.Y + s.Area.Height / 2), () => stop.IsCancellationRequested); Hands.Wheel(g.ToLower().EndsWith("down")); return T("done"); }
            if ((m = Regex.Match(g, "^open ([a-z0-9 .]{2,30})$", RegexOptions.IgnoreCase)).Success && m.Groups[1].Value.Split(' ').Length <= 3) { Hands.Keys("win"); await Task.Delay(700, stop); for (int k = 0; k < 12 && !Eyes.CanType(out _); k++) await Task.Delay(120, stop); if (!Eyes.CanType(out bool hid) || hid) throw new BrainError("The Start menu did not open, so nothing was typed."); Hands.Type(m.Groups[1].Value, () => stop.IsCancellationRequested); await Task.Delay(900, stop); Hands.Keys("enter"); return T("done"); }
            if ((m = Regex.Match(g, "^(click|press) (.{1,60})$", RegexOptions.IgnoreCase)).Success) {
                var w = m.Groups[2].Value.Trim(); Shot s; Item i;
                if (int.TryParse(w, out int id) && numbered != null) { s = numbered; i = s.Items.FirstOrDefault(x => x.Id == id); } else { s = await Task.Run(() => Eyes.Look(false)); i = s.Items.Where(x => x.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(x => x.Name.Length).FirstOrDefault(); }
                numbered = null; if (i == null) return null; await Perform(new Step { act = "click", say = i.Name }, i, i.Box, s, 0, false, stop); return T("done"); }
            return null;
        }
        Shot numbered;
    }
}
