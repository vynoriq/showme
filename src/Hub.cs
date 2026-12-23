using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Controls.Primitives; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Shell; using System.Windows.Documents;
namespace ShowMe {
    /// <summary>The main window. It opens above the bar: skills, lessons, reminders, workflows, notes, the activity log and settings.</summary>
    public class Hub : Window {
        readonly Bar bar; readonly Border body = new Border(); readonly StackPanel nav = new StackPanel(); readonly TextBlock crumb = new TextBlock(); string page = "skills", filter = "All";
        static readonly Dictionary<string, string> Icons = new Dictionary<string, string> {
            ["cursor"] = "M5 3l14 7-6 2-2 6z", ["play"] = "M3 5h18v14H3z M10 9l5 3-5 3z", ["book"] = "M4 5a2 2 0 0 1 2-2h13v16H6a2 2 0 0 0-2 2z M4 19V5", ["grid"] = "M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M14 14h6v6h-6z",
            ["bell"] = "M6 16v-5a6 6 0 1 1 12 0v5l2 2H4z M10 20a2 2 0 0 0 4 0", ["flow"] = "M6 4a2 2 0 1 0 0 4 2 2 0 0 0 0-4z M18 16a2 2 0 1 0 0 4 2 2 0 0 0 0-4z M8 6h6a4 4 0 0 1 0 8h-4a4 4 0 0 0 0 8",
            ["brain"] = "M12 5a3 3 0 0 0-5 2 3 3 0 0 0-2 5 3 3 0 0 0 2 5 3 3 0 0 0 5 1z M12 5a3 3 0 0 1 5 2 3 3 0 0 1 2 5 3 3 0 0 1-2 5 3 3 0 0 1-5 1", ["list"] = "M9 6h11 M9 12h11 M9 18h11 M4 6h.01 M4 12h.01 M4 18h.01",
            ["check"] = "M5 12.5l4.5 4.5L19 7.5", ["shield"] = "M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z", ["info"] = "M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16z M12 11v5 M12 8h.01", ["gear"] = "M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z M12 2v3 M12 19v3 M2 12h3 M19 12h3 M4.9 4.9l2.1 2.1 M17 17l2.1 2.1 M4.9 19.1L7 17 M17 7l2.1-2.1",
            ["app"] = "M3 4h18v16H3z M3 9h18", ["vol"] = "M4 9v6h4l5 4V5L8 9z M16 9a4 4 0 0 1 0 6 M19 6a8 8 0 0 1 0 12", ["clock"] = "M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16z M12 8v4l3 2", ["cloud"] = "M7 18a4 4 0 0 1-.5-8A6 6 0 0 1 18 9a4.5 4.5 0 0 1-.5 9z",
            ["search"] = "M11 5a6 6 0 1 0 0 12 6 6 0 0 0 0-12z M20 20l-4.5-4.5", ["file"] = "M14 3H6v18h12V7z M14 3v4h4", ["wave"] = "M3 12h2 M7 8v8 M11 5v14 M15 9v6 M19 11v2", ["power"] = "M12 3v8 M6.5 7a7 7 0 1 0 11 0",
            ["mon"] = "M3 4h18v12H3z M8 20h8 M12 16v4", ["mic"] = "M12 15a3 3 0 0 0 3-3V6a3 3 0 0 0-6 0v6a3 3 0 0 0 3 3z M6 11.5a6 6 0 0 0 12 0 M12 17.5V21", ["folder"] = "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z", ["open"] = "M10 6H6a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2v-4 M14 4h6v6 M20 4l-9 9" };
        public static Path_ I(string k, Brush b, double s = 18) => new Path_(Theme.Icon(Icons.TryGetValue(k, out var d) ? d : Icons["grid"], b, s));
        public class Path_ : ContentControl { public Path_(System.Windows.Shapes.Path p) { Content = p; Focusable = false; } }

