using LilYpsi.Core;
using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Player
{
    /// <summary>The player drives: gas, steering, brake and starting over, from any device in Controls.</summary>
    [RequireComponent(typeof(CarController))]
    public class PlayerCarInput : MonoBehaviour
    {
        CarController car;

        void Awake() => car = GetComponent<CarController>();

        // Nobody driving: leave the brake on so the car stays parked on a hill.
        void OnDisable() => car.Park();

        void Update()
        {
            if (Controls.InMenu) { car.Park(); return; }
            car.SetInput(Controls.Gas.ReadValue<float>(), Controls.Steer.ReadValue<float>(), Controls.Brake.IsPressed());
            if (Controls.StartOver.WasPressedThisFrame()) car.ResetToStart();
        }
    }
}
