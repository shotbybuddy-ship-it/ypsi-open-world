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

        // Nobody driving: leave the brake on so the car stays parked on a hill.
        void OnDisable() => car.SetInput(0f, 0f, true);

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            Vector2 arrows = KeyboardArrows.Read(keys);
            car.SetInput(arrows.y, arrows.x, keys.spaceKey.isPressed);
            if (keys.rKey.wasPressedThisFrame) car.ResetToStart();
        }
    }
}
