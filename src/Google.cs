using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using System.Net; using System.Net.Http; using System.Net.Sockets; using System.Security.Cryptography; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Threading.Tasks;
namespace ShowMe {
    /// <summary>Sign-in to the person's own Google account with their own OAuth client (Desktop app) from their own Google Cloud project.
    /// No server of ours: the browser sends the code back to this PC (127.0.0.1), and the sign-in is kept locked with Windows (DPAPI).
    /// Gmail can only read and save drafts; it can never send. Calendar, Drive and YouTube are read only.</summary>
    public class GoogleAccount {
        public const string Scopes = "https://www.googleapis.com/auth/gmail.readonly https://www.googleapis.com/auth/gmail.compose https://www.googleapis.com/auth/calendar.readonly https://www.googleapis.com/auth/drive.metadata.readonly https://www.googleapis.com/auth/youtube.readonly";
        readonly Config C; public GoogleAccount(Config c) { C = c; }
        static readonly HttpClient Web = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        static string access = ""; static DateTime until = DateTime.MinValue;
        public bool Ready => C.GoogleId != "" && C.GoogleTokenBox != "";
        static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>Opens Google's sign-in page in the browser and waits up to 5 minutes for the answer on 127.0.0.1.</summary>
        public async Task SignIn(CancellationToken stop) {
            if (C.GoogleId.Trim() == "" || C.GoogleSecret == "") throw new Exception("First paste your Client ID and Client secret.");
            var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); int port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop();
            var redirect = "http://127.0.0.1:" + port + "/"; var http = new HttpListener(); http.Prefixes.Add(redirect); http.Start();
            try {
                var verifier = B64(Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).Concat(Guid.NewGuid().ToByteArray()).ToArray()); string challenge; using (var s = SHA256.Create()) challenge = B64(s.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
                var state = B64(Guid.NewGuid().ToByteArray());
                var url = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline&prompt=consent&code_challenge_method=S256&client_id=" + Uri.EscapeDataString(C.GoogleId.Trim()) + "&redirect_uri=" + Uri.EscapeDataString(redirect) + "&scope=" + Uri.EscapeDataString(Scopes) + "&code_challenge=" + challenge + "&state=" + state;
                Sys.Start(url);
                var wait = http.GetContextAsync(); if (await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(5), stop)) != wait) throw new Exception("No answer from Google within 5 minutes.");
                var ctx = wait.Result; var q = ctx.Request.QueryString; var ok = q["state"] == state && q["code"] != null;
                var page = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>ShowMe</title><body style='font:16px Segoe UI;background:#07080A;color:#E8EAED;display:grid;place-items:center;height:90vh'><div>" + (ok ? "ShowMe is signed in. You can close this tab." : "Sign-in did not finish. You can close this tab and try again.") + "</div>");
                ctx.Response.ContentType = "text/html; charset=utf-8"; ctx.Response.OutputStream.Write(page, 0, page.Length); ctx.Response.Close();
                if (!ok) throw new Exception(q["error"] == "access_denied" ? "You did not allow it." : "Sign-in did not finish.");
                var t = await Token(new Dictionary<string, string> { ["grant_type"] = "authorization_code", ["code"] = q["code"], ["code_verifier"] = verifier, ["redirect_uri"] = redirect });
                C.GoogleToken = Skills.Str(t, "refresh_token"); C.Save();
                try { C.GoogleEmail = Skills.Str(await Get("https://gmail.googleapis.com/gmail/v1/users/me/profile"), "emailAddress"); C.Save(); } catch { }
                Skills.Log("google", "Signed in" + (C.GoogleEmail != "" ? " as " + C.GoogleEmail : ""));
            } finally { http.Close(); } }
        public async Task SignOut() { var r = C.GoogleToken; C.GoogleTokenBox = ""; C.GoogleEmail = ""; C.Save(); access = ""; until = DateTime.MinValue; Skills.Log("google", "Signed out");
            if (r != "") try { await Web.PostAsync("https://oauth2.googleapis.com/revoke", new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = r })); } catch { } }

        async Task<Dictionary<string, object>> Token(Dictionary<string, string> f) {
            f["client_id"] = C.GoogleId.Trim(); f["client_secret"] = C.GoogleSecret;
            var r = await Web.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(f)); var s = await r.Content.ReadAsStringAsync(); var d = Skills.Json(s);
            if (!r.IsSuccessStatusCode) { if (s.Contains("invalid_grant")) { C.GoogleTokenBox = ""; C.Save(); throw new Exception("Google ended the sign-in. Please sign in again in Settings."); } throw new Exception("Google did not accept the Client ID or secret (" + Skills.Str(d, "error") + ")."); }
            access = Skills.Str(d, "access_token"); until = DateTime.Now.AddSeconds(Convert.ToInt32(Skills.At(d, "expires_in") ?? 3000) - 120); return d; }
        async Task<string> Access() { if (access != "" && DateTime.Now < until) return access; await Token(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = C.GoogleToken }); return access; }
        public async Task<Dictionary<string, object>> Get(string url) => await Call(HttpMethod.Get, url, null);
        public async Task<Dictionary<string, object>> Call(HttpMethod how, string url, object body) {
            var m = new HttpRequestMessage(how, url); m.Headers.TryAddWithoutValidation("Authorization", "Bearer " + await Access());
            if (body != null) m.Content = new StringContent(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(body), Encoding.UTF8, "application/json");
            var r = await Web.SendAsync(m); var s = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) { var why = Skills.Str(Skills.Json(s), "error", "message"); throw new Exception((int)r.StatusCode == 403 && why.Contains("not been used") ? "This Google API is not turned on in your Google Cloud project. Open the link in the error page and press Enable: " + Short(why) : "Google said: " + Short(why == "" ? r.StatusCode.ToString() : why)); }
            return s.Trim() == "" ? new Dictionary<string, object>() : Skills.Json(s); }
        static string Short(string s) => s.Length > 160 ? s.Substring(0, 160) + "…" : s;
    }

    public partial class Skills {
        GoogleAccount google; public GoogleAccount Google => google ?? (google = new GoogleAccount(C));
        static string Rfc(DateTime t) => new DateTimeOffset(t).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        async Task<bool> Account(string skill, string act, string arg) {
            if (!Google.Ready) { await Tell("Sign in to Google first: main window → Settings → Google account. It uses your own Google Cloud project, so nothing goes through us.", false); OpenMain("settings"); return true; }
            switch (skill) {
                case "gmail": {
                    if (act == "draft") {
                        var to = arg.Split('|')[0].Trim().TrimEnd('.', ','); var about = arg.Split('|').Length > 1 ? arg.Split('|')[1].Trim() : ""; if (about == "") about = "a short hello";
                        string subject = Cap(Short(about, 70)), text = Cap(about) + ".";
                        if (C.Ready) { try { var w = (await new Brain(C).Write("Write a short, polite email. First line: the subject only. Then an empty line. Then the body, 2 to 5 sentences, no signature name. Language: " + Words.Full(C.Lang) + ". Use only what the person said; never invent facts, prices or dates.", "Email to " + to + " about: " + about, CancellationToken.None)).Trim(); var parts = w.Split(new[] { "\n" }, 2, StringSplitOptions.None); if (parts.Length == 2 && parts[1].Trim() != "") { subject = Regex.Replace(parts[0], @"^(subject:\s*)", "", RegexOptions.IgnoreCase).Trim(); text = parts[1].Trim(); } } catch { } }
                        if (!await Sure("Save a Gmail draft to " + to + "?  Subject: “" + subject + "”. It will NOT be sent; you send it yourself.")) { await Tell("OK, no draft.", false); Log("gmail", "Draft declined"); return true; }
                        if (Dry) { await Done("gmail", "Test: draft to " + to); return true; }
                        var raw = "To: " + to + "\r\nSubject: =?UTF-8?B?" + Convert.ToBase64String(Encoding.UTF8.GetBytes(subject)) + "?=\r\nMIME-Version: 1.0\r\nContent-Type: text/plain; charset=UTF-8\r\nContent-Transfer-Encoding: base64\r\n\r\n" + Convert.ToBase64String(Encoding.UTF8.GetBytes(text), Base64FormattingOptions.InsertLineBreaks);
                        await Google.Call(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/drafts", new { message = new { raw = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw)).TrimEnd('=').Replace('+', '-').Replace('/', '_') } });
                        Keep("gmail", new[] { new Answer { Title = "Draft to " + to + ": " + subject, Text = text, Url = "https://mail.google.com/mail/u/0/#drafts" } }); await Done("gmail", "Saved a draft to " + to + " (not sent)", "The draft is in Gmail. Open it there to read and send it."); return true; }
                    var q = arg.Trim(); if (q == "") q = "in:inbox newer_than:2d"; await Busy("Checking Gmail");
                    var ids = Arr(await Google.Get("https://gmail.googleapis.com/gmail/v1/users/me/messages?maxResults=6&q=" + Esc(q)), "messages");
                    if (ids.Count == 0) { await Tell("No mail found" + (arg == "" ? " in the last 2 days." : " for “" + arg + "”."), false); return true; }
                    var list = new List<Answer>();
                    foreach (var i in ids) { var m = await Google.Get("https://gmail.googleapis.com/gmail/v1/users/me/messages/" + Str(i, "id") + "?format=metadata&metadataHeaders=From&metadataHeaders=Subject&metadataHeaders=Date"); string H(string n) => Arr(m, "payload", "headers").Where(h => Str(h, "name").Equals(n, StringComparison.OrdinalIgnoreCase)).Select(h => Str(h, "value")).FirstOrDefault() ?? "";
                        list.Add(new Answer { Title = Regex.Replace(H("From"), @"\s*<.*>$", "").Trim('"') + ": " + H("Subject"), Text = WebUtility.HtmlDecode(Str(m, "snippet")), Url = "https://mail.google.com/mail/u/0/#inbox/" + Str(m, "threadId") }); }
                    Keep("gmail", list); await Show("gmail", list.Count + " mail" + (list.Count == 1 ? "" : "s") + ": " + string.Join("   ·   ", list.Take(3).Select(a => Short(a.Title, 70))) + "   (more: main window → Answers)", list.Count + " mails. The newest is from " + list[0].Title.Split(':')[0], "Gmail: " + list.Count + " found"); return true; }
                case "calendar": {
                    DateTime a = DateTime.Today, b = a.AddDays(1); if (arg == "tomorrow") { a = a.AddDays(1); b = a.AddDays(1); } else if (arg == "this week") { b = a.AddDays(7 - ((int)a.DayOfWeek + 6) % 7); } else if (arg == "next week") { a = a.AddDays(7 - ((int)a.DayOfWeek + 6) % 7); b = a.AddDays(7); }
                    await Busy("Checking your calendar");
                    var ev = Arr(await Google.Get("https://www.googleapis.com/calendar/v3/calendars/primary/events?singleEvents=true&orderBy=startTime&maxResults=15&timeMin=" + Esc(Rfc(arg == "today" ? DateTime.Now : a)) + "&timeMax=" + Esc(Rfc(b))), "items");
                    var list = ev.Select(e => { var s = Str(e, "start", "dateTime"); DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var st); var when = s == "" ? "All day " + (DateTime.TryParse(Str(e, "start", "date"), out var dd) ? dd.ToString("ddd d") : "") : (arg == "today" || arg == "tomorrow" ? st.ToString("h:mm tt", CultureInfo.InvariantCulture) : st.ToString("ddd h:mm tt", CultureInfo.InvariantCulture)); return new Answer { Title = when + "  " + (Str(e, "summary") == "" ? "(no title)" : Str(e, "summary")), Text = Str(e, "location"), Url = Str(e, "htmlLink") }; }).ToList();
                    var label = arg == "today" ? "the rest of today" : arg; if (list.Count == 0) { await Tell("Nothing on your calendar for " + label + ".", false); Say("Nothing on your calendar for " + label + "."); return true; }
                    Keep("calendar", list); await Show("calendar", Cap(label) + ": " + string.Join("   ·   ", list.Take(4).Select(x => x.Title)), list.Count + " on your calendar. First: " + list[0].Title, "Calendar " + arg + ": " + list.Count); return true; }
                case "drive": {
                    await Busy("Searching your Drive"); var q = "name contains '" + arg.Replace("\\", "\\\\").Replace("'", "\\'") + "' and trashed = false";
                    var files = Arr(await Google.Get("https://www.googleapis.com/drive/v3/files?pageSize=8&orderBy=modifiedTime%20desc&fields=files(name,webViewLink,modifiedTime)&q=" + Esc(q)), "files");
                    if (files.Count == 0) { await Tell("Nothing in your Drive called “" + arg + "”.", false); return true; }
                    var list = files.Select(f => new Answer { Title = Str(f, "name"), Text = DateTime.TryParse(Str(f, "modifiedTime"), out var d) ? "Changed " + d.ToString("d MMM yyyy") : "", Url = Str(f, "webViewLink") }).ToList();
                    Keep("drive", list); if (act == "find" && list.Count >= 1 && !Dry) Sys.Start(list[0].Url);
                    await Show("drive", "Found " + list.Count + ": " + string.Join("   ·   ", list.Take(4).Select(x => x.Title)) + ". The first is open in your browser.", "Opening " + list[0].Title, "Drive " + arg + ": " + list.Count); return true; }
                case "channel": {
                    await Busy("Checking your channel"); var c = At(await Google.Get("https://www.googleapis.com/youtube/v3/channels?part=snippet,statistics&mine=true"), "items", 0);
                    if (c == null) { await Tell("This Google account has no YouTube channel.", false); return true; }
                    string N(string k) => long.TryParse(Str(c, "statistics", k), out var v) ? v.ToString("N0") : "hidden";
                    var line = Str(c, "snippet", "title") + ": " + N("subscriberCount") + " subscribers, " + N("viewCount") + " views, " + N("videoCount") + " videos";
                    Keep("channel", new[] { new Answer { Title = Str(c, "snippet", "title"), Text = line, Url = "https://studio.youtube.com" } }); await Show("channel", line, line, "Channel stats"); return true; }
            }
            return false; }
    }
}
