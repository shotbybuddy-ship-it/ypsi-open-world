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
        /// <summary>E: get in, get out, take the bus, pump gas, order food.</summary>
        public static readonly InputAction Use = Button(play, "Use", "<Keyboard>/e", "<Gamepad>/buttonNorth");
        public static readonly InputAction StartOver = Button(play, "Start over", "<Keyboard>/r", "<Gamepad>/select");
        /// <summary>Y: go on and off duty as a Lil-Yber driver.</summary>
        public static readonly InputAction Yber = Button(play, "Yber", "<Keyboard>/y", "<Gamepad>/dpad/up");
        public static readonly InputAction AcceptRide = Button(play, "Accept ride", "<Keyboard>/f", "<Gamepad>/dpad/right");
        /// <summary>N: no to an offer, or cancel the ride. Far from the driving keys on purpose.</summary>
        public static readonly InputAction RefuseRide = Button(play, "Refuse ride", "<Keyboard>/n", "<Gamepad>/dpad/left");
        /// <summary>G: buys a gas can at a station, and pours one in when the tank is low.</summary>
        public static readonly InputAction GasCan = Button(play, "Gas can", "<Keyboard>/g", "<Gamepad>/buttonWest");
        /// <summary>T or Enter: opens the chat.</summary>
        public static readonly InputAction Chat = Button(play, "Chat", "<Keyboard>/t", "<Keyboard>/enter", "<Keyboard>/numpadEnter");
        /// <summary>On foot: a punch, or a shot with the pistol out. The mouse has its own, because its first click only catches it.</summary>
        public static readonly InputAction Attack = Button(play, "Attack", "<Gamepad>/rightTrigger"), Click = Button(play, "Click", "<Mouse>/leftButton");
        public static readonly InputAction Reload = Button(play, "Reload", "<Keyboard>/r", "<Gamepad>/rightStickPress");
        /// <summary>Fists or pistol. 1 and 2 choose one, and the wheel and the button on the screen change to the other.</summary>
        public static readonly InputAction Swap = Button(play, "Swap weapon", "<Gamepad>/leftShoulder"), Fists = Button(play, "Fists", "<Keyboard>/1"), Gun = Button(play, "Pistol", "<Keyboard>/2");
        public static readonly InputAction Scroll = play.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
        /// <summary>Looking around with a stick. The mouse has its own rules, see MouseLook.</summary>
        public static readonly InputAction Look = play.AddAction("Look", InputActionType.Value, "<Gamepad>/rightStick");
        // Pushing the stick on the screen all the way runs. A phone has no Shift. Not for a real controller, that has a button.
        static readonly InputAction push = play.AddAction("Push", InputActionType.Value, "<Gamepad>{OnScreen}/leftStick/up");

        /// <summary>Steering with the stick on the screen. Without the wide dead zone that a worn controller needs.</summary>
        public static readonly InputAction ThumbSteer = play.AddAction("Thumb steer", InputActionType.Value, "<Gamepad>{OnScreen}/leftStick/x");

        /// <summary>Closes a menu.</summary>
        public static readonly InputAction Back = Button(menu, "Back", "<Keyboard>/escape", "<Keyboard>/e", "<Gamepad>/buttonEast");
        /// <summary>Esc: opens the Settings menu.</summary>
        public static readonly InputAction Pause = Button(menu, "Pause", "<Keyboard>/escape", "<Gamepad>/start");
        /// <summary>M: opens and closes the city map.</summary>
        public static readonly InputAction Map = Button(menu, "Map", "<Keyboard>/m", "<Gamepad>/dpad/down");
        /// <summary>The quick-jump menu. JumpMenu checks that the player is an admin.</summary>
        public static readonly InputAction AdminJump = Button(menu, "Admin jump", "<Keyboard>/f8");
        /// <summary>F9: the staff menu. It asks for a PIN.</summary>
        public static readonly InputAction Staff = Button(menu, "Staff", "<Keyboard>/f9");
        /// <summary>H: hides everything that is drawn over the game, for filming. CleanFeed checks that the player is staff.</summary>
        public static readonly InputAction CleanFeed = Button(menu, "Clean feed", "<Keyboard>/h");
        /// <summary>Enter and Backspace, for the PIN.</summary>
        public static readonly InputAction Enter = Button(menu, "Enter", "<Keyboard>/enter", "<Keyboard>/numpadEnter"), Erase = Button(menu, "Erase", "<Keyboard>/backspace");
        /// <summary>1 to 9, then 0 and the key beside it: the rows of a menu.</summary>
        public static readonly IReadOnlyList<InputAction> Rows = MakeRows();
        public static readonly string[] RowNames = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-" };

        // Flying the Drone Cam. Only on while it flies.
        static readonly InputActionMap drone = new("Drone");
        public static readonly InputAction FlyAhead = Pair("Fly ahead", "s", "w"), FlyRight = Pair("Fly right", "a", "d"), FlyUp = Pair("Fly up", "q", "e");
        /// <summary>A fast sweep, and a slow crawl. C does the same as Ctrl, because a browser closes the tab on Ctrl + W.</summary>
        public static readonly InputAction FlyFast = Button(drone, "Fly fast", "<Keyboard>/shift"), FlySlow = Button(drone, "Fly slow", "<Keyboard>/ctrl", "<Keyboard>/c");
        /// <summary>- and = change how fast the drone usually flies.</summary>
        public static readonly InputAction FlySpeed = Pair("Fly speed", "minus", "equals");
        public static readonly InputAction Zoom = drone.AddAction("Zoom", InputActionType.Value, "<Mouse>/scroll/y"), Aim = drone.AddAction("Aim", InputActionType.Value, "<Mouse>/delta");
        /// <summary>T: lets the drone follow somebody, and then the next one.</summary>
        public static readonly InputAction Track = Button(drone, "Track", "<Keyboard>/t");
        public static readonly InputAction LeaveDrone = Button(drone, "Leave drone", "<Keyboard>/escape");

        // On also while typing.
        static readonly InputActionMap pointer = new("Pointer");
        /// <summary>A click or a finger, anywhere.</summary>
        public static readonly InputAction Press = Button(pointer, "Press", "<Pointer>/press");

        static readonly HashSet<object> menus = new();
        static Vector2 dragged;

        /// <summary>What the buttons on the screen press (see TouchControls). To the game they are a controller.</summary>
        public const string TouchStick = "<Gamepad>/leftStick", TouchGas = "<Gamepad>/rightTrigger", TouchBrake = "<Gamepad>/leftTrigger", TouchUse = "<Gamepad>/buttonNorth", TouchSteer = "<Gamepad>/leftStick/x", TouchJump = "<Gamepad>/buttonSouth", TouchHandbrake = "<Gamepad>/buttonSouth", TouchYber = "<Gamepad>/dpad/up", TouchGasCan = "<Gamepad>/buttonWest", TouchAttack = "<Gamepad>/rightTrigger", TouchSwap = "<Gamepad>/leftShoulder", TouchReload = "<Gamepad>/rightStickPress";

        public static bool Running => Run.IsPressed() || push.ReadValue<float>() > 0.9f;

        /// <summary>A finger moved across the screen to look around. 1 is the height of the screen.</summary>
        public static void Drag(Vector2 move) { if (!InMenu) dragged += move; }

        /// <summary>All dragging since the last time this was asked.</summary>
        public static Vector2 TakeDrag()
        {
            Vector2 all = dragged;
            dragged = Vector2.zero;
            return all;
        }

        /// <summary>True while a menu covers the game. The car and the person get no input then.</summary>
        public static bool InMenu => menus.Count > 0;
        /// <summary>Something that stops the controls but covers nothing, such as the Drone Cam.</summary>
        public interface IHandsOff { }
        /// <summary>A real menu is open, one with buttons. Not only the Drone Cam or an arrest.</summary>
        public static bool MenuInFront
        {
            get
            {
                foreach (object who in menus) if (who is not IHandsOff) return true;
                return false;
            }
        }
        /// <summary>Nothing else stops the controls but this one.</summary>
        public static bool Only(object who) => menus.Count == 1 && menus.Contains(who);

        /// <summary>The keys of the Drone Cam, on or off.</summary>
        public static void SetDrone(bool on) { if (on) drone.Enable(); else drone.Disable(); }

        /// <summary>The frame in which a menu last opened or closed. The same press must not do something else too.</summary>
        public static int MenuChanged { get; private set; } = -1;
        /// <summary>True while the player paused with the Settings menu. Clocks of jobs should wait.</summary>
        public static bool Paused { get; set; }

        /// <summary>A menu calls this when it opens and closes.</summary>
        public static void SetMenu(object who, bool open)
        {
            if (open) menus.Add(who); else menus.Remove(who);
            MenuChanged = Time.frameCount;
            dragged = Vector2.zero;
            if (InMenu) play.Disable(); else play.Enable();
        }

        /// <summary>True while the player types words. Letters are only letters then: no E that closes a menu, no 1 that picks a row.</summary>
        public static bool Typing { get; private set; }
        /// <summary>Letters from the keyboard while typing. In the browser the page has its own text field, see TypeBox.</summary>
        public static event System.Action<char> Typed;
        static Keyboard typist;

        public static void SetTyping(bool on)
        {
            if (on == Typing) return;
            Typing = on;
            if (typist != null) typist.onTextInput -= OnTyped;
            typist = on ? Keyboard.current : null;
            if (typist != null) typist.onTextInput += OnTyped;
            if (!on) { menu.Enable(); return; }
            menu.Disable();
            // The key that is still down goes up in the text field of the page, so the game would never hear about it.
            if (typist != null && !Application.isEditor) InputSystem.ResetDevice(typist);
        }

        static void OnTyped(char letter) => Typed?.Invoke(letter);

        // Runs each time the game starts, also in the editor, where old values can still be around.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            menus.Clear();
            MenuChanged = -1;
            Paused = false;
            SetTyping(false);
            SetDrone(false);
            Typed = null;
            dragged = Vector2.zero;
            play.Enable();
            menu.Enable();
            pointer.Enable();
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

        // Two keys of the Drone Cam, -1 to 1.
        static InputAction Pair(string name, string less, string more)
        {
            InputAction action = drone.AddAction(name, InputActionType.Value);
            action.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/" + less).With("Positive", "<Keyboard>/" + more);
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
