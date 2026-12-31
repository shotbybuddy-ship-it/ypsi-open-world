using LilYpsi.Core;
using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Player
{
    /// <summary>
    /// The player drives: gas, steering, brake and starting over, from any device in Controls. With touch
    /// controls the steering goes through TouchSteering. A paused game holds the car still as it is.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class PlayerCarInput : MonoBehaviour
    {
        readonly TouchSteering touch = new();
        CarController car;

        void Awake() => car = GetComponent<CarController>();

        // Nobody driving: leave the brake on so the car stays parked on a hill.
        void OnDisable()
        {
            car.Hold(false);
            car.Park();
        }

        void Update()
        {
            car.Hold(Controls.Paused);
            if (Controls.InMenu) { car.Park(); touch.Centre(); return; }
            float steer = Controls.Steer.ReadValue<float>();
            bool handbrake = Controls.Brake.IsPressed();
            float thumb = Controls.ThumbSteer.ReadValue<float>();
            if (thumb != 0f) steer = thumb;
            if (GameSettings.TouchControls) steer = touch.Step(steer, car.ForwardSpeed, car.FullSteer, Time.deltaTime, GameSettings.Steering, GameSettings.SteeringSensitivity / 100f, handbrake);
            car.SetInput(Controls.Gas.ReadValue<float>(), steer, handbrake);
            if (Controls.StartOver.WasPressedThisFrame()) car.ResetToStart();
        }
    }
}
