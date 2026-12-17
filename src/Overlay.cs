using System; using System.Collections.Generic; using System.Windows; using System.Windows.Controls; using System.Windows.Interop; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Shapes;
using Box = System.Drawing.Rectangle; using Pt = System.Drawing.Point;
namespace ShowMe {
    /// <summary>The drawing layer: marker ring, arrow and note. Clicks go straight through it.</summary>
    public class Overlay : Window {
        readonly Canvas page = new Canvas(); IntPtr me; public static bool Hidden = true;
        public static readonly Brush Marker = B("#FF6A13"), Ink = B("#1B1D21"), Paper = B("#FFFFFF"), Soft = B("#5E646D");
        public static Brush B(string h) { var b = (Brush)new BrushConverter().ConvertFromString(h); b.Freeze(); return b; }
        public Overlay() { WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false; Focusable = false; IsHitTestVisible = false; ResizeMode = ResizeMode.NoResize; Width = Height = 10; Left = Top = 0; Content = page; FontFamily = new FontFamily("Segoe UI"); Title = "ShowMe pointer"; UseLayoutRounding = true; }
        protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); me = new WindowInteropHelper(this).Handle; Native.SetWindowLong(me, -20, Native.GetWindowLong(me, -20) | 0x20 | 0x80 | 0x8000000); if (Hidden) Native.SetWindowDisplayAffinity(me, 0x11); }
        Box at; double k; public Action<Box> Used;
        void Cover(Pt p) { if (!IsVisible) Show(); at = Native.MonitorArea(p); Native.SetWindowPos(me, new IntPtr(-1), at.X, at.Y, at.Width, at.Height, 0x10); UpdateLayout(); k = Math.Max(1, Native.GetDpiForWindow(me) / 96.0); }
        Rect In(Box b) => new Rect((b.X - at.X) / k, (b.Y - at.Y) / k, b.Width / k, b.Height / k);
        public void Clear() { page.BeginAnimation(OpacityProperty, null); page.Children.Clear(); }

        static Geometry Ring(Rect r) {  // two loose turns, like a pen circling a word
            var l = new List<Point>(); double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, a = r.Width / 2 + 11, b = r.Height / 2 + 9;
            for (double t = -2.5; t < Math.PI * 3.35; t += .12) { double w = t / 11.0, p = t < 0 ? 0 : 1; double n = 4.0, co = Math.Cos(t), si = Math.Sin(t); double e = 2 / (a > b * 2.2 ? n : 2.5); var q = new Point(cx + Math.Sign(co) * Math.Pow(Math.Abs(co), e) * (a + w * 7 + Math.Sin(t * 1.7) * 1.6), cy + Math.Sign(si) * Math.Pow(Math.Abs(si), e) * (b + w * 5 + Math.Cos(t * 1.3) * 1.5)); l.Add(q); }
            return new PathGeometry(new[] { new PathFigure(l[0], new[] { new PolyLineSegment(l.GetRange(1, l.Count - 1), true) }, false) }); }
        static double Length(Geometry g) { double n = 0; foreach (var f in g.GetFlattenedPathGeometry(.5, ToleranceType.Absolute).Figures) { var p = f.StartPoint; foreach (var s in f.Segments) if (s is PolyLineSegment l) foreach (var q in l.Points) { n += (q - p).Length; p = q; } else if (s is LineSegment x) { n += (x.Point - p).Length; p = x.Point; } } return n; }
        void Draw(Geometry g, double size, double start, double time) {
            foreach (var under in new[] { true, false }) { double w = under ? size + 5 : size, len = Length(g) / w + 2; var p = new Path { Data = g, Stroke = under ? Brushes.White : Marker, Opacity = under ? .85 : 1, StrokeThickness = w, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, StrokeDashArray = new DoubleCollection { len, len + 9 }, StrokeDashOffset = len + 3 };
                p.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(len + 3, 0, TimeSpan.FromSeconds(time)) { BeginTime = TimeSpan.FromSeconds(start), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); page.Children.Add(p); } }

        /// <summary>Circle a thing and write the step next to it. With no box the note sits in the middle of the window.</summary>
        public void Point(Box? target, Box window, string say, string key, int step, string lang) {
            Clear(); var mid = target.HasValue ? new Pt(target.Value.X + target.Value.Width / 2, target.Value.Y + target.Value.Height / 2) : new Pt(window.X + window.Width / 2, window.Y + window.Height / 2); Cover(mid);
            var note = Note(say, key, step, lang); note.Measure(new Size(390, 600)); double w = note.DesiredSize.Width, h = note.DesiredSize.Height, W = at.Width / k, H = at.Height / k; Point p;
            if (target.HasValue) {
                var r = In(target.Value); double gap = 74;
                // big areas are marked at their middle so the ring stays readable
                if (r.Width > W * .55 && r.Height > 120) r = new Rect(r.X + Math.Min(60, r.Width / 8), r.Y + Math.Min(50, r.Height / 6), 220, 54);
                double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2; bool below = r.Bottom + gap + h + 100 < H, above = r.Top - gap - h > 12, right = r.Right + gap + w + 20 < W;
                if (below) p = new Point(cx + 46, r.Bottom + gap); else if (above) p = new Point(cx + 46, r.Top - gap - h); else if (right) p = new Point(r.Right + gap, cy - h / 2); else p = new Point(r.Left - gap - w, cy - h / 2);
                p = new Point(Math.Max(14, Math.Min(W - w - 14, p.X)), Math.Max(14, Math.Min(H - h - 14, p.Y)));
                Draw(Ring(r), 4.5, 0, .55);
                Point from, to; if (below || above) { from = new Point(Math.Max(p.X + 28, Math.Min(p.X + w - 28, cx + 64)), below ? p.Y - 8 : p.Y + h + 8); to = new Point(cx + (from.X >= cx ? 8 : -8), below ? r.Bottom + 26 : r.Top - 26); } else { from = new Point(right ? p.X - 8 : p.X + w + 8, p.Y + h / 2); to = new Point(right ? r.Right + 28 : r.Left - 28, cy); }
                var bend = new Point((from.X + to.X) / 2 + (to.Y - from.Y) * .28, (from.Y + to.Y) / 2 - (to.X - from.X) * .28); var g = new PathGeometry(new[] { new PathFigure(from, new[] { new QuadraticBezierSegment(bend, to, true) }, false) }); Draw(g, 4.5, .35, .28);
                var dir = to - bend; dir.Normalize(); var n = new Vector(-dir.Y, dir.X); Draw(new PathGeometry(new[] { new PathFigure(to - dir * 14 + n * 9, new PathSegment[] { new LineSegment(to, true), new LineSegment(to - dir * 14 - n * 9, true) }, false) }), 4.5, .58, .12);
            } else { var win = In(window); p = new Point(Math.Max(14, win.X + (win.Width - w) / 2), Math.Max(14, Math.Min(H - h - 130, win.Y + win.Height * .6))); }
            Canvas.SetLeft(note, p.X); Canvas.SetTop(note, p.Y); page.Children.Add(note);
            var u = new Rect(p, new Size(w, h)); if (target.HasValue) { var q = In(target.Value); q.Inflate(30, 30); if (q.Width < W * .5) u.Union(q); } Used?.Invoke(new Box((int)(at.X + u.X * k), (int)(at.Y + u.Y * k), (int)(u.Width * k), (int)(u.Height * k)));
        }
        internal Border Note(string say, string key, int step, string lang) {
            var s = new StackPanel(); var line = new TextBlock { Text = say, FontSize = 21, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxWidth = 320, LineHeight = lang == "ur" ? 38 : 29 };
            var row = new DockPanel(); if (step > 0) { var num = new Border { Background = Marker, CornerRadius = new CornerRadius(14), Width = 28, Height = 28, Margin = new Thickness(0, 1, 12, 0), VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = step.ToString(), Foreground = Ink, FontWeight = FontWeights.Bold, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; DockPanel.SetDock(num, Dock.Left); row.Children.Add(num); }
            row.Children.Add(line); s.Children.Add(row);
            if (!string.IsNullOrEmpty(key)) { var caps = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(step > 0 ? 40 : 0, 12, 0, 0), FlowDirection = FlowDirection.LeftToRight }; foreach (var c in key.Split('\u0001')) caps.Children.Add(new Border { Background = B("#F1F2F4"), BorderBrush = B("#C9CDD3"), BorderThickness = new Thickness(1, 1, 1, 3), CornerRadius = new CornerRadius(6), Padding = new Thickness(11, 4, 11, 4), Margin = new Thickness(0, 0, 8, 0), Child = new TextBlock { Text = c, FontSize = 17, FontFamily = new FontFamily("Consolas"), Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxWidth = 280 } }); s.Children.Add(caps); }
            return new Border { Background = Paper, CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 15, 20, 17), BorderBrush = B("#1A000000"), BorderThickness = new Thickness(1), Child = s, FlowDirection = Words.Rtl(lang) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 26, ShadowDepth = 5, Opacity = .28, Direction = 270 } };
        }
        /// <summary>A number on every button, so the person can say "click 5". Works without AI.</summary>
        public void Numbers(Shot s) { Clear(); Cover(new Pt(s.Area.X + s.Area.Width / 2, s.Area.Y + s.Area.Height / 2)); foreach (var i in s.Items) { var r = In(i.Box); if (!new Rect(0, 0, at.Width / k, at.Height / k).Contains(r.TopLeft)) continue; var t = new Border { Background = Marker, CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 0, 4, 1), Child = new TextBlock { Text = i.Id.ToString(), FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Ink } }; Canvas.SetLeft(t, r.X); Canvas.SetTop(t, r.Y); page.Children.Add(t); } }
    }
}
