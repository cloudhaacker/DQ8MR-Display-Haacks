using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DisplayHaacks
{
    // The Masterpiece Reborn toolkit pieces Display Haacks borrows for its pop-up: its input reader, click tracker, drawing skin, the
    // Misc menu's option list and the Settings screen's own row and scroll-arrow drawing, so the Mods screen looks and
    // behaves exactly like the game's Settings pages.
    // The toolkit marks these "internal": Mono lets the mod implement its ISubScreen, but blocks direct calls, so every
    // piece is looked up by name once and called through reflection.
    internal static class ToolkitUi
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        public static bool Ready;
        private static Type navType, clicksType, skinType;
        private static MethodInfo navRead, navReset, clicksAdd, clicksTake, skinDraw, locM;
        private static MethodInfo drawValues, drawScrollHints, scroll;
        private static FieldInfo optionsField, optionMethod, optionLabel;
        private static ConstructorInfo optionCtor;
        private static readonly Dictionary<string, FieldInfo> skinFields = new Dictionary<string, FieldInfo>();

        // Looks everything up. Returns false (with the missing piece in problem) if the toolkit changed shape.
        public static bool Init(out string problem)
        {
            problem = null;
            try
            {
                navType = Need("DQ8MR.Mods.Toolkit.NavInput");
                clicksType = Need("DQ8MR.Mods.Toolkit.Clicks");
                skinType = Need("DQ8MR.Mods.Toolkit.OverlaySkin");
                Type misc = Need("DQ8MR.Mods.Toolkit.MiscScreen");
                Type option = Need("DQ8MR.Mods.Toolkit.MiscScreen+Option");
                Type settings = Need("DQ8MR.Mods.Toolkit.SettingsScreen");
                navRead = Method(navType, "Read", 4);
                navReset = Method(navType, "Reset", 0);
                clicksAdd = Method(clicksType, "Add", 2);
                clicksTake = Method(clicksType, "Take", 0);
                skinDraw = skinType.GetMethod("Draw", All, null, new[] { typeof(Rect), typeof(Texture2D) }, null);
                if (skinDraw == null) throw new Exception("OverlaySkin.Draw missing");
                locM = Need("DQ8MR.Mods.Toolkit.Loc").GetMethod("M", All, null, new[] { typeof(string) }, null);
                if (locM == null) throw new Exception("Loc.M missing");
                // The Settings screen's own helpers: a row's name and value, the scroll arrows, and the scroll rule.
                drawValues = Method(settings, "DrawValues", 5);
                drawScrollHints = Method(settings, "DrawScrollHints", 6);
                scroll = Method(settings, "Scroll", 3);
                optionsField = misc.GetField("_options", All);
                optionMethod = option.GetField("Method", All);
                optionLabel = option.GetField("Label", All);
                if (optionsField == null || optionMethod == null || optionLabel == null) throw new Exception("MiscScreen options missing");
                foreach (ConstructorInfo c in option.GetConstructors(All))
                {
                    if (c.GetParameters().Length == 3) optionCtor = c;
                }
                if (optionCtor == null) throw new Exception("MiscScreen.Option constructor missing");
                foreach (string name in new[] { "Panel", "Cell", "CellFocus", "Title", "Heading", "Label", "LabelFocus", "TextLeft", "TextRight", "TextLeftDark", "TextRightDark" })
                {
                    FieldInfo f = skinType.GetField(name, All);
                    if (f == null) throw new Exception("OverlaySkin." + name + " missing");
                    skinFields[name] = f;
                }
                // Optional: the dimming layer behind pop-ups. A pop-up still works without it.
                FieldInfo dim = skinType.GetField("Dim", All);
                if (dim != null) skinFields["Dim"] = dim;
                Ready = true;
            }
            catch (Exception e)
            {
                problem = e.Message;
            }
            return Ready;
        }

        private static Type Need(string name)
        {
            Type t = GameApi.Find(name);
            if (t == null) throw new Exception(name + " missing");
            return t;
        }

        private static MethodInfo Method(Type t, string name, int args)
        {
            foreach (MethodInfo m in t.GetMethods(All))
            {
                if (m.Name == name && m.GetParameters().Length == args) return m;
            }
            throw new Exception(t.Name + "." + name + " missing");
        }

        public static object NewNav() { return Activator.CreateInstance(navType, true); }
        public static object NewClicks() { return Activator.CreateInstance(clicksType, true); }

        // Controller, keyboard and mouse wheel, with the toolkit's own key repeat.
        public static void ReadNav(object nav, out int dx, out int dy, out bool confirm, out bool cancel)
        {
            object[] args = { 0, 0, false, false };
            navRead.Invoke(nav, args);
            dx = (int)args[0];
            dy = (int)args[1];
            confirm = (bool)args[2];
            cancel = (bool)args[3];
        }

        public static void ResetNav(object nav) { navReset.Invoke(nav, null); }
        public static void AddClick(object clicks, Rect r, int id) { clicksAdd.Invoke(clicks, new object[] { r, id }); }
        public static int TakeClick(object clicks) { return (int)clicksTake.Invoke(clicks, null); }
        public static void DrawTexture(object skin, Rect r, Texture2D t) { skinDraw.Invoke(skin, new object[] { r, t }); }
        public static Texture2D Texture(object skin, string name) { return (Texture2D)skinFields[name].GetValue(skin); }
        public static Texture2D TextureOrNull(object skin, string name)
        {
            FieldInfo f;
            return skinFields.TryGetValue(name, out f) ? f.GetValue(skin) as Texture2D : null;
        }

        public static GUIStyle Style(object skin, string name) { return (GUIStyle)skinFields[name].GetValue(skin); }

        // A Settings-style row: name on the left, value on the right, both shrunk to fit like the game's own rows.
        public static void DrawValues(Rect r, string name, string value, GUIStyle left, GUIStyle right)
        {
            drawValues.Invoke(null, new object[] { r, name ?? "", value ?? "", left, right });
        }

        // The little up/down arrows the Settings pages show when there are more rows than fit.
        public static void DrawScrollHints(object skin, float panelX, float panelY, int shown, int scrollAt, int count)
        {
            drawScrollHints.Invoke(null, new object[] { skin, panelX, panelY, shown, scrollAt, count });
        }

        // The Settings pages' rule for which row is at the top, so the cursor never leaves the visible rows.
        public static int Scroll(int scrollAt, int cursor, int count) { return (int)scroll.Invoke(null, new object[] { scrollAt, cursor, count }); }

        // The toolkit's translation lookup; returns the text itself when it has no translation.
        public static string Loc(string text)
        {
            try { return (string)locM.Invoke(null, new object[] { text }) ?? text; } catch (Exception) { return text; }
        }

        // Puts a row into the Misc menu just before "Return to Title Screen" (or at the end if that row is not found).
        // Returns false if a row with this label is already there.
        public static bool AddMiscRow(object miscScreen, string label, object screen)
        {
            IList options = (IList)optionsField.GetValue(miscScreen);
            int at = options.Count;
            for (int i = 0; i < options.Count; i++)
            {
                if ((string)optionLabel.GetValue(options[i]) == label) return false;
                if ((string)optionMethod.GetValue(options[i]) == "PressReturnToTitle" && at == options.Count) at = i;
            }
            options.Insert(at, optionCtor.Invoke(new object[] { label, null, screen }));
            return true;
        }
    }
}
