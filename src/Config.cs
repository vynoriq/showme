using System; using System.Collections.Generic; using System.IO; using System.Security.Cryptography; using System.Text; using System.Web.Script.Serialization;
namespace ShowMe {
    public class Config {
        public string Lang = "en", Service = "gemini", Model = "", Url = "http://127.0.0.1:11434/v1", KeyBox = "", Mode = "teach"; public bool Voice = true, Background;
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ShowMe");
        static string F => Path.Combine(Dir, "settings.json");
        public static Config Load() { try { if (File.Exists(F)) return new JavaScriptSerializer().Deserialize<Config>(File.ReadAllText(F)); } catch { } return new Config(); }
        /// <summary>ShowMe.exe --quiet: never speaks, whatever the settings say.</summary>
        public static readonly bool Quiet = Array.IndexOf(Environment.GetCommandLineArgs(), "--quiet") >= 0;
        public void Save() { Directory.CreateDirectory(Dir); File.WriteAllText(F, new JavaScriptSerializer().Serialize(this)); }
        /// <summary>The key is locked with the Windows account and never written as plain text.</summary>
        [ScriptIgnore] public string Key {
            get { try { return KeyBox == "" ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(KeyBox), null, DataProtectionScope.CurrentUser)); } catch { return ""; } }
            set { KeyBox = string.IsNullOrWhiteSpace(value) ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value.Trim()), null, DataProtectionScope.CurrentUser)); } }
        [ScriptIgnore] public bool Ready => Service == "local" ? Model != "" : KeyBox != "";
    }
    public static class Words {
        public static readonly string[] Codes = { "en", "ur", "hi", "ar" };
        public static readonly string[] Names = { "English", "اردو", "हिन्दी", "العربية" };
        public static string Full(string c) => c == "ur" ? "Urdu, in Urdu script" : c == "hi" ? "Hindi, in Devanagari script" : c == "ar" ? "Arabic" : "English";
        public static bool Rtl(string c) => c == "ur" || c == "ar";
        static readonly Dictionary<string, string[]> W = new Dictionary<string, string[]> {
            ["teach"] = new[] { "Teach me", "مجھے سکھاؤ", "मुझे सिखाओ", "علّمني" },
            ["do"] = new[] { "Do it for me", "خود کر دو", "खुद कर दो", "نفّذها لي" },
            ["ask"] = new[] { "What do you want to do?", "آپ کیا کرنا چاہتے ہیں؟", "आप क्या करना चाहते हैं?", "ماذا تريد أن تفعل؟" },
            ["next"] = new[] { "Next", "اگلا", "आगे", "التالي" }, ["stop"] = new[] { "Stop", "روکو", "रोको", "إيقاف" },
            ["yes"] = new[] { "Yes, do it", "ہاں، کرو", "हाँ, करो", "نعم، نفّذ" }, ["no"] = new[] { "No", "نہیں", "नहीं", "لا" },
            ["look"] = new[] { "Looking at your screen", "اسکرین دیکھ رہا ہوں", "स्क्रीन देख रहा हूँ", "أنظر إلى شاشتك" },
            ["hear"] = new[] { "Listening. Press again to finish", "سن رہا ہوں۔ ختم کرنے کے لیے دوبارہ دبائیں", "सुन रहा हूँ। खत्म करने के लिए फिर दबाएँ", "أستمع. اضغط مرة أخرى للإنهاء" },
            ["other"] = new[] { "That was a different place. Let me look again", "وہ دوسری جگہ تھی۔ میں دوبارہ دیکھتا ہوں", "वह दूसरी जगह थी। मैं फिर देखता हूँ", "كان هذا مكاناً آخر. سأنظر من جديد" },
            ["stopped"] = new[] { "Stopped", "رک گیا", "रुक गया", "توقفت" }, ["done"] = new[] { "Done", "ہو گیا", "हो गया", "تم" },
            ["sure"] = new[] { "Please check. Shall I do this?", "دیکھ لیں۔ کیا میں یہ کر دوں؟", "देख लीजिए। क्या मैं यह कर दूँ?", "تحقق من فضلك. هل أنفّذ هذا؟" },
            ["nokey"] = new[] { "Add a free Gemini key in Settings first, or try the demo", "پہلے سیٹنگز میں مفت Gemini key لگائیں، یا ڈیمو آزمائیں", "पहले सेटिंग्स में मुफ़्त Gemini key लगाएँ, या डेमो आज़माएँ", "أضف مفتاح Gemini المجاني في الإعدادات أولاً، أو جرّب العرض" },
            ["watch"] = new[] { "Watching the video. This can take a minute", "ویڈیو دیکھ رہا ہوں۔ اس میں ایک منٹ لگ سکتا ہے", "वीडियो देख रहा हूँ। इसमें एक मिनट लग सकता है", "أشاهد الفيديو. قد يستغرق ذلك دقيقة" },
            ["clip"] = new[] { "In the video", "ویڈیو میں", "वीडियो में", "في الفيديو" },
            ["demo"] = new[] { "Try the demo", "ڈیمو آزمائیں", "डेमो आज़माएँ", "جرّب العرض" },
            ["secret"] = new[] { "This is a password box. Please type it yourself", "یہ پاس ورڈ کا خانہ ہے۔ خود لکھیں", "यह पासवर्ड का बॉक्स है। खुद लिखिए", "هذه خانة كلمة مرور. اكتبها بنفسك" } };
        public static string T(string k, string lang) => W[k][Math.Max(0, Array.IndexOf(Codes, lang))];
    }
}
