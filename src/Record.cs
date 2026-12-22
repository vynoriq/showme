using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.Linq; using System.Text.RegularExpressions; using System.Threading; using System.Web.Script.Serialization; using System.Windows; using System.Windows.Automation; using System.Windows.Controls; using System.Windows.Media;
using Point = System.Drawing.Point;
namespace ShowMe {
    /// <summary>"Do it once, and their screen teaches it": watches the person's clicks and writes a small lesson file.
    /// Only names of buttons are kept. Never what was typed, never a picture, never a window title.</summary>
    public class Recorder {
        public readonly List<LessonStep> Steps = new List<LessonStep>(); public volatile bool On; public Action<int> Changed; Thread work;
        public void Start() { if (On) return; lock (Steps) Steps.Clear(); On = true; work = new Thread(Watch) { IsBackground = true }; work.SetApartmentState(ApartmentState.MTA); work.Start(); }
        public List<LessonStep> Stop() { On = false; work?.Join(2000); lock (Steps) return Steps.ToList(); }

        static bool Down(int v) => (Native.GetAsyncKeyState(v) & 0x8000) != 0;
        static readonly int[] Printable = new[] { 32 }.Concat(Enumerable.Range(48, 10)).Concat(Enumerable.Range(65, 26)).Concat(Enumerable.Range(96, 16)).Concat(Enumerable.Range(186, 7)).Concat(Enumerable.Range(219, 4)).ToArray();
        static uint Owner(IntPtr h) { Native.GetWindowThreadProcessId(h, out uint p); return p; }

        void Watch() {
            var me = (uint)Process.GetCurrentProcess().Id; var held = new HashSet<int>(new[] { 1, 2, 9, 13 }.Concat(Printable).Where(Down)); bool typing = false; DateTime clicked = DateTime.MinValue;
            bool Edge(int v) { if (!Down(v)) { held.Remove(v); return false; } return held.Add(v); }
            while (On) {
                Thread.Sleep(8);
                try {
                    foreach (var button in new[] { 1, 2 }) if (Edge(button)) {
                        var p = Native.Cursor; var top = Native.TopAt(p); if (Owner(top) == me) continue;
                        var s = At(p, top, button == 2 ? "rightclick" : "click"); typing = false;
                        lock (Steps) {
                            var last = Steps.LastOrDefault();
                            if (button == 1 && last != null && last.act == "click" && last.name == s.name && last.kind == s.kind && (DateTime.Now - clicked).TotalMilliseconds < 450) last.act = "doubleclick"; else Add(s);
                        }
                        clicked = DateTime.Now; Changed?.Invoke(Steps.Count);
                    }
                    if (Owner(Native.GetForegroundWindow()) == me) continue;
                    bool ctrl = Down(17), alt = Down(18);
                    foreach (var v in new[] { 13, 9 }) if (Edge(v) && !alt) { lock (Steps) Add(new LessonStep { act = "key", text = v == 13 ? "enter" : "tab" }); typing = false; Changed?.Invoke(Steps.Count); }
                    foreach (var v in Printable) if (Edge(v)) {
                        if (ctrl && !alt) { if (v >= 65 && v <= 90) { lock (Steps) Add(new LessonStep { act = "key", text = "ctrl+" + char.ToLower((char)v) }); typing = false; Changed?.Invoke(Steps.Count); } }
                        else if (!typing && !(alt && !ctrl)) { typing = true; lock (Steps) Add(Typing()); Changed?.Invoke(Steps.Count); }
                    }
                } catch { }
            }
        }
        void Add(LessonStep s) { if (Steps.Count < File_.Most) Steps.Add(s); }

        static LessonStep At(Point p, IntPtr top, string act) {
            var s = new LessonStep { act = act }; var win = Native.Box(top);
            if (win.Width > 0 && win.Height > 0) { s.rx = Math.Round((p.X - win.X) / (double)win.Width, 3); s.ry = Math.Round((p.Y - win.Y) / (double)win.Height, 3); }
            try { s.app = Process.GetProcessById((int)Owner(top)).ProcessName; } catch { }
            try {
                var e = AutomationElement.FromPoint(new System.Windows.Point(p.X, p.Y));
                for (int i = 0; i < 5 && e != null; i++, e = TreeWalker.ControlViewWalker.GetParent(e))
                    if (Eyes.Kinds.TryGetValue(e.Current.ControlType, out var kind)) { Describe(s, e, kind); break; }
            } catch { }
            return s;
        }
        static LessonStep Typing() {
            var s = new LessonStep { act = "type", kind = "textbox" };
            try { var e = AutomationElement.FocusedElement; if (Eyes.Kinds.TryGetValue(e.Current.ControlType, out var kind)) Describe(s, e, kind); s.app = Process.GetProcessById(e.Current.ProcessId).ProcessName; } catch { }
            return s;
        }
        static void Describe(LessonStep s, AutomationElement e, string kind) {
            s.kind = kind; var name = (e.Current.Name ?? "").Trim(); if (name == "") name = (e.Current.HelpText ?? "").Trim();
            // a box whose "name" is really its contents would put typed words in the file
            if ((kind == "textbox" || kind == "document") && !e.Current.IsPassword && e.TryGetCurrentPattern(ValuePattern.Pattern, out var v)) { var value = (((ValuePattern)v).Current.Value ?? "").Trim(); if (value != "" && (name == value || value.Length >= 8 && name.Contains(value) || name.Length >= 8 && value.Contains(name))) name = ""; }
            s.name = File_.Clean(name);
            var id = e.Current.AutomationId ?? ""; if (!Regex.IsMatch(id, @"^\d*$") && id.Length <= 60) s.auto = id;
        }

