using LilYpsi.People;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LilYpsi.Player
{
    /// <summary>
    /// Mouse look. Click the game to start; Esc lets go of the mouse (the browser does that part).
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

        GetInAndOut player;

        /// <summary>Off means the mouse always looks around, without catching it first. Used by the tests.</summary>
        public bool NeedsClick { get; set; } = true;

        void Awake() => player = GetComponent<GetInAndOut>();

        void OnDisable() => Cursor.lockState = CursorLockMode.None;

        void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool looking = !NeedsClick || Cursor.lockState == CursorLockMode.Locked;
            if (!looking && mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (hint.enabled == looking) hint.enabled = !looking;
            if (!looking) return;

            Vector2 move = mouse.delta.ReadValue();
            if (move.magnitude > largestJump) return;
            move *= sensitivity;
            if (player.Walking)
            {
                person.Turn(move.x);
                followCamera.TurnWithTarget(move.x);
                followCamera.Look(0f, move.y);
            }
            else followCamera.Look(move.x, move.y);
        }
    }
}
