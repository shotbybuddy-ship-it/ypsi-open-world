using LilYpsi.Core;
using LilYpsi.People;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LilYpsi.Player
{
    /// <summary>
    /// Mouse look. Click the game to start; Esc lets go of the mouse (the browser does that part).
    /// A controller's right stick does the same without clicking. While a menu is open the mouse is free.
    /// With touch controls a finger drags the view, and the mouse is never caught.
    /// In the car the mouse swings the camera around it. On foot it turns the person.
    /// </summary>
    [RequireComponent(typeof(GetInAndOut))]
    public class MouseLook : MonoBehaviour
    {
        [SerializeField] FollowCamera followCamera;
        [SerializeField] WalkingPerson person;
        [SerializeField] Text hint;
        [Tooltip("Degrees per pixel of mouse movement.")]
        [SerializeField] float sensitivity = 0.12f;
        [Tooltip("Ignore bigger jumps than this many pixels. Browsers send one when the mouse is caught.")]
        [SerializeField] float largestJump = 400f;

        [Tooltip("Degrees per second with a controller stick pushed all the way.")]
        [SerializeField] float stickSpeed = 150f;
        [Tooltip("Degrees for dragging a finger over the height of the screen.")]
        [SerializeField] float dragTurn = 170f;

        const float GiveUpAfter = 0.5f;

        GetInAndOut player;
        float waiting;
        bool hadMouse;

        /// <summary>The browser took the mouse away, because the player pressed Esc or went to another window.</summary>
        public event System.Action MouseLost;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int MouseIsCaught();
        internal static bool Caught => MouseIsCaught() == 1;
#else
        internal static bool Caught => Cursor.lockState == CursorLockMode.Locked;
#endif

        /// <summary>Off means the mouse always looks around, without catching it first. Used by the tests.</summary>
        public bool NeedsClick { get; set; } = true;

        /// <summary>A click is for the game now. Not the one that catches the mouse, and never with touch controls.</summary>
        public bool TakesClicks { get; private set; }

        void Awake() => player = GetComponent<GetInAndOut>();

        void OnDisable()
        {
            hadMouse = TakesClicks = false;
            if (hint != null) hint.enabled = false;
            Cursor.lockState = CursorLockMode.None;
        }

        void Update()
        {
            if (Controls.InMenu || GameSettings.TouchControls)
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                hint.enabled = hadMouse = TakesClicks = false;
                if (Controls.InMenu) return;
            }
            Look(Controls.Look.ReadValue<Vector2>() * (stickSpeed * Time.deltaTime));
            if (GameSettings.TouchControls)
            {
                Look(Controls.TakeDrag() * dragTurn);
                return;
            }
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool looking = !NeedsClick || Caught;
            TakesClicks = looking && (!NeedsClick || hadMouse);
            LetGoIfRefused(looking, mouse);
            bool caught = NeedsClick && Caught, lost = hadMouse && !caught;
            hadMouse = caught;
            if (lost)
            {
                MouseLost?.Invoke();
                return;
            }
            // A click on a button is for that button.
            bool onButton = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!looking && !onButton && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (hint.enabled == looking) hint.enabled = !looking;
            if (!looking) return;

            Vector2 move = mouse.delta.ReadValue();
            if (move.magnitude > largestJump) return;
            Look(move * sensitivity);
        }

        void Look(Vector2 move)
        {
            if (move == Vector2.zero) return;
            if (player.Walking)
            {
                person.Turn(move.x);
                followCamera.TurnWithTarget(move.x);
                followCamera.Look(0f, move.y);
            }
            else followCamera.Look(move.x, move.y);
        }

        // A browser can say no, such as on a click right after Esc. Stop asking, so the next click tries again.
        void LetGoIfRefused(bool looking, Mouse mouse)
        {
            bool asking = !looking && Cursor.lockState == CursorLockMode.Locked && !mouse.leftButton.isPressed;
            waiting = asking ? waiting + Time.unscaledDeltaTime : 0f;
            if (waiting > GiveUpAfter) Cursor.lockState = CursorLockMode.None;
        }
    }
}
