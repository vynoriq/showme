import Foundation

/// The words of the app in English, Urdu, Hindi and Arabic. Same as Config.cs on Windows.
public enum Words {
    public static let codes = ["en", "ur", "hi", "ar"]
    public static let names = ["English", "اردو", "हिन्दी", "العربية"]

    public static func full(_ c: String) -> String {
        switch c {
        case "ur": return "Urdu, in Urdu script"
        case "hi": return "Hindi, in Devanagari script"
        case "ar": return "Arabic"
        default: return "English"
        }
    }

    public static func rtl(_ c: String) -> Bool { c == "ur" || c == "ar" }

    static let w: [String: [String]] = [
        "teach": ["Teach me", "مجھے سکھاؤ", "मुझे सिखाओ", "علّمني"],
        "do": ["Do it for me", "خود کر دو", "खुद कर दो", "نفّذها لي"],
        "ask": ["What do you want to do?", "آپ کیا کرنا چاہتے ہیں؟", "आप क्या करना चाहते हैं?", "ماذا تريد أن تفعل؟"],
        "next": ["Next", "اگلا", "आगे", "التالي"],
        "stop": ["Stop", "روکو", "रोको", "إيقاف"],
        "yes": ["Yes, do it", "ہاں، کرو", "हाँ, करो", "نعم، نفّذ"],
        "no": ["No", "نہیں", "नहीं", "لا"],
        "look": ["Looking at your screen", "اسکرین دیکھ رہا ہوں", "स्क्रीन देख रहा हूँ", "أنظر إلى شاشتك"],
        "hear": ["Listening. Press again to finish", "سن رہا ہوں۔ ختم کرنے کے لیے دوبارہ دبائیں", "सुन रहा हूँ। खत्म करने के लिए फिर दबाएँ", "أستمع. اضغط مرة أخرى للإنهاء"],
        "other": ["That was a different place. Let me look again", "وہ دوسری جگہ تھی۔ میں دوبارہ دیکھتا ہوں", "वह दूसरी जगह थी। मैं फिर देखता हूँ", "كان هذا مكاناً آخر. سأنظر من جديد"],
        "stopped": ["Stopped", "رک گیا", "रुक गया", "توقفت"],
        "done": ["Done", "ہو گیا", "हो गया", "تم"],
        "sure": ["Please check. Shall I do this?", "دیکھ لیں۔ کیا میں یہ کر دوں؟", "देख लीजिए। क्या मैं यह कर दूँ?", "تحقق من فضلك. هل أنفّذ هذا؟"],
        "nokey": ["Add a free Gemini key in Settings first", "پہلے سیٹنگز میں مفت Gemini key لگائیں", "पहले सेटिंग्स में मुफ़्त Gemini key लगाएँ", "أضف مفتاح Gemini المجاني في الإعدادات أولاً"],
        "secret": ["This is a password box. Please type it yourself", "یہ پاس ورڈ کا خانہ ہے۔ خود لکھیں", "यह पासवर्ड का बॉक्स है। खुद लिखिए", "هذه خانة كلمة مرور. اكتبها بنفسك"],
    ]

    public static var keys: [String] { Array(w.keys) }

    public static func t(_ k: String, _ lang: String) -> String {
        guard let row = w[k] else { return k }
        let i = codes.firstIndex(of: lang) ?? 0
        return row[i]
    }
}
