using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Automation;
namespace ShowMe {
    /// <summary>One thing on the screen the user can act on. Box is in real screen pixels.</summary>
    /// <summary>State is what Windows says about it: collapsed, expanded, ticked, selected or its value. Can lists the ways to use it without the mouse.</summary>
    public class Item { public int Id; public string Name, Kind, Auto, State = "", Can = ""; public Rectangle Box; public bool Secret, Focused; public AutomationElement El;
        public override string ToString() => $"{Id}|{Kind}|{Name}"; }
    /// <summary>Behind is true when the person works in another window, so this one must be used without the mouse.</summary>
    public class Shot { public List<string> Texts = new List<string>(); public List<Item> Items = new List<Item>(); public string Title = "", App = ""; public IntPtr Window; public Rectangle Area; public byte[] Jpeg; public bool Behind; }

    public static class Native {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public Rectangle Box => Rectangle.FromLTRB(L, T, R, B); }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int r, int n);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, uint f);
        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Full, Work; public uint Flags; }
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
        public static Rectangle WorkArea(Point at) { var i = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) }; GetMonitorInfo(MonitorFromPoint(new POINT { X = at.X, Y = at.Y }, 2), ref i); return i.Work.Box; }
        public static Rectangle MonitorArea(Point at) { var i = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) }; GetMonitorInfo(MonitorFromPoint(new POINT { X = at.X, Y = at.Y }, 2), ref i); return i.Full.Box; }
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, string l);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        /// <summary>Gives the front back to the window the person was using, after a program pulled itself forward.</summary>
        public static void Give(IntPtr h) { var t = GetWindowThreadProcessId(GetForegroundWindow(), out _); var me = GetCurrentThreadId(); AttachThreadInput(me, t, true); SetForegroundWindow(h); AttachThreadInput(me, t, false); }
        [DllImport("user32.dll")] public static extern int GetMenuItemCount(IntPtr m);
        [DllImport("user32.dll")] public static extern uint GetMenuState(IntPtr m, uint i, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetMenuString(IntPtr m, uint i, StringBuilder s, int n, uint f);
        /// <summary>Names of the ticked items of an open classic menu. Windows does not tell UI Automation about these ticks.</summary>
        public static HashSet<string> Ticked(IntPtr popup) {
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var m = SendMessage(popup, 0x01E1, IntPtr.Zero, IntPtr.Zero); if (m == IntPtr.Zero) return r;
            for (int i = 0, n = GetMenuItemCount(m); i < n && i < 80; i++) { if ((GetMenuState(m, (uint)i, 0x400) & 0x8) == 0) continue; var b = new StringBuilder(200); GetMenuString(m, (uint)i, b, 200, 0x400); r.Add(b.ToString().Split('\t')[0].Replace("&", "").Trim()); }
            return r; }
        public static IntPtr TopAt(Point p) => GetAncestor(WindowFromPoint(new POINT { X = p.X, Y = p.Y }), 2);
        public static string Title(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
        public static string Class(IntPtr h) { var s = new StringBuilder(120); GetClassName(h, s, 120); return s.ToString(); }
        public static Rectangle Box(IntPtr h) { if (DwmGetWindowAttribute(h, 9, out RECT r, 16) == 0 && r.R > r.L) return r.Box; GetWindowRect(h, out r); return r.Box; }
        public static Point Cursor { get { GetCursorPos(out POINT p); return new Point(p.X, p.Y); } }
    }

    public static class Eyes {
        static readonly uint Me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        static readonly string[] Skip = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow" };
        static IntPtr last;
        /// <summary>Background mode: the window a lesson works in, even when the person uses another one.</summary>
        public static volatile IntPtr Lock;
        static uint Pid(IntPtr h) { Native.GetWindowThreadProcessId(h, out uint p); return p; }
        /// <summary>True when the person is working in another program than the locked one.</summary>
        public static bool Behind(IntPtr h) { if (h == IntPtr.Zero || Lock == IntPtr.Zero) return false; var f = Native.GetForegroundWindow(); return Pid(f) != Pid(h) && !Mine(f); }
        static bool Mine(IntPtr h) { Native.GetWindowThreadProcessId(h, out uint p); return p == Me; }
        static bool Real(IntPtr h) => h != IntPtr.Zero && Native.IsWindowVisible(h) && !Native.IsIconic(h) && !Mine(h) && Native.Box(h).Width > 60 && !(Native.DwmGetWindowAttribute(h, 14, out int c, 4) == 0 && c != 0);

        /// <summary>The window the user is working in, never one of ours.</summary>
        public static IntPtr Current() {
            var f = Native.GetForegroundWindow();
            if (Lock != IntPtr.Zero && Native.IsWindow(Lock)) {   // its own dialogs count, they are in front of it
                uint pid = Pid(Lock); if (Pid(f) == pid && Real(f) && !Popup(f)) return f; IntPtr top = IntPtr.Zero;
                Native.EnumWindows((h, l) => { if (Pid(h) == pid && Real(h) && !Popup(h) && Native.Title(h) != "") { top = h; return false; } return true; }, IntPtr.Zero);
                return top != IntPtr.Zero ? top : Lock; }
            if (Real(f)) { last = f; return f; }
            if (Real(last)) return last;
            IntPtr best = IntPtr.Zero;
            Native.EnumWindows((h, l) => { if (Real(h) && !Skip.Contains(Native.Class(h)) && Native.Title(h) != "") { best = h; return false; } return true; }, IntPtr.Zero);
            return last = best;
        }

        internal static readonly Dictionary<ControlType, string> Kinds = new Dictionary<ControlType, string> {
            { ControlType.Button, "button" }, { ControlType.SplitButton, "button" }, { ControlType.MenuItem, "menu" }, { ControlType.TabItem, "tab" }, { ControlType.ListItem, "item" }, { ControlType.TreeItem, "item" }, { ControlType.DataItem, "cell" },
            { ControlType.Hyperlink, "link" }, { ControlType.CheckBox, "checkbox" }, { ControlType.RadioButton, "choice" }, { ControlType.ComboBox, "dropdown" }, { ControlType.Edit, "textbox" }, { ControlType.Document, "document" }, { ControlType.Slider, "slider" }, { ControlType.Spinner, "number" } };

        static bool Popup(IntPtr h) { var c = Native.Class(h); return c == "#32768" || c.Contains("Popup") || c.StartsWith("tooltips") || c == "ComboLBox"; }
        public static Shot Look(bool picture, int max = 170) {
            var s = new Shot { Window = Current() };
            if (s.Window == IntPtr.Zero) return s; s.Behind = Behind(s.Window); bool behind = s.Behind;
            s.Title = Native.Title(s.Window); s.Area = Native.Box(s.Window);
            Native.GetWindowThreadProcessId(s.Window, out uint pid);
            try { s.App = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { }
            var roots = new List<IntPtr>();
            // open menus and dialogs of the same program sit in their own windows, in front of the main one
            Native.EnumWindows((h, l) => { if (h == s.Window) return false; if (Real(h)) { Native.GetWindowThreadProcessId(h, out uint p); if (p == pid || Native.Class(h) == "#32768" || Native.Class(h) == Core && Native.Class(s.Window) == Core || Native.Class(h).Contains("Popup")) roots.Add(h); } return true; }, IntPtr.Zero);
            roots.Add(s.Window);
            var tray = IntPtr.Zero; if (!behind) Native.EnumWindows((h, l) => { if (Native.Class(h) == "Shell_TrayWnd") { tray = h; return false; } return true; }, IntPtr.Zero);
            if (tray != IntPtr.Zero) roots.Add(tray);
            var got = new List<Item>(); var texts = new List<string>(); var work = new Thread(() => { foreach (var r in roots) try { Read(r, got, r == tray ? 24 : max, behind, r == tray); } catch { } try { Words(s.Window, texts, behind); } catch { } }) { IsBackground = true };
            work.SetApartmentState(ApartmentState.MTA); work.Start(); work.Join(3500);
            lock (got) s.Items = got.Take(max + 24).ToList();
            lock (texts) s.Texts = texts.Where(t => !s.Items.Any(i => i.Name == t)).Take(45).ToList();
            for (int i = 0; i < s.Items.Count; i++) s.Items[i].Id = i + 1;
            if (picture) s.Jpeg = behind ? Print(s.Window) : Picture(s.Area);
            return s;
        }

        /// <summary>Short texts that cannot be clicked, like the result on a calculator.</summary>
        static void Words(IntPtr h, List<string> list, bool behind) {
            var want = new CacheRequest { TreeScope = TreeScope.Element }; want.Add(AutomationElement.NameProperty); want.Add(AutomationElement.BoundingRectangleProperty); AutomationElementCollection all;
            using (want.Activate()) all = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty, false), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)));
            foreach (AutomationElement e in all) { var n = (e.Cached.Name ?? "").Trim().Replace('\n', ' ').Replace('\r', ' '); var r = e.Cached.BoundingRectangle; if (n == "" || n.Length > 90 || r.IsEmpty || !behind && Covered(h, new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height))) continue; lock (list) { if (!list.Contains(n)) list.Add(n); if (list.Count >= 80) break; } }
        }

        static readonly AutomationProperty[] Wanted = { AutomationElement.NameProperty, AutomationElement.ControlTypeProperty, AutomationElement.BoundingRectangleProperty, AutomationElement.IsOffscreenProperty, AutomationElement.IsEnabledProperty, AutomationElement.IsPasswordProperty, AutomationElement.HelpTextProperty, AutomationElement.AutomationIdProperty, AutomationElement.HasKeyboardFocusProperty,
            AutomationElement.IsInvokePatternAvailableProperty, AutomationElement.IsExpandCollapsePatternAvailableProperty, AutomationElement.IsSelectionItemPatternAvailableProperty, AutomationElement.IsTogglePatternAvailableProperty, AutomationElement.IsValuePatternAvailableProperty,
            ExpandCollapsePattern.ExpandCollapseStateProperty, TogglePattern.ToggleStateProperty, SelectionItemPattern.IsSelectedProperty, ValuePattern.ValueProperty, ValuePattern.IsReadOnlyProperty };
        static object Got(AutomationElement e, AutomationProperty p) { try { var v = e.GetCachedPropertyValue(p, true); return v == AutomationElement.NotSupported ? null : v; } catch { return null; } }
        /// <summary>What a control says about itself, in words the AI and the person understand.</summary>
        static void Describe(Item i, AutomationElement e) {
            bool Has(AutomationProperty p) => Got(e, p) is bool b && b; var can = new List<string>(); var state = new List<string>();
            if (Has(AutomationElement.IsInvokePatternAvailableProperty)) can.Add("invoke");
            if (Has(AutomationElement.IsExpandCollapsePatternAvailableProperty) && Got(e, ExpandCollapsePattern.ExpandCollapseStateProperty) is ExpandCollapseState x && x != ExpandCollapseState.LeafNode) { can.Add("expand"); state.Add(x == ExpandCollapseState.Collapsed ? "collapsed" : "expanded"); }
            if (Has(AutomationElement.IsTogglePatternAvailableProperty)) { can.Add("toggle"); if (Got(e, TogglePattern.ToggleStateProperty) is ToggleState t) state.Add(t == ToggleState.On ? (i.Kind == "checkbox" ? "ticked" : "on") : t == ToggleState.Off ? (i.Kind == "checkbox" ? "not ticked" : "off") : "mixed"); }
            if (Has(AutomationElement.IsSelectionItemPatternAvailableProperty)) { can.Add("select"); if (Got(e, SelectionItemPattern.IsSelectedProperty) is bool sel && sel) state.Add("selected"); }
            if (Has(AutomationElement.IsValuePatternAvailableProperty)) { bool ro = Got(e, ValuePattern.IsReadOnlyProperty) is bool r && r; if (!ro) can.Add("value");
                if (!i.Secret && (i.Kind == "dropdown" || i.Kind == "textbox" || i.Kind == "number" || i.Kind == "slider")) { var v = (Got(e, ValuePattern.ValueProperty) as string ?? "").Replace('\n', ' ').Replace('\r', ' ').Replace('|', '/').Trim(); if (v != i.Name) state.Add(v == "" ? "empty" : "value: " + (v.Length > 40 ? v.Substring(0, 40) + "..." : v)); } }
            i.Can = string.Join(",", can); i.State = string.Join(", ", state); }

        static void Read(IntPtr h, List<Item> list, int max, bool behind = false, bool tray = false) {
            var want = new CacheRequest { TreeScope = TreeScope.Element, AutomationElementMode = AutomationElementMode.Full };
            foreach (var p in Wanted) want.Add(p);
            var cond = new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty, false), new PropertyCondition(AutomationElement.IsEnabledProperty, true), new OrCondition(Kinds.Keys.Select(k => (Condition)new PropertyCondition(AutomationElement.ControlTypeProperty, k)).ToArray()));
            var win = Native.Box(h); int n = 0; AutomationElementCollection all; var ticked = Native.Class(h) == "#32768" ? Native.Ticked(h) : null;
            using (want.Activate()) all = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, cond);
            foreach (AutomationElement e in all) {
                if (n >= max) break;
                var r = e.Cached.BoundingRectangle; if (r.IsEmpty || r.Width < 5 || r.Height < 5) continue;
                var box = Rectangle.Intersect(new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height), win); if (box.Width < 5 || box.Height < 5) continue;
                // a thing that is behind another window cannot be clicked, so it is not offered
                if (!behind && Covered(h, box)) continue;
                // the taskbar would tell the AI the titles of every open window, so only Start and Search are offered
                if (tray && e.Cached.AutomationId != "StartButton" && e.Cached.AutomationId != "SearchButton") continue;
                string kind = Kinds[e.Cached.ControlType], name = (e.Cached.Name ?? "").Trim(); if (name == "") name = (e.Cached.HelpText ?? "").Trim();
                if (name == "" && kind != "textbox" && kind != "document") continue;
                name = name.Replace('\n', ' ').Replace('\r', ' ').Replace('|', '/'); if (name.Length > 70) name = name.Substring(0, 70);
                lock (list) { if (list.Any(x => x.Name == name && x.Box == box)) continue; var it = new Item { Name = name, Kind = kind, Auto = e.Cached.AutomationId ?? "", Box = box, Secret = e.Cached.IsPassword, Focused = e.Cached.HasKeyboardFocus, El = e }; Describe(it, e); if (ticked != null && kind == "menu" && it.State == "") it.State = ticked.Contains(name) ? "ticked" : "not ticked"; list.Add(it); }
                n++;
            }
        }

        const string Core = "Windows.UI.Core.CoreWindow";
        static bool Covered(IntPtr h, Rectangle b) {
            var p = b.Height > 300 ? new Point(b.X + Math.Min(b.Width / 2, 200), b.Y + Math.Min(b.Height / 2, 90)) : new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
            var t = Native.TopAt(p); return !(t == h || Mine(t) || Native.Class(t) == Core && Native.Class(h) == Core); }
        /// <summary>True only when the cursor blinks in a place that takes text.</summary>
        public static bool CanType(out bool secret) { secret = false; try { var f = AutomationElement.FocusedElement; secret = f.Current.IsPassword; var k = f.Current.ControlType; if (f.Current.ProcessId == Me) return false; return k == ControlType.Edit || k == ControlType.Document || k == ControlType.ComboBox || k == ControlType.Custom && f.GetSupportedPatterns().Any(x => x == TextPattern.Pattern || x == ValuePattern.Pattern); } catch { return false; } }

        /// <summary>Typing over a selection in a document would erase it.</summary>
        public static bool WouldErase() { try { var f = AutomationElement.FocusedElement; if (f.Current.ControlType != ControlType.Document && f.Current.BoundingRectangle.Height < 90) return false; if (!f.TryGetCurrentPattern(TextPattern.Pattern, out var t)) return false; return ((TextPattern)t).GetSelection().Any(r => r.GetText(4).Length > 0); } catch { return false; } }

        public static byte[] Picture(Rectangle a) {
            var v = new Rectangle(Native.GetSystemMetrics(76), Native.GetSystemMetrics(77), Native.GetSystemMetrics(78), Native.GetSystemMetrics(79)); a = Rectangle.Intersect(a, v);
            if (a.Width < 10 || a.Height < 10) return null;
            using (var b = new Bitmap(a.Width, a.Height)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(a.Location, Point.Empty, a.Size); return Jpeg(b); }
        }
        /// <summary>A picture of one window even while other windows cover it. Only that window is in it.</summary>
        public static byte[] Print(IntPtr h) {
            Native.GetWindowRect(h, out var r); var full = r.Box; var vis = Rectangle.Intersect(Native.Box(h), full); if (vis.Width < 10 || vis.Height < 10) return null;
            using (var b = new Bitmap(full.Width, full.Height)) {
                using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); try { Native.PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); } }
                using (var c = b.Clone(new Rectangle(vis.X - full.X, vis.Y - full.Y, vis.Width, vis.Height), b.PixelFormat)) return Jpeg(c); }
        }
        static byte[] Jpeg(Bitmap b) {
            { var a = b.Size;
                double k = Math.Min(1, 1280.0 / Math.Max(a.Width, a.Height));
                using (var o = new Bitmap(b, Math.Max(1, (int)(a.Width * k)), Math.Max(1, (int)(a.Height * k)))) using (var m = new MemoryStream()) {
                    var p = new EncoderParameters(1); p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 72L);
                    o.Save(m, ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), p); return m.ToArray();
                }
            }
        }
        public static string Mark(Shot s) => s.Title + "#" + s.Items.Count + "#" + string.Join(",", s.Items.Select(i => i.Name + i.Box.X + i.Box.Y).Concat(s.Texts)).GetHashCode();
    }
}
