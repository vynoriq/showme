using System; using System.Drawing; using System.Linq; using System.Runtime.InteropServices; using System.Threading;
namespace ShowMe {
    /// <summary>Mouse and keyboard. Only "Do it for me" uses this.</summary>
    public static class Hands {
        [StructLayout(LayoutKind.Sequential)] struct MI { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KI { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct U { [FieldOffset(0)] public MI m; [FieldOffset(0)] public KI k; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public U u; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] i, int size);
        static void Send(params INPUT[] i) => SendInput((uint)i.Length, i, Marshal.SizeOf(typeof(INPUT)));
        static INPUT M(uint f, uint d = 0) => new INPUT { type = 0, u = new U { m = new MI { flags = f, data = d } } };
        static INPUT K(ushort vk, ushort sc, uint f) => new INPUT { type = 1, u = new U { k = new KI { vk = vk, scan = sc, flags = f } } };
        public static Point Last;
        public static void Glide(Point to, Func<bool> stop) {
            var a = Native.Cursor; int n = Math.Max(8, Math.Min(26, (int)(Math.Sqrt((a.X - to.X) * (a.X - to.X) + (a.Y - to.Y) * (a.Y - to.Y)) / 45)));
            for (int i = 1; i <= n && !stop(); i++) { double t = i / (double)n; t = 1 - Math.Pow(1 - t, 3); Last = new Point((int)(a.X + (to.X - a.X) * t), (int)(a.Y + (to.Y - a.Y) * t)); Native.SetCursorPos(Last.X, Last.Y); Thread.Sleep(12); }
        }
        public static void Click(bool twice, bool right) { uint d = right ? 8u : 2u, u = right ? 16u : 4u; Send(M(d), M(u)); if (twice) { Thread.Sleep(70); Send(M(d), M(u)); } }
        public static void Wheel(bool down) { for (int i = 0; i < 4; i++) { Send(M(0x800, unchecked((uint)(down ? -120 : 120)))); Thread.Sleep(40); } }
        public static void Type(string s, Func<bool> stop) { foreach (char c in s) { if (stop()) return; if (c == '\n') { Send(K(13, 0, 0), K(13, 0, 2)); } else Send(K(0, c, 4), K(0, c, 6)); Thread.Sleep(9); } }
        static ushort Vk(string k) {
            k = k.Trim().ToLowerInvariant(); if (k.Length == 1) { char c = char.ToUpperInvariant(k[0]); if (c >= 'A' && c <= 'Z' || c >= '0' && c <= '9') return c; }
            if (k[0] == 'f' && int.TryParse(k.Substring(1), out int f) && f >= 1 && f <= 12) return (ushort)(111 + f);
            switch (k) { case "ctrl": case "control": return 17; case "shift": return 16; case "alt": return 18; case "win": return 91; case "enter": return 13; case "tab": return 9; case "esc": return 27; case "space": return 32; case "backspace": return 8; case "delete": return 46; case "home": return 36; case "end": return 35; case "pageup": return 33; case "pagedown": return 34; case "left": return 37; case "up": return 38; case "right": return 39; case "down": return 40; default: return 0; } }
        public static bool Keys(string combo) { var k = combo.Split('+').Where(x => x.Trim() != "").Select(Vk).ToArray(); if (k.Length == 0 || k.Any(x => x == 0)) return false; foreach (var v in k) Send(K(v, 0, 0)); foreach (var v in k.Reverse()) Send(K(v, 0, 2)); return true; }
    }
}
