using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LilYpsi.Core
{
    /// <summary>
    /// Every button of the game in one place, made with Unity's Input System. Game code asks for an action,
    /// such as Use, and never for a key. To add a key, a controller button or a touch button, add it here.
    /// </summary>
    public static class Controls
    {
        // Driving and walking. Off while a menu is open.
        static readonly InputActionMap play = new("Play");
        // Always on.
        static readonly InputActionMap menu = new("Menu");

        public static readonly InputAction Gas = Axis("Gas", "s", "w", "downArrow", "upArrow", "leftTrigger", "rightTrigger");
        public static readonly InputAction Steer = Axis("Steer", "a", "d", "leftArrow", "rightArrow", "leftStick/left", "leftStick/right");
        public static readonly InputAction Brake = Button(play, "Brake", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        public static readonly InputAction Walk = Axis("Walk", "s", "w", "downArrow", "upArrow", "leftStick/down", "leftStick/up");
        public static readonly InputAction Turn = Axis("Turn", "a", "d", "leftArrow", "rightArrow", "leftStick/left", "leftStick/right");
        public static readonly InputAction Run = Button(play, "Run", "<Keyboard>/shift", "<Gamepad>/rightShoulder");
        public static readonly InputAction Jump = Button(play, "Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        /// <summary>E: get in, get out, take the bus.</summary>
        public static readonly InputAction Use = Button(play, "Use", "<Keyboard>/e", "<Gamepad>/buttonNorth");
        public static readonly InputAction StartOver = Button(play, "Start over", "<Keyboard>/r", "<Gamepad>/select");
        /// <summary>Y: go on and off duty as a Yber driver.</summary>
        public static readonly InputAction Yber = Button(play, "Yber", "<Keyboard>/y", "<Gamepad>/dpad/up");
        public static readonly InputAction AcceptRide = Button(play, "Accept ride", "<Keyboard>/f", "<Gamepad>/dpad/right");
        /// <summary>N: no to an offer, or cancel the ride. Far from the driving keys on purpose.</summary>
        public static readonly InputAction RefuseRide = Button(play, "Refuse ride", "<Keyboard>/n", "<Gamepad>/dpad/left");
        /// <summary>Looking around with a stick. The mouse has its own rules, see MouseLook.</summary>
        public static readonly InputAction Look = play.AddAction("Look", InputActionType.Value, "<Gamepad>/rightStick");

        /// <summary>Closes a menu.</summary>
        public static readonly InputAction Back = Button(menu, "Back", "<Keyboard>/escape", "<Keyboard>/e", "<Gamepad>/buttonEast");
        /// <summary>The quick-jump menu. JumpMenu checks that the player is an admin.</summary>
        public static readonly InputAction AdminJump = Button(menu, "Admin jump", "<Keyboard>/t");
        /// <summary>1 to 9, then 0 and the key beside it: the rows of a menu.</summary>
        public static readonly IReadOnlyList<InputAction> Rows = MakeRows();
        public static readonly string[] RowNames = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-" };

        static readonly HashSet<object> menus = new();

        /// <summary>True while a menu covers the game. The car and the person get no input then.</summary>
        public static bool InMenu => menus.Count > 0;

        /// <summary>A menu calls this when it opens and closes.</summary>
        public static void SetMenu(object who, bool open)
        {
            if (open) menus.Add(who); else menus.Remove(who);
            if (InMenu) play.Disable(); else play.Enable();
        }

        // Runs each time the game starts, also in the editor, where old values can still be around.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            menus.Clear();
            play.Enable();
            menu.Enable();
        }

        static InputAction Button(InputActionMap map, string name, params string[] keys)
        {
            InputAction action = map.AddAction(name, InputActionType.Button);
            foreach (string key in keys) action.AddBinding(key);
            return action;
        }

        // -1 to 1. Both keys at once is 0.
        static InputAction Axis(string name, string less, string more, string less2, string more2, string stickLess, string stickMore)
        {
            InputAction action = play.AddAction(name, InputActionType.Value, processors: "axisDeadzone(min=0.15,max=0.95)"); // a worn stick is never quite 0
            foreach ((string a, string b) in new[] { ("<Keyboard>/" + less, "<Keyboard>/" + more), ("<Keyboard>/" + less2, "<Keyboard>/" + more2), ("<Gamepad>/" + stickLess, "<Gamepad>/" + stickMore) })
                action.AddCompositeBinding("1DAxis").With("Negative", a).With("Positive", b);
            return action;
        }

        static InputAction[] MakeRows()
        {
            var rows = new InputAction[11];
            for (int i = 0; i < rows.Length; i++) rows[i] = Button(menu, "Row " + (i + 1), "<Keyboard>/" + (i < 9 ? (i + 1).ToString() : i == 9 ? "0" : "minus"));
            return rows;
        }
    }
}
