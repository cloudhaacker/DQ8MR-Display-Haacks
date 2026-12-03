using System;
using MelonLoader;
using UnityEngine;

namespace DisplayHaacks
{
    // "Keep this display?" after a display change, drawn over the Settings screen in the toolkit's own pop-up style
    // (the same panel, buttons and sizes as Mod Haacks' and the Save Manager's pop-ups).
    //   Keep     the new display stays.
    //   Go back  the old display comes back. Back does the same. The cursor starts here.
    // With no answer within Seconds, the old display comes back by itself. That is what rescues a black or unreadable
    // screen: the player doesn't have to see or press anything.
    internal static class KeepPopup
    {
        public const float Seconds = 15f;
        private const float CanvasW = 1280f, CanvasH = 720f;
        private const float PopW = 560f, PopItemH = 60f, PopItemStep = 68f;
        private const int ClickBase = 2000;
        private static readonly string[] Items = { "Keep", "Go back" };

        private static bool ui;
        private static object nav, clicks;
        private static GUIStyle textStyle, itemStyle, itemDark;
        private static string toText, fromText;
        private static Action onKeep;
        private static Action<string> onRevert;
        private static float deadline;
        private static int cursor;
        private static float openedAt;
        private const float IgnoreInputFor = 0.5f; // a press still held from Confirm, or mashed blindly, doesn't count

        public static bool IsOpen { get; private set; }

        // The pop-up's own click tracker (the rows behind it are kept from registering while it's open).
        public static bool Owns(object clickTracker) { return clickTracker != null && clickTracker == clicks; }

        public static bool Init(out string problem)
        {
            ui = ToolkitUi.Init(out problem);
            if (ui)
            {
                nav = ToolkitUi.NewNav();
                clicks = ToolkitUi.NewClicks();
            }
            return ui;
        }

        public static void Open(string to, string from, Action keep, Action<string> revert)
        {
            toText = to;
            fromText = from;
            onKeep = keep;
            onRevert = revert;
            // The cursor starts on Go back: a player who can't see the screen and presses Confirm gets the old display.
            cursor = 1;
            openedAt = Platform.Now();
            deadline = Platform.Now() + Seconds;
            IsOpen = true;
            if (ui)
            {
                // The Confirm that applied the change must not also press Keep.
                try { ToolkitUi.ResetNav(nav); ToolkitUi.TakeClick(clicks); } catch (Exception) { }
            }
            VideoRows.Log("pop-up: Keep this display? " + to + " [Keep | Go back], going back to " + from + " in " + Seconds + " s without an answer");
        }

        public static void Tick()
        {
            if (!IsOpen || !ui) return;
            int click = ToolkitUi.TakeClick(clicks);
            int dx, dy;
            bool confirm, cancel;
            ToolkitUi.ReadNav(nav, out dx, out dy, out confirm, out cancel);
            if (Platform.Now() - openedAt < IgnoreInputFor) return;
            if (click >= ClickBase && click < ClickBase + Items.Length)
            {
                cursor = click - ClickBase;
                confirm = true;
            }
            if (cancel)
            {
                Close(false, "Back pressed");
                return;
            }
            if (dy != 0) cursor = (cursor + dy + Items.Length) % Items.Length;
            if (dx != 0) cursor = (cursor + dx + Items.Length) % Items.Length;
            if (confirm) Close(cursor == 0, "Go back chosen");
        }

        // Every frame, from the mod's OnUpdate, so it runs even if Settings stopped drawing or the screen is black.
        public static void Countdown()
        {
            if (IsOpen && Platform.Now() >= deadline) Close(false, "no answer in " + Seconds + " s");
        }

        public static void CloseAsRevert(string why)
        {
            if (IsOpen) Close(false, why);
        }

        private static void Close(bool keep, string why)
        {
            IsOpen = false;
            VideoRows.Log("pop-up: " + (keep ? "Keep" : "Go back (" + why + ")"));
            try
            {
                if (keep) { if (onKeep != null) onKeep(); }
                else if (onRevert != null) onRevert(why);
            }
            catch (Exception e)
            {
                VideoRows.Log("display pop-up action failed: " + e.Message);
            }
        }

        public static void Draw(object k)
        {
            if (!IsOpen || !ui) return;
            try
            {
                if (textStyle == null)
                {
                    textStyle = new GUIStyle(ToolkitUi.Style(k, "TextLeft"));
                    textStyle.fontSize = 19;
                    textStyle.alignment = TextAnchor.UpperCenter;
                    textStyle.wordWrap = true;
                    itemStyle = new GUIStyle(ToolkitUi.Style(k, "TextLeft"));
                    itemStyle.fontSize = 22;
                    itemStyle.alignment = TextAnchor.MiddleCenter;
                    itemDark = new GUIStyle(ToolkitUi.Style(k, "TextLeftDark"));
                    itemDark.fontSize = 22;
                    itemDark.alignment = TextAnchor.MiddleCenter;
                }
                int left = Mathf.Max(0, Mathf.CeilToInt(deadline - Platform.Now()));
                string text = ToolkitUi.Loc("Keep this display?") + "\n\n" + toText + "\n\n" + "Going back to " + fromText + " in " + left + " s.";
                float textH = textStyle.CalcHeight(new GUIContent(text), PopW - 60f) + 16f;
                float h = 40f + textH + Items.Length * PopItemStep + 16f;
                float x = (CanvasW - PopW) / 2f;
                float y = (CanvasH - h) / 2f;
                Texture2D dim = ToolkitUi.TextureOrNull(k, "Dim");
                if (dim != null) ToolkitUi.DrawTexture(k, new Rect(-200f, -200f, 1680f, 1120f), dim);
                ToolkitUi.DrawTexture(k, new Rect(x, y, PopW, h), ToolkitUi.Texture(k, "Panel"));
                GUI.Label(new Rect(x + 30f, y + 28f, PopW - 60f, textH), text, textStyle);
                Texture2D cell = ToolkitUi.Texture(k, "Cell"), cellFocus = ToolkitUi.Texture(k, "CellFocus");
                float iy = y + 28f + textH;
                for (int i = 0; i < Items.Length; i++)
                {
                    Rect r = new Rect(x + 40f, iy + i * PopItemStep, PopW - 80f, PopItemH);
                    ToolkitUi.AddClick(clicks, r, ClickBase + i);
                    bool focus = i == cursor;
                    ToolkitUi.DrawTexture(k, r, focus ? cellFocus : cell);
                    GUI.Label(r, ToolkitUi.Loc(Items[i]), focus ? itemDark : itemStyle);
                }
            }
            catch (Exception e)
            {
                // Drawing must never stop the countdown; the change still goes back by itself.
                VideoRows.Log("Keep pop-up could not be drawn: " + e.Message);
                ui = false;
            }
        }
    }
}
