using LilYpsi.World;
using UnityEngine;

namespace LilYpsi.Vehicles
{
    /// <summary>Head and tail lights that come on at dusk, and brake lights that get brighter while the car brakes.</summary>
    public class CarLights : MonoBehaviour
    {
        [SerializeField] Renderer tailLights;
        [Tooltip("Off by day, on at night, and braking.")]
        [SerializeField] Material dim, running, bright;
        [Tooltip("Soft red light around the lamps, only shown while braking.")]
        [SerializeField] GameObject glow;
        [SerializeField] Renderer headLights;
        [SerializeField] Material headOff, headOn;
        [Tooltip("Soft white light around the headlights.")]
        [SerializeField] GameObject headGlow;
        [SerializeField] CityLight beam, tail;

        const float OnAt = 0.3f, BeamStrength = 7.5f, TailStrength = 0.5f, BrakeStrength = 2.4f;
        CarController car;
        bool braking;

        /// <summary>For a car without a CarController, such as the one of another player.</summary>
        public bool Braking { get => car != null ? car.Braking : braking; set => braking = value; }

        public bool BrakeLightsOn { get; private set; }
        public bool HeadLightsOn { get; private set; }

        void Awake()
        {
            TryGetComponent(out car);
            Show(false, DayNight.Night > OnAt);
        }

        void Update()
        {
            bool dark = DayNight.Night > OnAt;
            bool now = Braking;
            if (now != BrakeLightsOn || dark != HeadLightsOn) Show(now, dark);
        }

        void Show(bool braking, bool dark)
        {
            (BrakeLightsOn, HeadLightsOn) = (braking, dark);
            tailLights.sharedMaterial = braking ? bright : dark ? running : dim;
            headLights.sharedMaterial = dark ? headOn : headOff;
            glow.SetActive(braking);
            headGlow.SetActive(dark);
            beam.Strength = dark ? BeamStrength : 0f;
            tail.Strength = braking ? BrakeStrength : dark ? TailStrength : 0f;
        }
    }
}
