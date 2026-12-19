using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    /// <summary>
    /// The Ground racing front end: main menu (RacingMenu), pause menu (PauseMenu) and free look.
    /// Smoke runs written for the old all-discipline hub still get TitanHub and the old DevPanel,
    /// so the other disciplines keep working and stay tested while they are hidden from players.
    /// </summary>
    internal static class FrontEnd
    {
        internal const string SmokeFlag = "-front-end-smoke";

        internal static bool Legacy => TrialVerification.Active && !TrialVerification.Has(SmokeFlag);

        internal static readonly Color Ink = new(.073f, .049f, .031f);
        internal static readonly Color RowInk = new(.15f, .105f, .064f);
        internal static readonly Color RowSelected = new(.40f, .252f, .087f);
        internal static readonly Color Edge = new(.25f, .17f, .105f);
        internal static readonly Color Disabled = new(.62f, .50f, .35f);
        internal static readonly Color Warning = new(1f, .45f, .30f);

        private static Gamepad Pad => TrialInput.Pad;
        internal static bool Confirm => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Pad?.buttonSouth.wasPressedThisFrame == true;
        internal static bool Back => Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace) ||
            Pad?.buttonEast.wasPressedThisFrame == true;
        internal static bool PausePressed => Input.GetKeyDown(KeyCode.F1) || Pad?.startButton.wasPressedThisFrame == true;
        internal static int Vertical =>
            (Input.GetKeyDown(KeyCode.DownArrow) || Pad?.dpad.down.wasPressedThisFrame == true ? 1 : 0) -
            (Input.GetKeyDown(KeyCode.UpArrow) || Pad?.dpad.up.wasPressedThisFrame == true ? 1 : 0);
        internal static int Horizontal =>
            (Input.GetKeyDown(KeyCode.RightArrow) || Pad?.dpad.right.wasPressedThisFrame == true ? 1 : 0) -
            (Input.GetKeyDown(KeyCode.LeftArrow) || Pad?.dpad.left.wasPressedThisFrame == true ? 1 : 0);

        internal static bool UsingPad => Pad != null;

        internal static string Prompts(bool page) => UsingPad
            ? page ? "CROSS  SELECT     LEFT / RIGHT  CHANGE     CIRCLE  BACK" : "CROSS  SELECT     CIRCLE  BACK"
            : page ? "ENTER  SELECT     LEFT / RIGHT  CHANGE     ESC  BACK" : "ENTER  SELECT     ESC  BACK";

        internal static void Line(float x, float y, float width, string text, int size = 16, Color? color = null) =>
            Label(new Rect(x, y, width, 26), text, size, color ?? RetroConsole.Ivory);

        internal static void Heading(float x, float y, float width, string text, int size = 22) =>
            Title(new Rect(x, y, width, size + 8), text, size, RetroConsole.Amber);
    }

    /// <summary>One row of a menu: a label, an optional value, and what Select and Left / Right do.</summary>
    internal sealed class MenuItem
    {
        internal string Label;
        internal string Value;
        internal Action Select;
        internal Action<int> Change;
        internal bool Enabled = true;
        internal bool Opens;
        internal bool Danger;
        internal string Note;
    }

    /// <summary>A vertical list of MenuItems driven by the D-pad / arrows and the mouse.</summary>
    internal sealed class MenuList
    {
        internal readonly List<MenuItem> Items = new();
        internal int Row;
        internal MenuItem Current => Row >= 0 && Row < Items.Count ? Items[Row] : null;

        internal MenuItem Add(string label, Action select = null, string value = null, Action<int> change = null,
            bool enabled = true)
        {
            var item = new MenuItem { Label = label, Select = select, Value = value, Change = change, Enabled = enabled };
            Items.Add(item);
            return item;
        }

        internal void Clear() => Items.Clear();

        internal int IndexOf(string label) => Items.FindIndex(item => item.Label == label);

        internal void Clamp() => Row = Items.Count == 0 ? 0 : Mathf.Clamp(Row, 0, Items.Count - 1);

        /// <summary>Moves the cursor and runs the row's action. Returns true when an action ran.</summary>
        internal bool Update()
        {
            if (Items.Count == 0)
                return false;
            int move = FrontEnd.Vertical;
            if (move != 0)
                Row = Mathf.Clamp(Row + move, 0, Items.Count - 1);
            MenuItem item = Current;
            if (item == null || !item.Enabled)
                return false;
            int direction = FrontEnd.Horizontal;
            if (direction != 0 && item.Change != null)
            {
                item.Change(direction);
                return true;
            }
            if (FrontEnd.Confirm)
            {
                if (item.Select != null)
                    item.Select();
                else if (item.Change != null)
                    item.Change(1);
                else
                    return false;
                return true;
            }
            return false;
        }

        /// <summary>Draws the rows. With focus false the list is a preview: no cursor, no clicks.</summary>
        internal bool Draw(float x, float y, float width, float height, float step, bool focus, int textSize = 18)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                var rect = new Rect(x, y + i * step, width, height);
                if (DrawRow(rect, Items[i], focus && i == Row, focus, textSize))
                {
                    Row = i;
                    MenuItem item = Items[i];
                    if (item.Select != null) item.Select();
                    else item.Change?.Invoke(Event.current.mousePosition.x < rect.center.x + rect.width * .2f ? -1 : 1);
                    return true;
                }
            }
            return false;
        }

        private static bool DrawRow(Rect rect, MenuItem item, bool selected, bool focus, int textSize)
        {
            bool enabled = item.Enabled;
            RetroConsole.Fill(rect, selected ? RetroConsole.Amber : FrontEnd.Edge);
            RetroConsole.Fill(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2),
                selected ? FrontEnd.RowSelected : FrontEnd.RowInk);
            if (selected)
                RetroConsole.Fill(new Rect(rect.x + 2, rect.y + 2, 4, rect.height - 4), RetroConsole.Amber);

            Color labelColor = !enabled ? FrontEnd.Disabled : item.Danger ? FrontEnd.Warning :
                selected ? RetroConsole.Ivory : RetroConsole.Amber;
            bool hasValue = !string.IsNullOrEmpty(item.Value);
            float labelWidth = hasValue ? rect.width * .5f : rect.width - 44f;
            Label(new Rect(rect.x + 16, rect.y + 1, labelWidth, rect.height - 2), item.Label, textSize, labelColor);
            if (hasValue)
            {
                string value = item.Change != null && selected && enabled ? $"<  {item.Value}  >" : item.Value;
                Label(new Rect(rect.x + rect.width * .5f, rect.y + 1, rect.width * .5f - 14, rect.height - 2), value, textSize,
                    enabled ? selected ? RetroConsole.Amber : RetroConsole.Ivory : FrontEnd.Disabled, TextAnchor.MiddleRight);
            }
            else if (item.Opens)
                Label(new Rect(rect.xMax - 40, rect.y + 1, 26, rect.height - 2), ">", textSize, labelColor, TextAnchor.MiddleRight);

            if (!focus || !enabled)
                return false;
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }
    }
}
