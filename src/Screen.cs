using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Automation;
namespace ShowMe {
    /// <summary>One thing on the screen the user can act on. Box is in real screen pixels.</summary>
    public class Item { public int Id; public string Name, Kind, Auto; public Rectangle Box; public bool Secret, Focused; public AutomationElement El;
        public override string ToString() => $"{Id}|{Kind}|{Name}"; }
    public class Shot { public List<string> Texts = new List<string>(); public List<Item> Items = new List<Item>(); public string Title = "", App = ""; public IntPtr Window; public Rectangle Area; public byte[] Jpeg; }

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
        static bool Mine(IntPtr h) { Native.GetWindowThreadProcessId(h, out uint p); return p == Me; }
        static bool Real(IntPtr h) => h != IntPtr.Zero && Native.IsWindowVisible(h) && !Native.IsIconic(h) && !Mine(h) && Native.Box(h).Width > 60 && !(Native.DwmGetWindowAttribute(h, 14, out int c, 4) == 0 && c != 0);

        /// <summary>The window the user is working in, never one of ours.</summary>
        public static IntPtr Current() {
            var f = Native.GetForegroundWindow();
            if (Real(f)) { last = f; return f; }
            if (Real(last)) return last;
            IntPtr best = IntPtr.Zero;
            Native.EnumWindows((h, l) => { if (Real(h) && !Skip.Contains(Native.Class(h)) && Native.Title(h) != "") { best = h; return false; } return true; }, IntPtr.Zero);
            return last = best;
        }

        static readonly Dictionary<ControlType, string> Kinds = new Dictionary<ControlType, string> {
            { ControlType.Button, "button" }, { ControlType.SplitButton, "button" }, { ControlType.MenuItem, "menu" }, { ControlType.TabItem, "tab" }, { ControlType.ListItem, "item" }, { ControlType.TreeItem, "item" }, { ControlType.DataItem, "cell" },
            { ControlType.Hyperlink, "link" }, { ControlType.CheckBox, "checkbox" }, { ControlType.RadioButton, "choice" }, { ControlType.ComboBox, "dropdown" }, { ControlType.Edit, "textbox" }, { ControlType.Document, "document" }, { ControlType.Slider, "slider" }, { ControlType.Spinner, "number" } };

        public static Shot Look(bool picture, int max = 170) {
            var s = new Shot { Window = Current() };
            if (s.Window == IntPtr.Zero) return s;
            s.Title = Native.Title(s.Window); s.Area = Native.Box(s.Window);
            Native.GetWindowThreadProcessId(s.Window, out uint pid);
            try { s.App = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { }
            var roots = new List<IntPtr>();
            // open menus and dialogs of the same program sit in their own windows, in front of the main one
            Native.EnumWindows((h, l) => { if (h == s.Window) return false; if (Real(h)) { Native.GetWindowThreadProcessId(h, out uint p); if (p == pid || Native.Class(h) == "#32768" || Native.Class(h) == Core && Native.Class(s.Window) == Core || Native.Class(h).Contains("Popup")) roots.Add(h); } return true; }, IntPtr.Zero);
            roots.Add(s.Window);
            var tray = IntPtr.Zero; Native.EnumWindows((h, l) => { if (Native.Class(h) == "Shell_TrayWnd") { tray = h; return false; } return true; }, IntPtr.Zero);
            if (tray != IntPtr.Zero) roots.Add(tray);
            var got = new List<Item>(); var texts = new List<string>(); var work = new Thread(() => { foreach (var r in roots) try { Read(r, got, r == tray ? 24 : max); } catch { } try { Words(s.Window, texts); } catch { } }) { IsBackground = true };
            work.SetApartmentState(ApartmentState.MTA); work.Start(); work.Join(3500);
            lock (got) s.Items = got.Take(max + 24).ToList();
            lock (texts) s.Texts = texts.Where(t => !s.Items.Any(i => i.Name == t)).Take(45).ToList();
            for (int i = 0; i < s.Items.Count; i++) s.Items[i].Id = i + 1;
            if (picture) s.Jpeg = Picture(s.Area);
            return s;
        }

        /// <summary>Short texts that cannot be clicked, like the result on a calculator.</summary>
        static void Words(IntPtr h, List<string> list) {
            var want = new CacheRequest { TreeScope = TreeScope.Element }; want.Add(AutomationElement.NameProperty); want.Add(AutomationElement.BoundingRectangleProperty); AutomationElementCollection all;
            using (want.Activate()) all = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty, false), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)));
            foreach (AutomationElement e in all) { var n = (e.Cached.Name ?? "").Trim().Replace('\n', ' ').Replace('\r', ' '); var r = e.Cached.BoundingRectangle; if (n == "" || n.Length > 90 || r.IsEmpty || Covered(h, new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height))) continue; lock (list) { if (!list.Contains(n)) list.Add(n); if (list.Count >= 80) break; } }
        }

        static void Read(IntPtr h, List<Item> list, int max) {
            var want = new CacheRequest { TreeScope = TreeScope.Element, AutomationElementMode = AutomationElementMode.Full };
            foreach (var p in new[] { AutomationElement.NameProperty, AutomationElement.ControlTypeProperty, AutomationElement.BoundingRectangleProperty, AutomationElement.IsOffscreenProperty, AutomationElement.IsEnabledProperty, AutomationElement.IsPasswordProperty, AutomationElement.HelpTextProperty, AutomationElement.AutomationIdProperty, AutomationElement.HasKeyboardFocusProperty }) want.Add(p);
            var cond = new AndCondition(new PropertyCondition(AutomationElement.IsOffscreenProperty, false), new PropertyCondition(AutomationElement.IsEnabledProperty, true), new OrCondition(Kinds.Keys.Select(k => (Condition)new PropertyCondition(AutomationElement.ControlTypeProperty, k)).ToArray()));
            var win = Native.Box(h); int n = 0; AutomationElementCollection all;
            using (want.Activate()) all = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, cond);
            foreach (AutomationElement e in all) {
                if (n >= max) break;
                var r = e.Cached.BoundingRectangle; if (r.IsEmpty || r.Width < 5 || r.Height < 5) continue;
                var box = Rectangle.Intersect(new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height), win); if (box.Width < 5 || box.Height < 5) continue;
                // a thing that is behind another window cannot be clicked, so it is not offered
                if (Covered(h, box)) continue;
                string kind = Kinds[e.Cached.ControlType], name = (e.Cached.Name ?? "").Trim(); if (name == "") name = (e.Cached.HelpText ?? "").Trim();
                if (name == "" && kind != "textbox" && kind != "document") continue;
                name = name.Replace('\n', ' ').Replace('\r', ' ').Replace('|', '/'); if (name.Length > 70) name = name.Substring(0, 70);
                lock (list) { if (list.Any(x => x.Name == name && x.Box == box)) continue; list.Add(new Item { Name = name, Kind = kind, Auto = e.Cached.AutomationId ?? "", Box = box, Secret = e.Cached.IsPassword, Focused = e.Cached.HasKeyboardFocus, El = e }); }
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
            using (var b = new Bitmap(a.Width, a.Height)) {
                using (var g = Graphics.FromImage(b)) g.CopyFromScreen(a.Location, Point.Empty, a.Size);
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
