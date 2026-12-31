using LilYpsi.People;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LilYpsi.Player
{
    /// <summary>Keyboard walking: WASD or arrows, Shift to run, Space to jump.</summary>
    [RequireComponent(typeof(WalkingPerson))]
    public class PlayerWalkInput : MonoBehaviour
    {
        WalkingPerson person;

        void Awake() => person = GetComponent<WalkingPerson>();

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            Vector2 arrows = KeyboardArrows.Read(keys);
            person.SetInput(arrows.y, arrows.x, keys.shiftKey.isPressed, keys.spaceKey.wasPressedThisFrame);
        }
    }
}
