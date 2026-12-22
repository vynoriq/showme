using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using System.Windows.Automation;
namespace ShowMe {
    /// <summary>Uses a control through Windows UI Automation instead of the mouse: press, tick, pick, open, fill in.
    /// This works while the person uses another window. Some programs ignore it; then the step needs the mouse.</summary>
    public static class Reach {
        /// <summary>Runs one call with a time limit, because a button that opens a dialog can keep Invoke waiting until the dialog closes.</summary>
        static bool Call(Action a, int ms = 2500) { var t = Task.Run(a); try { return t.Wait(ms) || !t.IsFaulted; } catch { return false; } }
        static T P<T>(AutomationElement e, AutomationPattern p) where T : BasePattern => e != null && e.TryGetCurrentPattern(p, out var o) ? (T)o : null;

        /// <summary>A click without the mouse. Null when this control cannot be used that way.</summary>
        public static string Press(Item i, string act) {
            if (i?.El == null || act != "click") return null; var e = i.El;
            try {
                var ex = P<ExpandCollapsePattern>(e, ExpandCollapsePattern.Pattern);
                if (ex != null && (i.Kind == "dropdown" || i.Kind == "menu" || !i.Can.Contains("invoke")) && ex.Current.ExpandCollapseState != ExpandCollapseState.LeafNode) {
                    bool open = ex.Current.ExpandCollapseState == ExpandCollapseState.Collapsed; if (Call(() => { if (open) ex.Expand(); else ex.Collapse(); })) return open ? "opened it without the mouse" : "closed it without the mouse"; }
                if (i.Kind == "checkbox" || !i.Can.Contains("invoke") && i.Can.Contains("toggle")) { var t = P<TogglePattern>(e, TogglePattern.Pattern); if (t != null && Call(() => t.Toggle())) return "switched it without the mouse"; }
                if (i.Kind == "tab" || i.Kind == "item" || i.Kind == "choice" || i.Kind == "cell" || !i.Can.Contains("invoke")) { var s = P<SelectionItemPattern>(e, SelectionItemPattern.Pattern); if (s != null && Call(() => s.Select())) return "selected it without the mouse"; }
                var v = P<InvokePattern>(e, InvokePattern.Pattern); if (v != null && Call(() => v.Invoke())) return "pressed it without the mouse";
            } catch { }
            return null;
        }

        /// <summary>Puts text into a box without the keyboard. Only into an empty or one-line box, so nothing written by the person is lost.</summary>
        public static string Fill(Item i, string text) {
            if (i?.El == null || i.Secret || !i.Can.Contains("value")) return null;
            try { var v = P<ValuePattern>(i.El, ValuePattern.Pattern); if (v == null || v.Current.IsReadOnly) return null;
                bool big = i.Kind == "document" || i.Box.Height > 90; if (big && (v.Current.Value ?? "") != "") return "the box already has text, and filling it without the keyboard would replace that text, so nothing was typed";
                var hw = new IntPtr(i.El.Current.NativeWindowHandle);   // a classic text box takes its text by a message, which never pulls the window to the front
                if (hw != IntPtr.Zero && Native.Class(hw).IndexOf("edit", StringComparison.OrdinalIgnoreCase) >= 0) { Native.SendMessage(hw, 0x000C, IntPtr.Zero, text); Thread.Sleep(150); return (v.Current.Value ?? "").Contains(text) ? "filled in without the keyboard" : "the box did not take the text"; }
                if (!Call(() => v.SetValue(text))) return null; Thread.Sleep(150); return (v.Current.Value ?? "").Contains(text) ? "filled in without the keyboard" : "the box did not take the text";
            } catch { return null; }
        }

