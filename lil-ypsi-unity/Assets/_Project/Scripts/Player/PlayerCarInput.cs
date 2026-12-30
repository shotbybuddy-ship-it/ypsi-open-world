using LilYpsi.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LilYpsi.Player
{
    /// <summary>Keyboard driving: WASD or arrows, Space to brake, R to start over.</summary>
    [RequireComponent(typeof(CarController))]
    public class PlayerCarInput : MonoBehaviour
    {
        CarController car;

        void Awake() => car = GetComponent<CarController>();

        void OnDisable() => car.SetInput(0f, 0f, false);

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;

            float throttle = Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed,
                                  keys.sKey.isPressed || keys.downArrowKey.isPressed);
            float steer = Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed,
                               keys.aKey.isPressed || keys.leftArrowKey.isPressed);
            car.SetInput(throttle, steer, keys.spaceKey.isPressed);

            if (keys.rKey.wasPressedThisFrame) car.ResetToStart();
        }

        static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);
    }
}