        // ---- finding a recorded thing on another screen
        /// <summary>Same id or same name first; if several fit, the one nearest the recorded place.</summary>
        public static Item Find(LessonStep s, Shot shot) {
            bool Is(Item i) => i.Kind == s.kind || s.kind == "" || s.kind == "textbox" && i.Kind == "document" || s.kind == "document" && i.Kind == "textbox";
            double Far(Item i) { var x = (i.Box.X + i.Box.Width / 2 - shot.Area.X) / (double)Math.Max(1, shot.Area.Width) - s.rx; var y = (i.Box.Y + i.Box.Height / 2 - shot.Area.Y) / (double)Math.Max(1, shot.Area.Height) - s.ry; return x * x + y * y; }
            bool Named(Item i) => s.name != "" && string.Equals(File_.Clean(i.Name), s.name, StringComparison.OrdinalIgnoreCase);
            var all = shot.Items.Where(Is).ToList();
            return (s.auto != "" ? all.Where(i => i.Auto == s.auto && (s.name == "" || Named(i))).OrderBy(Far).FirstOrDefault() : null)
                ?? all.Where(Named).OrderBy(Far).FirstOrDefault()
                ?? (s.auto != "" ? all.Where(i => i.Auto == s.auto).OrderBy(Far).FirstOrDefault() : null);
        }
    }

    /// <summary>The lesson file. It comes from another person, so it is read as data: known step types only, short texts, never "do it for me".</summary>
    public static class File_ {
        public const int Most = 60;
        public static string Clean(string s) { s = Regex.Replace(s ?? "", @"[\p{C}|]+", " ").Trim(); return s.Length > 70 ? s.Substring(0, 70) : s; }
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ShowMe");
        public static void Save(string path, string title, List<LessonStep> steps) {
            var list = steps.Select(s => new { act = s.act, kind = s.kind, name = s.name, auto = s.auto, text = s.act == "key" ? s.text : "", app = s.app, rx = s.rx, ry = s.ry }).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path, new JavaScriptSerializer().Serialize(new { showme = 1, title = new Dictionary<string, string> { ["en"] = Clean(title) }, steps = list }));
        }
        public static Lesson Load(string path) {
            if (new FileInfo(path).Length > 200000) throw new InvalidDataException("This file is too big for a lesson.");
            var l = new JavaScriptSerializer().Deserialize<Lesson>(File.ReadAllText(path));
            if (l?.steps == null || l.showme != 1 || l.steps.Count == 0 || l.steps.Count > Most) throw new InvalidDataException("This is not a ShowMe lesson.");
            if (!string.IsNullOrEmpty(l.video)) { Video.Check(l); return l; }   // made from a video: it keeps the text to type and the time of each step
            l.video = ""; l.goal = "";
            foreach (var s in l.steps) {
                s.act = s.act ?? ""; s.name = Clean(s.name); s.kind = Clean(s.kind); s.auto = Clean(s.auto); s.app = Clean(s.app); s.find = ""; s.orKey = ""; s.say = new Dictionary<string, string>();
                s.text = s.act == "key" ? (s.text ?? "") : "";
                if (!Regex.IsMatch(s.act, "^(click|doubleclick|rightclick|type|key)$") || s.act == "key" && !Regex.IsMatch(s.text, @"^(enter|tab|ctrl\+[a-z])$")) throw new InvalidDataException("The lesson has a step ShowMe does not know.");
            }
            return l;
        }
        /// <summary>The words for one step, in the language of the person who is learning.</summary>
        public static string Say(LessonStep s, string lang) {
            int n = Math.Max(0, Array.IndexOf(Words.Codes, lang)); var name = s.name == "" ? "" : "“" + s.name + "”";
            if (s.act == "key") return new[] { "Press these keys", "یہ بٹن کی بورڈ پر دبائیں", "कीबोर्ड पर ये बटन दबाएँ", "اضغط هذه المفاتيح" }[n];
            if (s.act == "type") return new[] { "Type your own text in " + (name == "" ? "this box" : name), (name == "" ? "اس خانے" : name) + " میں اپنا متن لکھیں", (name == "" ? "इस बॉक्स" : name) + " में अपना टेक्स्ट लिखें", "اكتب نصك في " + (name == "" ? "هذه الخانة" : name) }[n];
            var what = s.act == "doubleclick" ? new[] { "Double-click ", " پر دو بار کلک کریں", " पर दो बार क्लिक करें", "انقر مرتين على " }[n] : s.act == "rightclick" ? new[] { "Right-click ", " پر دائیں کلک کریں", " पर राइट क्लिक करें", "انقر بالزر الأيمن على " }[n] : new[] { "Click ", " دبائیں", " दबाएँ", "اضغط " }[n];
            if (name == "") name = new[] { "here", "یہاں", "यहाँ", "هنا" }[n];
            var line = n == 1 || n == 2 ? name + what : what + name;
            if (Brain.Danger.IsMatch(s.name) && s.kind != "menu") line += new[] { ". Check before you click", "۔ دبانے سے پہلے دیکھ لیں", "। दबाने से पहले देख लें", ". تحقق قبل الضغط" }[n];
            return line;
        }
        public static string Open(string app, string lang) => new[] { "Open " + app + ", I am waiting", app + " کھولیں، میں انتظار کر رہا ہوں", app + " खोलें, मैं इंतज़ार कर रहा हूँ", "افتح " + app + "، أنا أنتظر" }[Math.Max(0, Array.IndexOf(Words.Codes, lang))];
        public static string Line(LessonStep s, int n, string lang = "en") => s.t >= 0 || s.step != "" ? n + ". " + (s.t >= 0 ? "[" + Video.Time(s.t) + "]  " : "") + (Lesson.In(s.say, lang) is string w && w != "" ? w : s.step) + (s.act == "type" || s.act == "choose" ? "  “" + s.text + "”" : s.act == "key" ? "  (" + s.text + ")" : "") + (s.app == "" ? "" : "   · " + s.app) : n + ". " + (s.act == "key" ? "Press " + s.text : s.act == "type" ? "Type in " + (s.name == "" ? "a box" : "“" + s.name + "”") + " (the text is not saved)" : s.act + " " + (s.name == "" ? "(a place with no name)" : "“" + s.name + "” " + s.kind)) + (s.app == "" ? "" : "   · " + s.app);