        static string Clean(string s) => (s ?? "").Replace("&", "").Trim();
        static bool Same(string a, string b) => string.Equals(Clean(a), Clean(b), StringComparison.OrdinalIgnoreCase);
        /// <summary>The options of an open list, in this control or in the popup it opened.</summary>
        static List<AutomationElement> Options(AutomationElement box) {
            var all = new List<AutomationElement>(); var c = new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.DataItem));
            try { all.AddRange(box.FindAll(TreeScope.Descendants, c).Cast<AutomationElement>()); } catch { }
            if (all.Count == 0) try {   // XAML and some other lists put the open list in its own popup window
                    var pid = box.Current.ProcessId; foreach (AutomationElement w in AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid)))
                        foreach (AutomationElement p in w.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Window)).Cast<AutomationElement>().Prepend(w))
                            if ((p.Current.ClassName ?? "").Contains("Popup") || p == w && (w.Current.ClassName ?? "").Contains("Popup")) all.AddRange(p.FindAll(TreeScope.Descendants, c).Cast<AutomationElement>());
                } catch { }
            return all; }

        /// <summary>Picks one option in a dropdown: opens it, finds the option even when the list must scroll, selects it, closes it and checks.
        /// With the mouse allowed, the option itself is clicked, which every program understands.</summary>
        public static string Choose(Item box, string option, bool mouse, Func<bool> stop) {
            if (box?.El == null) return "there is no such dropdown on the screen";
            var e = box.El; option = (option ?? "").Trim(); if (option == "") return "no option was given";
            try {
                string Now() { try { var v = P<ValuePattern>(e, ValuePattern.Pattern)?.Current.Value; if (!string.IsNullOrEmpty(v)) return v; var s = P<SelectionPattern>(e, SelectionPattern.Pattern)?.Current.GetSelection(); return s != null && s.Length > 0 ? s[0].Current.Name : ""; } catch { return ""; } }
                if (Same(Now(), option)) return "\"" + option + "\" was already chosen";
                var ex = P<ExpandCollapsePattern>(e, ExpandCollapsePattern.Pattern);
                if (ex != null && ex.Current.ExpandCollapseState == ExpandCollapseState.Collapsed) { Call(() => ex.Expand()); Thread.Sleep(450); }
                else if (ex == null && mouse && Options(e).Count == 0) { var c = new System.Drawing.Point(box.Box.X + box.Box.Width / 2, box.Box.Y + box.Box.Height / 2); Hands.Glide(c, stop); Hands.Click(false, false); Thread.Sleep(450); }
                var list = Options(e); AutomationElement hit = list.FirstOrDefault(o => Same(o.Current.Name, option)) ?? list.FirstOrDefault(o => Clean(o.Current.Name).StartsWith(Clean(option), StringComparison.OrdinalIgnoreCase));
                if (hit == null) { var ic = P<ItemContainerPattern>(e, ItemContainerPattern.Pattern); if (ic != null) try { hit = ic.FindItemByProperty(null, AutomationElement.NameProperty, option); if (hit != null) P<VirtualizedItemPattern>(hit, VirtualizedItemPattern.Pattern)?.Realize(); } catch { } }
                if (hit == null) { var names = list.Select(o => Clean(o.Current.Name)).Where(n => n != "").Distinct().Take(20).ToList(); if (ex != null) Call(() => { if (ex.Current.ExpandCollapseState != ExpandCollapseState.Collapsed) ex.Collapse(); });
                    return "\"" + option + "\" is not in this list" + (names.Count > 0 ? ". It has: " + string.Join(", ", names) : ""); }
                try { P<ScrollItemPattern>(hit, ScrollItemPattern.Pattern)?.ScrollIntoView(); Thread.Sleep(150); } catch { }
                bool clicked = false;
                if (mouse && !stop()) { var r = hit.Current.BoundingRectangle; if (!r.IsEmpty && r.Width > 4) { var p = new System.Drawing.Point((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)); if (Native.WindowFromPoint(new Native.POINT { X = p.X, Y = p.Y }) != IntPtr.Zero) { Hands.Glide(p, stop); if (stop()) return "stopped"; Hands.Click(false, false); clicked = true; } } }
                if (!clicked) { var s = P<SelectionItemPattern>(hit, SelectionItemPattern.Pattern); var iv = P<InvokePattern>(hit, InvokePattern.Pattern); if (s != null) Call(() => s.Select()); else if (iv != null) Call(() => iv.Invoke()); else return "this list can only be used with the mouse"; }
                Thread.Sleep(350); if (ex != null) Call(() => { if (ex.Current.ExpandCollapseState == ExpandCollapseState.Expanded) ex.Collapse(); }); Thread.Sleep(200);
                var now = Now(); return now == "" || Same(now, option) || Clean(now).StartsWith(Clean(option), StringComparison.OrdinalIgnoreCase) ? "chose \"" + option + "\"" + (clicked ? "" : " without the mouse") : "tried to choose \"" + option + "\" but the dropdown shows \"" + now + "\"";
            } catch (ElementNotAvailableException) { return "the dropdown closed or changed"; }
            catch (Exception x) { return "the dropdown did not answer (" + x.GetType().Name + ")"; }
        }
    }
}
