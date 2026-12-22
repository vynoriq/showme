using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Text.RegularExpressions; using System.Web.Script.Serialization;
namespace ShowMe {
    /// <summary>Lessons that work without any AI or internet. Each one is a small JSON file in the lessons folder.</summary>
    public class LessonStep { public string find = "", auto = "", kind = "", act = "", text = "", orKey = "", name = "", app = ""; public double rx, ry; public int t = -1; public string step = ""; public bool setup, risky; public Dictionary<string, string> say = new Dictionary<string, string>(); }
    public class Lesson {
        public string id = "", video = "", goal = ""; public int showme; public Dictionary<string, string> title = new Dictionary<string, string>(); public List<LessonStep> steps = new List<LessonStep>();
        public static string In(Dictionary<string, string> d, string lang) => d.TryGetValue(lang, out var s) ? s : d.TryGetValue("en", out s) ? s : "";
        public static List<Lesson> All() {
            var l = new List<Lesson>(); var j = new JavaScriptSerializer(); var a = Assembly.GetExecutingAssembly();
            foreach (var n in a.GetManifestResourceNames().Where(x => x.EndsWith(".lesson.json"))) using (var r = new StreamReader(a.GetManifestResourceStream(n))) try { l.Add(j.Deserialize<Lesson>(r.ReadToEnd())); } catch { }
            var dir = Path.Combine(Path.GetDirectoryName(a.Location), "lessons");
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.json")) try { var x = j.Deserialize<Lesson>(File.ReadAllText(f)); l.RemoveAll(y => y.id == x.id); l.Add(x); } catch { }
            return l;
        }
        public static Item Find(LessonStep s, Shot shot) { if (s.auto != "") { var a = shot.Items.FirstOrDefault(i => i.Auto == s.auto); if (a != null || s.find == "") return a; } if (s.find == "") return null; try { return shot.Items.Where(i => (s.kind == "" || i.Kind == s.kind) && Regex.IsMatch(i.Name, s.find, RegexOptions.IgnoreCase)).OrderBy(i => i.Name.Length).FirstOrDefault(); } catch { return null; } }
    }
}
