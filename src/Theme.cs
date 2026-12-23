using System; using System.Windows; using System.Windows.Controls; using System.Windows.Controls.Primitives; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Media.Imaging; using System.Windows.Shapes;
namespace ShowMe {
    /// <summary>The dark Vynoriq look shared by the bar and the main window.</summary>
    public static class Theme {
        static Brush B(string h) => Overlay.B(h);
        public static readonly Brush Bg = B("#07080A"), Panel = B("#0C0E11"), Raise = B("#14181E"), Line = B("#1D222A"), Line2 = B("#2A303A"),
            Text = B("#E8EBEF"), Mute = B("#8B93A0"), Dim = B("#5D6572"), Accent = Overlay.Marker, AccentSoft = B("#22FF6A13"),
            Ok = B("#2FD39A"), OkSoft = B("#1A2FD39A"), Warn = B("#F4C04E"), WarnSoft = B("#1AF4C04E"), Key = B("#8FB8FF"), KeySoft = B("#148FB8FF"), OnAccent = B("#1A0D02"), B0 = B("#050608"), B1 = B("#06070A");
        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");

        /// <summary>A flat button: rounded, a light edge when focused by keyboard, a little lighter on hover.</summary>
        public static Style Flat(double r, Brush bg) {
            var s = new Style(typeof(ButtonBase)); s.Setters.Add(new Setter(Control.BackgroundProperty, bg)); var t = new ControlTemplate(typeof(ButtonBase));
            var b = new FrameworkElementFactory(typeof(Border), "b"); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(r));
            b.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            b.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            b.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var p = new FrameworkElementFactory(typeof(ContentPresenter)); p.SetBinding(FrameworkElement.HorizontalAlignmentProperty, new System.Windows.Data.Binding("HorizontalContentAlignment") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent }); p.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            p.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent }); b.AppendChild(p); t.VisualTree = b;
            var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(UIElement.OpacityProperty, .85)); t.Triggers.Add(h);
            var f = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true }; f.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "b")); t.Triggers.Add(f);
            s.Setters.Add(new Setter(Control.TemplateProperty, t)); s.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null)); s.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
            s.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center)); s.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent)); s.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1))); return s; }

        public static Button Btn(string text, bool main = false) => new Button { Content = text, Style = Flat(9, main ? Accent : Raise), BorderBrush = main ? Accent : Line2, Foreground = main ? OnAccent : Text, Padding = new Thickness(15, 0, 15, 1), Height = 36, FontSize = 14, FontWeight = FontWeights.SemiBold };
        public static Path Icon(string d, Brush stroke, double size = 20) => new Path { Data = Geometry.Parse(d), Stroke = stroke, StrokeThickness = 1.7, Width = size, Height = size, Stretch = Stretch.Uniform, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };

        /// <summary>A thin dark scroll bar for the main window.</summary>
        public static Style Scroll() => (Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
  <Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Background' Value='Transparent'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Grid Background='Transparent'>
    <Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
      <Border CornerRadius='4' Background='#3A414C' Margin='2,2,2,2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track>
  </Grid></ControlTemplate></Setter.Value></Setter></Style>");
        /// <summary>An on/off switch in the accent colour.</summary>
        public static ToggleButton Switch(bool on) {
            var s = new Style(typeof(ToggleButton)); var t = new ControlTemplate(typeof(ToggleButton));
            var track = new FrameworkElementFactory(typeof(Border), "track"); track.SetValue(FrameworkElement.WidthProperty, 38.0); track.SetValue(FrameworkElement.HeightProperty, 22.0); track.SetValue(Border.CornerRadiusProperty, new CornerRadius(11)); track.SetValue(Border.BackgroundProperty, Line2);
            var knob = new FrameworkElementFactory(typeof(Ellipse), "knob"); knob.SetValue(FrameworkElement.WidthProperty, 16.0); knob.SetValue(FrameworkElement.HeightProperty, 16.0); knob.SetValue(Shape.FillProperty, Mute); knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left); knob.SetValue(FrameworkElement.MarginProperty, new Thickness(3, 0, 0, 0));
            track.AppendChild(knob); t.VisualTree = track;
            var c = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true }; c.Setters.Add(new Setter(Border.BackgroundProperty, Accent, "track")); c.Setters.Add(new Setter(Shape.FillProperty, Brushes.White, "knob")); c.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(19, 0, 0, 0), "knob")); t.Triggers.Add(c);
            s.Setters.Add(new Setter(Control.TemplateProperty, t)); s.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand)); s.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
            return new ToggleButton { Style = s, IsChecked = on, VerticalAlignment = VerticalAlignment.Center }; }

        public static Border Tag(string text, string kind) {
            Brush fg = Mute, bg = Brushes.Transparent, edge = Line2;
            if (kind == "off") { fg = Ok; bg = OkSoft; edge = B("#552FD39A"); } else if (kind == "ask") { fg = Warn; bg = WarnSoft; edge = B("#55F4C04E"); } else if (kind == "key") { fg = Key; bg = KeySoft; edge = B("#558FB8FF"); }
            return new Border { Background = bg, BorderBrush = edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2, 7, 3), Margin = new Thickness(0, 0, 6, 0), Child = new TextBlock { Text = text, Foreground = fg, FontSize = 11.5, FontWeight = FontWeights.SemiBold } }; }
        /// <summary>Which AI is in use: a small calm chip with a status dot, a name and a quiet second word. set(name, sub, good) changes it.</summary>
        public static Border Status(out Action<string, string, bool> set) {
            var dot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 8, 0) };
            var name = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Text, VerticalAlignment = VerticalAlignment.Center };
            var sub = new TextBlock { FontSize = 12, Foreground = Mute, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(dot); sp.Children.Add(name); sp.Children.Add(new Border { Width = 1, Height = 12, Background = Line2, Margin = new Thickness(8, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center }); sp.Children.Add(sub);
            var b = new Border { Background = Raise, BorderBrush = Line2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 4, 11, 5), VerticalAlignment = VerticalAlignment.Center, Child = sp };
            set = (n, s, good) => { name.Text = n; sub.Text = s; var c = good ? Ok : Warn; dot.Fill = c; dot.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = ((SolidColorBrush)c).Color, BlurRadius = 8, ShadowDepth = 0, Opacity = .9 }; b.ToolTip = good ? "The AI ShowMe uses. Change it in Settings." : "Add your free Gemini key in Settings."; };
            return b; }
        /// <summary>The AI in use, for the chip: name, second word, ready.</summary>
        public static (string, string, bool) Ai(Config c) => !c.Ready ? ("No AI yet", "add a key", false) : c.Service == "local" ? ("Local AI", "on this PC", true) : ("Gemini", "your own key", true);
        public static Border Pill(string text, bool good) => new Border { Background = good ? OkSoft : Brushes.Transparent, BorderBrush = good ? B("#552FD39A") : Line2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20), Padding = new Thickness(10, 3, 10, 4), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = text, Foreground = good ? Ok : Mute, FontSize = 12, FontWeight = FontWeights.SemiBold } };
    }

    /// <summary>ShowMe's own icon, in three layers from the official picture: the tile, the orange ring and the pointer.
    /// The ring turns once and the pointer swings out and back every few seconds; while ShowMe works, the ring keeps turning.</summary>
    public class Logo : Grid {
        readonly RotateTransform ring = new RotateTransform(), turn = new RotateTransform(); readonly TranslateTransform move = new TranslateTransform(); readonly double size; bool busy;
        static BitmapImage Pic(string n) { var b = new BitmapImage(); b.BeginInit(); b.UriSource = new Uri("pack://application:,,,/logo_" + n + ".png"); b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze(); return b; }
        public Logo(double s = 28) {
            size = s; Width = Height = s; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Image L(string n) { var i = new Image { Source = Pic(n), Width = s, Height = s }; Children.Add(i); return i; }
            L("base"); var r = L("ring"); r.RenderTransformOrigin = new Point(.5, .5); r.RenderTransform = ring;
            var p = L("pointer"); p.RenderTransformOrigin = new Point(.46, .46); var g = new TransformGroup(); g.Children.Add(turn); g.Children.Add(move); p.RenderTransform = g;
            Loaded += (a, e) => Idle(); }
        static EasingDoubleKeyFrame K(double sec, double v, IEasingFunction e = null) => new EasingDoubleKeyFrame(v, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(sec)), e ?? new CubicEase { EasingMode = EasingMode.EaseInOut });
        static DoubleAnimationUsingKeyFrames Track(double total, params EasingDoubleKeyFrame[] k) { var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(total), RepeatBehavior = RepeatBehavior.Forever }; foreach (var x in k) a.KeyFrames.Add(x); return a; }
        void Idle() {
            const double T = 6; var back = new BackEase { Amplitude = .6, EasingMode = EasingMode.EaseOut };
            ring.BeginAnimation(RotateTransform.AngleProperty, Track(T, K(0, 0), K(.4, 0), K(1.7, -360), K(T, -360)));
            turn.BeginAnimation(RotateTransform.AngleProperty, Track(T, K(0, 0), K(.4, 0), K(.85, -60), K(1.8, 0, back), K(T, 0)));
            move.BeginAnimation(TranslateTransform.XProperty, Track(T, K(0, 0), K(.4, 0), K(.85, -size * .10), K(1.8, 0, back), K(T, 0)));
            move.BeginAnimation(TranslateTransform.YProperty, Track(T, K(0, 0), K(.4, 0), K(.85, -size * .12), K(1.8, 0, back), K(T, 0))); }
        /// <summary>While ShowMe works, the ring keeps turning.</summary>
        public bool Busy { get => busy; set { if (busy == value) return; busy = value; if (value) { turn.BeginAnimation(RotateTransform.AngleProperty, null); move.BeginAnimation(TranslateTransform.XProperty, null); move.BeginAnimation(TranslateTransform.YProperty, null); ring.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, -360, TimeSpan.FromSeconds(1.4)) { RepeatBehavior = RepeatBehavior.Forever }); } else Idle(); } }
    }
}