        /// <summary>Shows every step before a file is made, or before a lesson that somebody sent is started.</summary>
        /// <summary>video: for a lesson from a video, each step gets a link that opens the video at its moment.</summary>
        public static Window Review(string head, string note, List<LessonStep> steps, bool pick, string title, string button, Action<string, List<LessonStep>> go, string video = "", string lang = "en") {
            var w = new Window { Title = "ShowMe", Width = 520, SizeToContent = SizeToContent.Height, MaxHeight = 640, WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true, Background = System.Windows.Media.Brushes.White, FontFamily = new System.Windows.Media.FontFamily("Segoe UI"), FontSize = 14.5, ResizeMode = ResizeMode.NoResize };
            var all = new StackPanel { Margin = new Thickness(18) };
            all.Children.Add(new TextBlock { Text = head, FontSize = 19, FontWeight = FontWeights.SemiBold });
            all.Children.Add(new TextBlock { Text = note, TextWrapping = TextWrapping.Wrap, Foreground = Overlay.Soft, Margin = new Thickness(0, 6, 0, 10) });
            var name = new TextBox { Text = title, Padding = new Thickness(6), Margin = new Thickness(0, 0, 0, 10), IsReadOnly = !pick }; all.Children.Add(name);
            var list = new StackPanel(); var boxes = new List<CheckBox>();
            for (int i = 0; i < steps.Count; i++) { var t = new TextBlock { Text = Line(steps[i], i + 1, lang), TextWrapping = TextWrapping.Wrap, MaxWidth = 430 };
                if (video != "") { t.Text = Regex.Replace(t.Text, @"^(\d+\. )\[[^\]]+\]  ", "$1"); if (Words.Rtl(lang)) t.FlowDirection = FlowDirection.RightToLeft; }   // the link below carries the time
                if (video != "" && steps[i].t >= 0) { var at = Video.Link(video, steps[i].t); var h = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("  ▶ " + Video.Time(steps[i].t))) { NavigateUri = new Uri(at), ToolTip = "Watch this moment in the video" }; h.RequestNavigate += (s, e) => { try { Process.Start(new ProcessStartInfo(at) { UseShellExecute = true }); } catch { } }; t.Inlines.Add(h); } if (pick) { var c = new CheckBox { Content = t, IsChecked = true, Margin = new Thickness(0, 3, 0, 3), Tag = steps[i] }; boxes.Add(c); list.Children.Add(c); } else { t.Margin = new Thickness(0, 3, 0, 3); list.Children.Add(t); } }
            all.Children.Add(new ScrollViewer { Content = list, MaxHeight = 340, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var ok = new Button { Content = button, Padding = new Thickness(18, 7, 18, 7), Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Background = Overlay.Marker, BorderThickness = new Thickness(0), FontWeight = FontWeights.SemiBold, IsDefault = true };
            ok.Click += (s, e) => { var kept = pick ? boxes.Where(c => c.IsChecked == true).Select(c => (LessonStep)c.Tag).ToList() : steps; w.Close(); if (kept.Count > 0) go(name.Text, kept); };
            all.Children.Add(ok); w.Content = all; return w;
        }
    }
}
