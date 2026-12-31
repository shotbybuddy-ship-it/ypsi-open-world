using UnityEngine;
using UnityEngine.InputSystem;

namespace LilYpsi.Player
{
    /// <summary>WASD or arrow keys as one direction: x is right, y is forward.</summary>
    static class KeyboardArrows
    {
        public static Vector2 Read(Keyboard keys) => new(
            Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed),
            Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed));

        static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);
    }
}