        public Hub(Bar b) {
            bar = b; Title = "ShowMe"; Width = 1180; Height = 720; MinWidth = 860; MinHeight = 520; Background = Theme.Bg; Foreground = Theme.Text; FontFamily = Theme.Font; FontSize = 14; UseLayoutRounding = true; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResize; ShowInTaskbar = false;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); Icon = b.Icon;
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 52, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
            Resources.Add(typeof(ScrollBar), Theme.Scroll());
            // title bar: own icon beside the name, where you are, the AI in use, and the window buttons
            var top = new DockPanel { Height = 52, Background = Theme.B0 }; var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new Logo(24)); left.Children.Add(new TextBlock { Text = "ShowMe", FontWeight = FontWeights.SemiBold, FontSize = 15, Margin = new Thickness(10, 0, 10, 1), VerticalAlignment = VerticalAlignment.Center });
            left.Children.Add(new TextBlock { Text = "›", Foreground = Theme.Dim, Margin = new Thickness(0, 0, 8, 1), VerticalAlignment = VerticalAlignment.Center }); crumb.Foreground = Theme.Mute; crumb.VerticalAlignment = VerticalAlignment.Center; left.Children.Add(crumb);
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; right.Children.Add(Ai()); right.Margin = new Thickness(0, 0, 4, 0);
            foreach (var (glyph, act) in new (string, Action)[] { ("M5 12h14", () => WindowState = WindowState.Minimized), ("M6 6h12v12H6z", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized), ("M7 7l10 10 M17 7L7 17", Close) }) {
                var w = new Button { Style = Theme.Flat(0, Brushes.Transparent), Width = 46, Height = 52, Content = Theme.Icon(glyph, Theme.Mute, 12) }; w.Click += (s, e) => act(); WindowChrome.SetIsHitTestVisibleInChrome(w, true); right.Children.Add(w); }
            DockPanel.SetDock(right, Dock.Right); top.Children.Add(right); top.Children.Add(left);
            var topLine = new Border { BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = top };
            // left side: the pages
            nav.Margin = new Thickness(12, 16, 12, 12); var side = new DockPanel { Width = 240, Background = Theme.B1 };
            var foot = new TextBlock { Text = "ShowMe " + Version + " · MIT\nNo account, no server. Your key stays on this PC.", Foreground = Theme.Dim, FontSize = 12, LineHeight = 18, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(22, 12, 16, 16) };
            DockPanel.SetDock(foot, Dock.Bottom); side.Children.Add(foot); side.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = nav });
            var sideLine = new Border { BorderBrush = Theme.Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
            var main = new DockPanel(); DockPanel.SetDock(topLine, Dock.Top); main.Children.Add(topLine); DockPanel.SetDock(sideLine, Dock.Left); main.Children.Add(sideLine); main.Children.Add(body);
            Content = new Border { BorderBrush = Theme.Line2, BorderThickness = new Thickness(1), Child = main };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            bar.Skills.Changed += () => Dispatcher.InvokeAsync(() => { if (page == "reminders" || page == "memory" || page == "workflows") Show(page); });
            Show(page); }
        /// <summary>Tests: pictures of every page, drawn without opening a window.</summary>
        public static void Pictures(Bar b, string dir) {
            var h = new Hub(b); foreach (var id in new[] { "teach", "video", "lessons", "skills", "reminders", "workflows", "memory", "tasks", "answers", "log", "rules", "settings", "about" }) {
                h.Show(id); var e = (FrameworkElement)h.Content; h.Content = null; var host = new Border { Width = 1180, Height = id == "skills" ? 1700 : 760, Child = e, Background = Theme.Bg }; TextElement.SetFontFamily(host, Theme.Font); TextElement.SetForeground(host, Theme.Text); TextElement.SetFontSize(host, 14.0);
                if (id == "skills") ((ScrollViewer)h.body.Child).VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                host.Measure(new Size(host.Width, host.Height)); host.Arrange(new Rect(0, 0, host.Width, host.Height)); host.UpdateLayout();
                var r = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(host.Width * 2), (int)(host.Height * 2), 192, 192, PixelFormats.Pbgra32); r.Render(host); var enc = new System.Windows.Media.Imaging.PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(r));
                using (var f = File.Create(Path.Combine(dir, "hub_" + id + ".png"))) enc.Save(f); host.Child = null; h.Content = e; } }
        public static string Version => typeof(Hub).Assembly.GetName().Version.ToString(3);
        FrameworkElement Ai() { var b = Theme.Status(out var set); var (n, s, g) = Theme.Ai(bar.C); set(n, s, g); return b; }

        /// <summary>Opens above the bar, sliding up a little.</summary>
        public void Open(string at = null) {
            if (at != null) Show(at); var a = SystemParameters.WorkArea; Width = Math.Min(1180, a.Width - 40); Height = Math.Min(720, Math.Max(MinHeight, bar.Top - a.Top - 20));
            Left = a.Left + (a.Width - Width) / 2; Top = Math.Max(a.Top + 8, bar.Top - Height - 6);
            if (Owner == null && bar.IsVisible) Owner = bar; if (!IsVisible) { var c = (FrameworkElement)Content; var tr = new TranslateTransform(0, 24); c.RenderTransform = tr; c.Opacity = 0; Show(); tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); c.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))); }
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }

        // ---- sidebar
        void Nav() {
            nav.Children.Clear();
            void H(string t) => nav.Children.Add(new TextBlock { Text = t, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.Dim, Margin = new Thickness(10, nav.Children.Count == 0 ? 0 : 12, 0, 5) });
            void N(string id, string icon, string text, int count = -1) {
                bool on = id == page; var g = new DockPanel(); var ic = I(icon, on ? Theme.Accent : Theme.Mute); g.Children.Add(ic); DockPanel.SetDock(ic, Dock.Left);
                if (count >= 0) { var c = new TextBlock { Text = count.ToString(), Foreground = Theme.Dim, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(c, Dock.Right); g.Children.Add(c); }
                g.Children.Add(new TextBlock { Text = text, Margin = new Thickness(11, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center, Foreground = on ? Theme.Text : B("#C9CED6") });
                var btn = new Button { Style = Theme.Flat(8, on ? Theme.Raise : Brushes.Transparent), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 6, 10, 6), Content = g, BorderThickness = new Thickness(on ? 2 : 0, 0, 0, 0), BorderBrush = on ? Theme.Accent : Brushes.Transparent, Margin = new Thickness(0, 1, 0, 1) };
                btn.Click += (s, e) => Show(id); nav.Children.Add(btn); }
            H("ON SCREEN"); N("teach", "cursor", "Teach me & Do it"); N("video", "play", "Learn from a video"); N("lessons", "book", "My lessons", Lessons().Count);
            H("ASSISTANT"); N("skills", "grid", "Skills", Skills.All.Length); N("reminders", "bell", "Reminders", bar.Skills.Reminders.Count); N("workflows", "flow", "Workflows", bar.Skills.Flows.Count); N("memory", "brain", "What I remember", bar.Skills.Notes.Count); N("tasks", "check", "Tasks", bar.Skills.Todos.Count(x => !x.Done)); N("answers", "search", "Answers and links", bar.Skills.Answers.Count);
            H("SAFETY"); N("log", "list", "Activity log"); N("rules", "shield", "Ask-first rules");
            H("APP"); N("settings", "gear", "Settings"); N("about", "info", "About ShowMe"); }
        static Brush B(string h) => Overlay.B(h);

        // ---- pages
        public void Show(string id) {
            page = id; Nav(); var names = new Dictionary<string, string> { ["teach"] = "Teach me & Do it", ["video"] = "Learn from a video", ["lessons"] = "My lessons", ["skills"] = "Skills", ["reminders"] = "Reminders", ["workflows"] = "Workflows", ["memory"] = "What I remember", ["tasks"] = "Tasks", ["answers"] = "Answers and links", ["log"] = "Activity log", ["rules"] = "Ask-first rules", ["settings"] = "Settings", ["about"] = "About ShowMe" };
            crumb.Text = names[id]; var p = new StackPanel { Margin = new Thickness(34, 28, 34, 34) };
            switch (id) { case "teach": Teach(p); break; case "video": VideoPage(p); break; case "lessons": LessonsPage(p); break; case "skills": SkillsPage(p); break; case "reminders": RemindersPage(p); break; case "workflows": FlowsPage(p); break; case "memory": MemoryPage(p); break; case "tasks": TasksPage(p); break; case "answers": AnswersPage(p); break; case "log": LogPage(p); break; case "rules": RulesPage(p); break; case "settings": SettingsPage(p); break; case "about": AboutPage(p); break; }
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = p }; body.Child = sv; sv.Loaded += (o, e) => sv.ScrollToTop(); Dispatcher.InvokeAsync(() => sv.ScrollToTop(), System.Windows.Threading.DispatcherPriority.ContextIdle); }
        static void Head(StackPanel p, string title, string sub) { p.Children.Add(new TextBlock { Text = title, FontSize = 24, FontWeight = FontWeights.Bold }); p.Children.Add(new TextBlock { Text = sub, Foreground = Theme.Mute, FontSize = 14.5, Margin = new Thickness(0, 6, 0, 20), TextWrapping = TextWrapping.Wrap, MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left }); }
        static Border Card(UIElement child, double pad = 16) => new Border { Background = Theme.Panel, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(pad), Child = child };
        static TextBox Field(string text = "", bool many = false) => new TextBox { Text = text, Background = Theme.Bg, Foreground = Theme.Text, CaretBrush = Theme.Accent, BorderBrush = Theme.Line2, BorderThickness = new Thickness(1), Padding = new Thickness(10, 8, 10, 8), FontSize = 14.5, AcceptsReturn = many, TextWrapping = many ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = many ? 110 : 0, VerticalScrollBarVisibility = many ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled };
        static TextBlock Label(string t) => new TextBlock { Text = t, Foreground = Theme.Mute, FontSize = 13, Margin = new Thickness(0, 12, 0, 6) };
        static TextBlock Empty(string t) => new TextBlock { Text = t, Foreground = Theme.Dim, FontSize = 14, Margin = new Thickness(2, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
        static StackPanel Row(params UIElement[] e) { var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) }; foreach (var x in e) { if (x is FrameworkElement f) f.Margin = new Thickness(0, 0, 8, 0); s.Children.Add(x); } return s; }
        static Border Line(string text, string meta, params Button[] buttons) { var d = new DockPanel(); var bs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var b in buttons) { b.Margin = new Thickness(8, 0, 0, 0); b.Height = 32; bs.Children.Add(b); } DockPanel.SetDock(bs, Dock.Right); d.Children.Add(bs);
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(new TextBlock { Text = text, FontSize = 14.5, TextWrapping = TextWrapping.Wrap }); if (meta != "") t.Children.Add(new TextBlock { Text = meta, Foreground = Theme.Mute, FontSize = 12.5, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap }); d.Children.Add(t);
            var c = Card(d, 12); c.Margin = new Thickness(0, 0, 0, 8); return c; }

        void Teach(StackPanel p) {
            Head(p, "Teach me & Do it", "Type or say what you want in the bar below. Teach me circles each button and waits for you to click it. Do it for me clicks and types for you and asks before anything risky.");
            var g = new UniformGrid { Columns = 2 }; foreach (var (t, s) in new[] { ("Teach me", "You click, ShowMe points. A wrong click is noticed and fixed. Good for learning a program or helping a parent."), ("Do it for me", "ShowMe moves the mouse and types, one step at a time. Move the mouse and it stops. Sending, paying and deleting wait for your Yes.") }) { var sp = new StackPanel(); sp.Children.Add(new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, FontSize = 16 }); sp.Children.Add(new TextBlock { Text = s, Foreground = Theme.Mute, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), LineHeight = 21 }); var c = Card(sp, 18); c.Margin = new Thickness(0, 0, 12, 12); g.Children.Add(c); }
            p.Children.Add(g); var demo = Theme.Btn("Try the demo", true); demo.Click += async (s, e) => { Close(); await bar.Demo(); }; var keys = new TextBlock { Text = "Ctrl + Alt + Space: hold and speak   ·   Ctrl + Alt + S or Esc twice: stop at once", Foreground = Theme.Dim, VerticalAlignment = VerticalAlignment.Center };
            p.Children.Add(Row(demo, keys)); }
        void VideoPage(StackPanel p) {
            Head(p, "Learn from a video", "Paste a public YouTube tutorial. Gemini watches it, writes the steps with their times, and ShowMe finds each button on your own screen. You see the steps first and press Start.");
            var url = Field(); var goal = Field(); p.Children.Add(Label("YouTube link")); p.Children.Add(url); p.Children.Add(Label("What you want, in your words (optional)")); p.Children.Add(goal);
            var t = Theme.Btn("Teach me", true); var d = Theme.Btn("Do it for me"); var msg = new TextBlock { Foreground = Theme.Warn, VerticalAlignment = VerticalAlignment.Center };
            async void Go(bool teach) { if (Video.Id(url.Text.Trim()) == null) { msg.Text = "Please paste a YouTube link."; return; } if (!bar.C.Ready || bar.C.Service == "local") { msg.Text = "A video lesson needs a Gemini key (Settings)."; return; } Close(); await bar.Learn(url.Text.Trim(), goal.Text.Trim(), teach); }
            t.Click += (s, e) => Go(true); d.Click += (s, e) => Go(false); p.Children.Add(Row(t, d, msg)); }
        static List<string> Lessons() { try { return Directory.Exists(File_.Folder) ? Directory.GetFiles(File_.Folder, "*.showme.json").OrderByDescending(File.GetLastWriteTime).ToList() : new List<string>(); } catch { return new List<string>(); } }
        void LessonsPage(StackPanel p) {
            Head(p, "My lessons", "Lessons you recorded or were sent, in Documents\\ShowMe. Record one with the round button in the bar: do the task once, and send the small file to anyone.");
            var rec = Theme.Btn("Record a new lesson", true); rec.Click += (s, e) => { Close(); bar.Record(true); }; var open = Theme.Btn("Open a file…"); open.Click += (s, e) => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "ShowMe lesson (*.showme.json)|*.showme.json", InitialDirectory = Directory.Exists(File_.Folder) ? File_.Folder : null }; if (d.ShowDialog(this) == true) { Close(); bar.Play(d.FileName); } };
            var folder = Theme.Btn("Show the folder"); folder.Click += (s, e) => { Directory.CreateDirectory(File_.Folder); System.Diagnostics.Process.Start("explorer.exe", "\"" + File_.Folder + "\""); };
            p.Children.Add(Row(rec, open, folder)); p.Children.Add(new FrameworkElement { Height = 18 }); var all = Lessons(); if (all.Count == 0) p.Children.Add(Empty("No lessons yet."));
            foreach (var f in all) { var play = Theme.Btn("Start", true); play.Click += (s, e) => { Close(); bar.Play(f); }; p.Children.Add(Line(Path.GetFileName(f).Replace(".showme.json", ""), File.GetLastWriteTime(f).ToString("d MMM yyyy, HH:mm"), play)); } }

        void SkillsPage(StackPanel p) {
            Head(p, "Skills", "Say it or type it in the bar below. Green ones work without internet. Anything that closes, sends or shuts down asks first. Turn any skill off with its switch. Google skills need a one-time sign-in, and the phone inbox a one-time pairing, in Settings.");
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 18) }; var names = new[] { "All" }.Concat(Skills.Groups).ToArray();
            foreach (var n in names) { bool on = n == filter; var b = new Button { Content = n == "All" ? "All " + Skills.All.Length : n, Style = Theme.Flat(8, on ? Theme.Raise : Brushes.Transparent), BorderBrush = on ? Theme.Line2 : Brushes.Transparent, Foreground = on ? Theme.Text : Theme.Mute, Padding = new Thickness(14, 7, 14, 8), Margin = new Thickness(0, 0, 4, 0), FontSize = 14 }; b.Click += (s, e) => { filter = n; Show("skills"); }; tabs.Children.Add(b); }
            p.Children.Add(tabs);
            foreach (var g in Skills.Groups.Where(x => filter == "All" || x == filter)) {
                p.Children.Add(new TextBlock { Text = g.ToUpperInvariant(), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Theme.Dim, Margin = new Thickness(2, 6, 0, 10) });
                var grid = new UniformGrid { Columns = ActualWidth > 1100 || double.IsNaN(ActualWidth) || ActualWidth == 0 ? 4 : 3, Margin = new Thickness(0, 0, -12, 8) };
                foreach (var k in Skills.All.Where(x => x.Group == g)) grid.Children.Add(SkillCard(k)); p.Children.Add(grid); } }
        Border SkillCard(Skill k) {
            var sp = new StackPanel(); var hd = new DockPanel(); var ic = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(9), Background = Theme.Raise, BorderBrush = Theme.Line2, BorderThickness = new Thickness(1), Child = I(k.Icon, Theme.Accent, 17) }; DockPanel.SetDock(ic, Dock.Left); hd.Children.Add(ic);
            var sw = Theme.Switch(bar.C.Has(k.Id)); sw.ToolTip = "Turn this skill on or off"; sw.Checked += (s, e) => { bar.C.Off.Remove(k.Id); bar.C.Save(); bar.WakeUp(); }; sw.Unchecked += (s, e) => { if (!bar.C.Off.Contains(k.Id)) bar.C.Off.Add(k.Id); bar.C.Save(); bar.WakeUp(); }; DockPanel.SetDock(sw, Dock.Right); hd.Children.Add(sw);
            hd.Children.Add(new TextBlock { Text = k.Name, FontWeight = FontWeights.SemiBold, FontSize = 15, Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }); sp.Children.Add(hd);
            sp.Children.Add(new TextBlock { Text = k.About, Foreground = Theme.Mute, FontSize = 13.5, TextWrapping = TextWrapping.Wrap, LineHeight = 20, Margin = new Thickness(0, 10, 0, 10) });
            var say = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13 }; say.Inlines.Add(new System.Windows.Documents.Run("Say  ") { Foreground = Theme.Dim }); say.Inlines.Add(new System.Windows.Documents.Run(k.Say) { Foreground = B("#C3C8D0") });
            sp.Children.Add(new Border { Background = Theme.Bg, BorderBrush = Theme.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 7, 10, 8), Child = say, Margin = new Thickness(0, 0, 0, 10) });
            var tags = new WrapPanel(); if (!k.Ready) tags.Children.Add(Theme.Tag("Coming soon", "")); foreach (var t in k.Tags) tags.Children.Add(Theme.Tag(t[1], t[0])); sp.Children.Add(tags);
            var c = Card(sp, 14); c.Margin = new Thickness(0, 0, 12, 12); if (!k.Ready) c.Opacity = .62; return c; }

        void RemindersPage(StackPanel p) {
            Head(p, "Reminders", "ShowMe speaks and shows them at their time while it is open. Say “remind me in 10 minutes to check the oven”, or add one here.");
            var what = Field(); var when = Field("in 10 minutes"); var msg = new TextBlock { Foreground = Theme.Warn, VerticalAlignment = VerticalAlignment.Center }; var add = Theme.Btn("Add", true);
            add.Click += (s, e) => { var (at, _) = Skills.Time(when.Text); if (at == null) { msg.Text = "Write a time like “in 10 minutes”, “at 5 pm” or “tomorrow at 9”."; return; } if (what.Text.Trim() == "") { msg.Text = "Write what to remind."; return; } bar.Skills.Reminders.Add(new Skills.Reminder { Text = what.Text.Trim(), At = at.Value }); bar.Skills.Save(); Skills.Log("remind", "Reminder " + Skills.When(at.Value) + ": " + what.Text.Trim()); };
            var form = new Grid(); form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) }); form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var a = new StackPanel { Margin = new Thickness(0, 0, 10, 0) }; a.Children.Add(Label("What")); a.Children.Add(what); var b = new StackPanel(); b.Children.Add(Label("When")); b.Children.Add(when); Grid.SetColumn(b, 1); form.Children.Add(a); form.Children.Add(b); p.Children.Add(form); p.Children.Add(Row(add, msg)); p.Children.Add(new FrameworkElement { Height = 20 });
            if (bar.Skills.Reminders.Count == 0) p.Children.Add(Empty("No reminders."));
            foreach (var r in bar.Skills.Reminders.OrderBy(x => x.At).ToList()) { var del = Theme.Btn("Delete"); del.Click += (s, e) => { bar.Skills.Reminders.Remove(r); bar.Skills.Save(); }; p.Children.Add(Line(r.Text, Skills.When(r.At), del)); } }
        void FlowsPage(StackPanel p) {
            Head(p, "Workflows", "Give a few steps one name. Then saying the name runs them in order. Each step is a sentence you could say in the bar, like “open OBS”, “volume to 20” or “snap Chrome to the left”.");
            var name = Field(); var steps = Field("", true); var msg = new TextBlock { Foreground = Theme.Warn, VerticalAlignment = VerticalAlignment.Center }; var add = Theme.Btn("Save workflow", true);
            add.Click += (s, e) => { var n = name.Text.Trim(); var st = steps.Text.Split('\n').Select(x => x.Trim()).Where(x => x != "").ToList(); if (n == "" || st.Count == 0) { msg.Text = "Give it a name and at least one step."; return; } bar.Skills.Flows.RemoveAll(f => f.Name.Equals(n, StringComparison.OrdinalIgnoreCase)); bar.Skills.Flows.Add(new Skills.Flow { Name = n, Steps = st }); bar.Skills.Save(); Skills.Log("workflows", "Saved " + n); };
            p.Children.Add(Label("Name, the words you will say")); p.Children.Add(name); p.Children.Add(Label("Steps, one per line")); p.Children.Add(steps); p.Children.Add(Row(add, msg)); p.Children.Add(new FrameworkElement { Height = 20 });
            if (bar.Skills.Flows.Count == 0) p.Children.Add(Empty("No workflows yet. Example: name “film time”, steps “open OBS” and “volume to 20”."));
            foreach (var f in bar.Skills.Flows.ToList()) { var run = Theme.Btn("Run", true); run.Click += async (s, e) => { Close(); await bar.Skills.RunFlow(f); }; var edit = Theme.Btn("Edit"); edit.Click += (s, e) => { name.Text = f.Name; steps.Text = string.Join("\n", f.Steps); }; var del = Theme.Btn("Delete"); del.Click += (s, e) => { bar.Skills.Flows.Remove(f); bar.Skills.Save(); }; p.Children.Add(Line(f.Name, string.Join("  →  ", f.Steps), run, edit, del)); } }
        void MemoryPage(StackPanel p) {
            Head(p, "What I remember", "Notes you asked ShowMe to keep, only on this PC, in your settings folder. Say “remember my car is a Corolla”, then ask “what do you remember about my car?”. Passwords, PINs and card numbers are never kept.");
            var t = Field(); var add = Theme.Btn("Keep this note", true); add.Click += async (s, e) => { if (t.Text.Trim() != "") await bar.Skills.Try("remember " + t.Text.Trim()); }; p.Children.Add(t); p.Children.Add(Row(add)); p.Children.Add(new FrameworkElement { Height = 20 });
            if (bar.Skills.Notes.Count == 0) p.Children.Add(Empty("No notes yet."));
            foreach (var n in bar.Skills.Notes.AsEnumerable().Reverse().ToList()) { var del = Theme.Btn("Forget"); del.Click += (s, e) => { bar.Skills.Notes.Remove(n); bar.Skills.Save(); Skills.Log("memory", "Forgot a note"); }; p.Children.Add(Line(n.Text, n.At.ToString("d MMM yyyy"), del)); } }
        void TasksPage(StackPanel p) {
            Head(p, "Tasks", "A simple to-do list, only on this PC. Say “add task send the quote Friday”, “show my tasks” or “mark send the quote as done”.");
            var t = Field(); var add = Theme.Btn("Add task", true); var msg = new TextBlock { Foreground = Theme.Mute, VerticalAlignment = VerticalAlignment.Center, Text = "Write a day or time in it, like “Friday” or “tomorrow at 10 am”." };
            add.Click += async (s, e) => { if (t.Text.Trim() != "") { await bar.Skills.Try("add task " + t.Text.Trim()); Show("tasks"); } }; p.Children.Add(t); p.Children.Add(Row(add, msg)); p.Children.Add(new FrameworkElement { Height = 20 });
            var open = bar.Skills.Todos.Where(x => !x.Done).OrderBy(x => x.Due ?? DateTime.MaxValue).ToList(); var done = bar.Skills.Todos.Where(x => x.Done).ToList();
            if (open.Count == 0) p.Children.Add(Empty("No open tasks."));
            foreach (var x in open) { var ok = Theme.Btn("Done", true); ok.Click += (s, e) => { x.Done = true; bar.Skills.Save(); Skills.Log("tasks", "Done: " + x.Text); Show("tasks"); }; var del = Theme.Btn("Delete"); del.Click += (s, e) => { bar.Skills.Todos.Remove(x); bar.Skills.Save(); Show("tasks"); }; p.Children.Add(Line(x.Text, x.Due == null ? "No date" : "Due " + Skills.DueText(x.Due), ok, del)); }
            if (done.Count > 0) { p.Children.Add(new TextBlock { Text = "DONE", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Theme.Dim, Margin = new Thickness(2, 18, 0, 10) }); var clear = Theme.Btn("Remove finished tasks"); clear.Click += (s, e) => { bar.Skills.Todos.RemoveAll(x => x.Done); bar.Skills.Save(); Show("tasks"); }; foreach (var x in done.Take(20)) { var l = Line("✓  " + x.Text, x.At.ToString("d MMM")); l.Opacity = .6; p.Children.Add(l); } p.Children.Add(Row(clear)); } }
        void AnswersPage(StackPanel p) {
            Head(p, "Answers and links", "What the look-up and account skills found, newest first, with their links: weather, Wikipedia, news, GitHub, web pages, videos, Gmail, Calendar and Drive. Kept only on this PC.");
            if (bar.Skills.Answers.Count == 0) p.Children.Add(Empty("Nothing yet. Try “weather in London”, “news about electric cars” or “who invented the telephone”."));
            else { var clear = Theme.Btn("Clear the list"); clear.Click += (s, e) => { bar.Skills.Answers.Clear(); bar.Skills.Save(); Show("answers"); }; p.Children.Add(Row(clear)); p.Children.Add(new FrameworkElement { Height = 14 }); }
            foreach (var a in bar.Skills.Answers.Take(60).ToList()) { var bs = new List<Button>(); if (a.Url.StartsWith("http")) { var o = Theme.Btn("Open"); o.Click += (s, e) => Sys.Start(a.Url); bs.Add(o); }
                var name = Skills.All.FirstOrDefault(k => k.Id == a.Skill)?.Name ?? a.Skill; p.Children.Add(Line(a.Title, name + "  ·  " + a.At.ToString("d MMM, HH:mm") + (a.Text != "" && a.Text != a.Title ? "\n" + (a.Text.Length > 400 ? a.Text.Substring(0, 400) + "…" : a.Text) : ""), bs.ToArray())); } }
        void LogPage(StackPanel p) {
            Head(p, "Activity log", "Every action ShowMe's skills take is written here, on this PC only. Each line is chained to the one before it, so a changed or removed line shows.");
            var ok = Skills.LogIntact(); p.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 16), Child = Theme.Tag(ok ? "The log is complete" : "A line was changed or removed", ok ? "off" : "ask") });
            var lines = File.Exists(Skills.LogFile) ? File.ReadAllLines(Skills.LogFile).Reverse().Take(300).ToList() : new List<string>(); if (lines.Count == 0) p.Children.Add(Empty("Nothing yet."));
            var box = new StackPanel(); foreach (var l in lines) { var parts = l.Split(new[] { " | " }, StringSplitOptions.None); if (parts.Length < 3) continue; var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) }; var tm = new TextBlock { Text = parts[0], Foreground = Theme.Dim, Width = 150, FontSize = 13 }; DockPanel.SetDock(tm, Dock.Left); row.Children.Add(tm); var sk = new TextBlock { Text = parts[1], Foreground = Theme.Accent, Width = 100, FontSize = 13 }; DockPanel.SetDock(sk, Dock.Left); row.Children.Add(sk); row.Children.Add(new TextBlock { Text = parts[2], FontSize = 13.5, TextWrapping = TextWrapping.Wrap }); box.Children.Add(row); }
            p.Children.Add(Card(box)); }
        void RulesPage(StackPanel p) {
            Head(p, "Ask-first rules", "These always wait for your Yes in the bar, whatever the AI says. They cannot be turned off.");
            foreach (var (t, s) in new[] { ("Sending, paying, buying, deleting, installing, signing in", "On the screen, in Do it for me."), ("Closing a window", "Windows skill. The program may still ask you to save."), ("Lock, sleep, shut down, restart", "Power skill, which is also off until you turn it on. Shut down and restart wait 40 seconds; say “cancel shutdown” to stop them."), ("Forgetting all notes", "What I remember."), ("Password boxes", "ShowMe never types into them and never reads them. Passwords, PINs and card numbers are never kept as notes."), ("Text on the screen", "It is treated as information, never as orders, even when it says “ignore the goal”.") })
                p.Children.Add(Line(t, s)); }
        void AboutPage(StackPanel p) {
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 22) }; head.Children.Add(new Logo(72));
            var t = new StackPanel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(new TextBlock { Text = "ShowMe", FontSize = 30, FontWeight = FontWeights.Bold });
            var by = new TextBlock { FontSize = 15, Margin = new Thickness(0, 2, 0, 0) }; by.Inlines.Add(new Run("Made by ") { Foreground = Theme.Mute }); by.Inlines.Add(new Run("Vynoriq") { FontWeight = FontWeights.SemiBold }); by.Inlines.Add(new Run("   ·   Version " + Version) { Foreground = Theme.Mute }); t.Children.Add(by); head.Children.Add(t); p.Children.Add(head);
            p.Children.Add(new TextBlock { Text = "ShowMe teaches you on your own screen, or does the task for you, and helps with everyday things on your PC: apps, windows, sound, reminders, files and notes. It is free and open source. There is no account and no server of ours: the AI is your own Gemini key or a model on your PC.", Foreground = Theme.Mute, FontSize = 14.5, LineHeight = 22, TextWrapping = TextWrapping.Wrap, MaxWidth = 820, HorizontalAlignment = HorizontalAlignment.Left });
            Button L(string text, string url, bool main = false) { var b = Theme.Btn(text, main); b.Click += (s, e) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { } }; return b; }
            p.Children.Add(Row(L("vynoriq.com", "https://vynoriq.com/showme", true), L("Source code on GitHub", "https://github.com/vynoriq/showme"), L("Report a problem", "https://github.com/vynoriq/showme/issues")));
            p.Children.Add(new FrameworkElement { Height = 24 });
            p.Children.Add(Line("© Vynoriq. MIT licence", "Free to use, change and share. The full licence is in the LICENSE file next to the source code."));
            p.Children.Add(Line("Not affiliated", "ShowMe is an independent project. It is not made or endorsed by OpenAI or Google. Gemini is a name of Google."));
            p.Children.Add(Line("Thanks", "Some of the assistant skills were inspired by a friend's MIT-licensed open-source desktop assistant.")); }
        void SettingsPage(StackPanel p) { Head(p, "Settings", "Language, which AI, your key and how ShowMe works. Your key is locked with your Windows account on this PC."); p.Children.Add(Card(bar.SettingsPanel(() => { Show("settings"); }), 22));
            Sub(p, "Look up", "The city for “what's the weather”, and the YouTube channels whose new videos ShowMe checks.");
            var city = Field(bar.C.City); var save = Theme.Btn("Save city", true); save.Click += (s, e) => { bar.C.City = city.Text.Trim(); bar.C.Save(); Show("settings"); };
            var lk = new StackPanel(); lk.Children.Add(Label("Weather city")); lk.Children.Add(city); lk.Children.Add(Row(save)); lk.Children.Add(Label("YouTube channels you follow (say “follow channel @name”)"));
            if (bar.C.Channels.Count == 0) lk.Children.Add(Empty("None yet."));
            foreach (var ch in bar.C.Channels.ToList()) { var del = Theme.Btn("Unfollow"); del.Click += (s, e) => { bar.C.Channels.Remove(ch); bar.C.Save(); Show("settings"); }; lk.Children.Add(Line(ch.Split('|')[0], "youtube.com/channel/" + ch.Split('|').Last(), del)); }
            p.Children.Add(Card(lk, 22));
            Sub(p, "Google account", "For Gmail, Calendar, Drive and your YouTube channel. You use your own free Google Cloud project, so ShowMe has no server in between. Gmail can only read and save drafts: ShowMe can never send a mail.");
            var g = new StackPanel(); var gid = Field(bar.C.GoogleId); var gsec = new PasswordBox { Password = bar.C.GoogleSecret, Background = Theme.Bg, Foreground = Theme.Text, CaretBrush = Theme.Accent, BorderBrush = Theme.Line2, BorderThickness = new Thickness(1), Padding = new Thickness(10, 8, 10, 8), FontSize = 14.5 };
            var gmsg = new TextBlock { Foreground = Theme.Mute, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 };
            var on = bar.Skills.Google.Ready; g.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6), Child = Theme.Tag(on ? "Signed in" + (bar.C.GoogleEmail != "" ? " as " + bar.C.GoogleEmail : "") : "Not signed in", on ? "off" : "") });
            g.Children.Add(Label("1.  In Google Cloud Console make a project, turn on the Gmail, Calendar, Drive and YouTube Data APIs, set the OAuth consent screen to External and add yourself as a test user. Then Credentials → Create OAuth client ID → Desktop app."));
            var cons = Theme.Btn("Open Google Cloud Console"); cons.Click += (s, e) => Sys.Start("https://console.cloud.google.com/apis/credentials"); g.Children.Add(Row(cons));
            g.Children.Add(Label("2.  Paste the Client ID and Client secret")); g.Children.Add(gid); g.Children.Add(new FrameworkElement { Height = 8 }); g.Children.Add(gsec);
            var sign = Theme.Btn(on ? "Sign in again" : "Sign in with Google", true); var outb = Theme.Btn("Sign out");
            sign.Click += async (s, e) => { bar.C.GoogleId = gid.Text.Trim(); bar.C.GoogleSecret = gsec.Password; bar.C.Save(); gmsg.Text = "Finish the sign-in in your browser…"; try { await bar.Skills.Google.SignIn(System.Threading.CancellationToken.None); Show("settings"); } catch (Exception ex) { gmsg.Foreground = Theme.Warn; gmsg.Text = ex.Message; } };
            outb.Click += async (s, e) => { await bar.Skills.Google.SignOut(); Show("settings"); }; outb.IsEnabled = on;
            g.Children.Add(Row(sign, outb, gmsg)); g.Children.Add(Label("Asks for: read Gmail and save drafts, read Calendar, see Drive file names, read your YouTube channel numbers.")); p.Children.Add(Card(g, 22));
            Sub(p, "Phone inbox", "Type a note on your phone and it shows on this PC within 30 seconds. The note is locked on the phone with a key that only your phone and this PC have, and it passes through your own free Cloudflare Worker, which cannot read it.");
            var ph = new StackPanel(); var purl = Field(bar.C.PhoneUrl); var pmsg = new TextBox { IsReadOnly = true, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Mute, TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 10, 0, 0) };
            ph.Children.Add(Label("1.  In Cloudflare (free): Workers → Create → paste the ShowMe worker code → add a KV namespace binding named NOTES → Deploy."));
            var code = Theme.Btn("Copy the worker code"); code.Click += (s, e) => { using (var st = typeof(Hub).Assembly.GetManifestResourceStream("worker.js")) using (var r = new StreamReader(st)) Clipboard.SetText(r.ReadToEnd()); pmsg.Text = "Copied. Paste it in the Cloudflare editor."; };
            var cf = Theme.Btn("Open Cloudflare"); cf.Click += (s, e) => Sys.Start("https://dash.cloudflare.com/?to=/:account/workers-and-pages/create"); ph.Children.Add(Row(code, cf));
            ph.Children.Add(Label("2.  Paste your worker address, like https://showme-inbox.yourname.workers.dev")); ph.Children.Add(purl);
            var pair = Theme.Btn(bar.C.PairingBox == "" ? "Make the phone link" : "Make a new phone link", true); pair.Click += (s, e) => { var u = purl.Text.Trim().TrimEnd('/'); if (!u.StartsWith("https://")) { pmsg.Text = "Paste the worker address first (it starts with https://)."; return; } bar.C.PhoneUrl = u; bar.C.Pairing = Skills.NewPairing(); bar.C.Save(); var link = u + "/#" + bar.C.Pairing; Clipboard.SetText(link); pmsg.Text = "3.  Open this link on your phone (it is copied; send it to yourself) and add it to the home screen:\n" + link; Skills.Log("phone", "New phone link made"); };
            var test = Theme.Btn("Check now"); test.Click += async (s, e) => { try { var n = await bar.Skills.Phone(true); pmsg.Text = n < 0 ? "Turn on the Phone inbox skill and make the link first." : n + " new note" + (n == 1 ? "" : "s") + "."; } catch (Exception ex) { pmsg.Text = "The worker did not answer: " + ex.Message; } };
            ph.Children.Add(Row(pair, test)); ph.Children.Add(pmsg); p.Children.Add(Card(ph, 22));
            Sub(p, "Old AI chats", "Put the export from ChatGPT (conversations.json), Claude (conversations.json) or Gemini (Google Takeout, My Activity JSON) in this folder. ShowMe only reads it on this PC.");
            var cfo = Theme.Btn("Open the chats folder"); cfo.Click += (s, e) => { Directory.CreateDirectory(Skills.ChatsFolder); System.Diagnostics.Process.Start("explorer.exe", "\"" + Skills.ChatsFolder + "\""); }; p.Children.Add(Row(cfo)); }
        static void Sub(StackPanel p, string title, string sub) { p.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 28, 0, 0) }); p.Children.Add(new TextBlock { Text = sub, Foreground = Theme.Mute, FontSize = 14, Margin = new Thickness(0, 6, 0, 14), TextWrapping = TextWrapping.Wrap, MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left }); }
    }
}
