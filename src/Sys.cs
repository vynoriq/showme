using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text.RegularExpressions;
namespace ShowMe {
    /// <summary>What Windows itself can do without any AI: apps, windows, sound, power, pictures of the screen and files.</summary>
    public static class Sys {
        // ---- sound: media keys and the volume of the default speakers
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        public static void Key(byte vk) { keybd_event(vk, 0, 1, UIntPtr.Zero); keybd_event(vk, 0, 3, UIntPtr.Zero); }
        public const byte PlayPause = 0xB3, NextTrack = 0xB0, PrevTrack = 0xB1;

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { int NotUsed(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume {
            int RegisterControlChangeNotify(IntPtr p); int UnregisterControlChangeNotify(IntPtr p); int GetChannelCount(out uint n);
            int SetMasterVolumeLevel(float db, ref Guid ctx); int SetMasterVolumeLevelScalar(float level, ref Guid ctx); int GetMasterVolumeLevel(out float db); int GetMasterVolumeLevelScalar(out float level);
            int SetChannelVolumeLevel(uint c, float db, ref Guid ctx); int SetChannelVolumeLevelScalar(uint c, float l, ref Guid ctx); int GetChannelVolumeLevel(uint c, out float db); int GetChannelVolumeLevelScalar(uint c, out float l);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx); int GetMute(out bool mute); }
        static IAudioEndpointVolume Speakers() {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumerator(); Marshal.ThrowExceptionForHR(en.GetDefaultAudioEndpoint(0, 1, out var dev));
            var iid = typeof(IAudioEndpointVolume).GUID; Marshal.ThrowExceptionForHR(dev.Activate(ref iid, 23, IntPtr.Zero, out var o)); return (IAudioEndpointVolume)o; }
        /// <summary>The volume from 0 to 100, or -1 when there are no speakers.</summary>
        public static int Volume { get { try { Speakers().GetMasterVolumeLevelScalar(out var v); return (int)Math.Round(v * 100); } catch { return -1; } }
            set { var g = Guid.Empty; var s = Speakers(); s.SetMute(false, ref g); s.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, value)) / 100f, ref g); } }
        public static void Mute(bool on) { var g = Guid.Empty; Speakers().SetMute(on, ref g); }

        // ---- power
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool wakeOff);
        public static void Lock() => LockWorkStation();
        public static void Sleep() => SetSuspendState(false, false, false);
        /// <summary>Shut down or restart after 40 seconds, so there is time to change one's mind ("cancel shutdown").</summary>
        public static void Shutdown(bool restart) => Run("shutdown.exe", (restart ? "/r" : "/s") + " /t 40");
        public static void CancelShutdown() => Run("shutdown.exe", "/a");
        static void Run(string exe, string args) => Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false })?.Dispose();

        // ---- windows
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        public static IntPtr Foreground => GetForegroundWindow();
        static string ProcName(IntPtr h) { try { Native.GetWindowThreadProcessId(h, out uint p); using (var x = Process.GetProcessById((int)p)) return x.ProcessName; } catch { return ""; } }
        static bool Mine(IntPtr h) { Native.GetWindowThreadProcessId(h, out uint p); return p == (uint)Process.GetCurrentProcess().Id; }
        /// <summary>A normal top-level window: visible, with a title, not a tool window, not ShowMe itself.</summary>
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        /// <summary>Store apps keep hidden ("cloaked") copies of their windows; those are not real windows.</summary>
        static bool Cloaked(IntPtr h) => DwmGetWindowAttribute(h, 14, out int c, 4) == 0 && c != 0;
        public static bool Normal(IntPtr h) => h != IntPtr.Zero && Native.IsWindowVisible(h) && !Cloaked(h) && Native.Title(h).Trim() != "" && GetWindow(h, 4) == IntPtr.Zero && (GetWindowLong(h, -20) & 0x80) == 0 && !Mine(h) && Native.Class(h) != "Shell_TrayWnd" && Native.Class(h) != "Progman";
        public static List<(IntPtr h, string title, string app)> Windows() { var all = new List<(IntPtr, string, string)>(); Native.EnumWindows((h, l) => { if (Normal(h)) all.Add((h, Native.Title(h), ProcName(h))); return true; }, IntPtr.Zero); return all; }
        /// <summary>The window whose title or program name best matches the words; empty words mean the last window the person used.</summary>
        public static IntPtr FindWindow(string words, IntPtr last) {
            words = (words ?? "").Trim(); if (words == "" || Regex.IsMatch(words, @"^(this|that|the|current|my)?\s*(window|app|program|one)?$", RegexOptions.IgnoreCase)) return Normal(last) ? last : IntPtr.Zero;
            var w = Regex.Replace(words, @"\b(the|window|app|program)\b", " ", RegexOptions.IgnoreCase).Trim(); if (w == "") return Normal(last) ? last : IntPtr.Zero;
            var hit = Windows().Select(x => (x.h, score: Score(x.title + " " + x.app, w))).Where(x => x.score > 0).OrderByDescending(x => x.score).FirstOrDefault(); return hit.h; }
        public static string WindowName(IntPtr h) { var t = Native.Title(h); return t.Length > 50 ? t.Substring(0, 50) + "…" : t; }
        public static void Minimise(IntPtr h) => ShowWindow(h, 6);
        public static void Maximise(IntPtr h) { ShowWindow(h, 3); SetForegroundWindow(h); }
        public static void Restore(IntPtr h) { ShowWindow(h, IsIconic(h) ? 9 : 5); SetForegroundWindow(h); }
        /// <summary>Asks the window to close, as its own close button does; the program may still ask to save.</summary>
        public static void Close(IntPtr h) => PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero);
        public static void Snap(IntPtr h, bool left) {
            if (IsIconic(h)) ShowWindow(h, 9); else ShowWindow(h, 1); Native.GetWindowRect(h, out var r); var b = r.Box; var a = Native.WorkArea(new System.Drawing.Point(b.X + b.Width / 2, b.Y + b.Height / 2));
            Native.SetWindowPos(h, IntPtr.Zero, left ? a.X : a.X + a.Width / 2, a.Y, a.Width / 2, a.Height, 0x0044); SetForegroundWindow(h); }

        // ---- apps and sites
        /// <summary>Every app in the Start menu (also Store apps), by name, with how to start it.</summary>
        public static List<(string name, string start)> Apps() {
            var list = new List<(string, string)>();
            try { var t = Type.GetTypeFromProgID("Shell.Application"); dynamic sh = Activator.CreateInstance(t); dynamic f = sh.NameSpace("shell:AppsFolder"); foreach (dynamic i in f.Items()) { string n = i.Name, p = i.Path; if (!string.IsNullOrWhiteSpace(n) && !string.IsNullOrWhiteSpace(p)) list.Add((n, "shell:AppsFolder\\" + p)); } } catch { }
            if (list.Count == 0) foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), Environment.GetFolderPath(Environment.SpecialFolder.StartMenu) })
                    try { foreach (var l in Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories)) list.Add((Path.GetFileNameWithoutExtension(l), l)); } catch { }
            return list; }
        static readonly Dictionary<string, string> Short = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["calculator"] = "calc", ["notepad"] = "notepad", ["paint"] = "mspaint", ["cmd"] = "cmd", ["explorer"] = "explorer", ["file explorer"] = "explorer", ["task manager"] = "taskmgr", ["settings"] = "ms-settings:", ["control panel"] = "control", ["snipping tool"] = "ms-screenclip:" };
        /// <summary>Finds an installed app by its name; returns its name and how to start it, or null.</summary>
        public static (string name, string start)? FindApp(string words) {
            words = words.Trim(); if (words == "") return null;
            var best = Apps().Select(a => (a, s: Score(a.name, words) + (a.name.Equals(words, StringComparison.OrdinalIgnoreCase) ? 50 : 0) - a.name.Length / 40.0)).Where(x => x.s >= 10).OrderByDescending(x => x.s).FirstOrDefault();
            if (best.s > 0) return best.a; if (Short.TryGetValue(words, out var c)) return (words, c); return null; }
        public static void Start(string start) => Process.Start(start.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ? new ProcessStartInfo("explorer.exe", "\"" + start + "\"") : new ProcessStartInfo(start) { UseShellExecute = true })?.Dispose();
        static readonly Dictionary<string, string> Sites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["youtube"] = "https://www.youtube.com", ["google"] = "https://www.google.com", ["gmail"] = "https://mail.google.com", ["maps"] = "https://maps.google.com", ["google maps"] = "https://maps.google.com", ["wikipedia"] = "https://www.wikipedia.org", ["github"] = "https://github.com", ["facebook"] = "https://www.facebook.com", ["instagram"] = "https://www.instagram.com", ["whatsapp web"] = "https://web.whatsapp.com", ["linkedin"] = "https://www.linkedin.com", ["x"] = "https://x.com", ["twitter"] = "https://x.com", ["chatgpt"] = "https://chatgpt.com", ["gemini"] = "https://gemini.google.com", ["drive"] = "https://drive.google.com", ["google drive"] = "https://drive.google.com", ["outlook"] = "https://outlook.live.com", ["netflix"] = "https://www.netflix.com", ["amazon"] = "https://www.amazon.com" };
        /// <summary>A web address for words like "youtube.com" or "youtube", or null.</summary>
        public static string Site(string words, bool wantSite) {
            words = words.Trim().TrimEnd('.', '/'); var m = Regex.Match(words, @"^(https?://)?([\w-]+(\.[\w-]+)*\.[a-z]{2,})(/\S*)?$", RegexOptions.IgnoreCase); if (m.Success) return (m.Groups[1].Value == "" ? "https://" : "") + words;
            var w = Regex.Replace(words, @"\s*(website|site|web ?page|\.com)$", "", RegexOptions.IgnoreCase).Trim(); if (Sites.TryGetValue(w, out var u) && (wantSite || !(FindApp(w) is var a && a != null))) return u; return null; }

        // ---- a picture of the whole screen
        [DllImport("user32.dll", EntryPoint = "GetSystemMetrics")] static extern int Metric(int i);
        public static string Screenshot() {
            var all = new System.Drawing.Rectangle(Metric(76), Metric(77), Metric(78), Metric(79)); var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ShowMe"); Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".png");
            using (var b = new System.Drawing.Bitmap(all.Width, all.Height)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(all.X, all.Y, 0, 0, all.Size); b.Save(path, System.Drawing.Imaging.ImageFormat.Png); }
            return path; }

        // ---- files in the person's own folders
        public static readonly string[] Places = { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) };
        /// <summary>Files in Desktop, Documents, Downloads, Pictures, Videos and Music whose names match the words, newest first. Only names are read, never what is inside.</summary>
        public static List<FileInfo> FindFiles(string words, int most = 20, string[] roots = null) {
            var w = Words_(words); if (w.Length == 0) return new List<FileInfo>(); var hits = new List<(FileInfo f, double s)>(); int seen = 0;
            foreach (var root in roots ?? Places) { if (!Directory.Exists(root)) continue; var stack = new Stack<(string, int)>(); stack.Push((root, 0));
                while (stack.Count > 0 && seen < 60000) { var (d, depth) = stack.Pop(); try { foreach (var f in Directory.EnumerateFiles(d)) { seen++; var n = Path.GetFileName(f); var s = Score(n, words); if (s > 0) hits.Add((new FileInfo(f), s)); } if (depth < 6) foreach (var s in Directory.EnumerateDirectories(d)) { var n = Path.GetFileName(s); if (!n.StartsWith(".") && !n.Equals("node_modules", StringComparison.OrdinalIgnoreCase) && (new DirectoryInfo(s).Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0) stack.Push((s, depth + 1)); } } catch { } } }
            return hits.OrderByDescending(h => h.s).ThenByDescending(h => h.f.LastWriteTime).Take(most).Select(h => h.f).ToList(); }

        // ---- matching words
        static readonly HashSet<string> Small = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "the", "a", "an", "my", "of", "for", "to", "file", "files", "from", "last", "week", "this", "that", "please", "app", "folder", "in", "on", "me", "called", "named" };
        static string[] Words_(string s) => Regex.Split((s ?? "").ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(x => x.Length > 0 && !Small.Contains(x)).ToArray();
        /// <summary>How well a name fits the words: every word must be in it; whole words and early places count more.</summary>
        public static double Score(string name, string words) {
            var w = Words_(words); if (w.Length == 0) return 0; var n = (name ?? "").ToLowerInvariant(); var parts = Regex.Split(n, @"[^\p{L}\p{N}]+"); double s = 0;
            foreach (var x in w) { int i = n.IndexOf(x, StringComparison.Ordinal); if (i < 0) return 0; s += 10 + (parts.Contains(x) ? 8 : 0) + (i == 0 ? 4 : 0); } return s; }
    }
}
