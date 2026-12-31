using UnityEngine;

namespace LilYpsi.Vehicles
{
    /// <summary>Brightens the tail lights while the car brakes.</summary>
    [RequireComponent(typeof(CarController))]
    public class CarLights : MonoBehaviour
    {
        [SerializeField] Renderer tailLights;
        [SerializeField] Material dim, bright;
        [Tooltip("Soft red light around the lamps, only shown while braking.")]
        [SerializeField] GameObject glow;

        CarController car;

        public bool BrakeLightsOn { get; private set; }

        void Awake()
        {
            car = GetComponent<CarController>();
            Show(false);
        }

        void Update()
        {
            if (car.Braking != BrakeLightsOn) Show(car.Braking);
        }

        void Show(bool on)
        {
            BrakeLightsOn = on;
            tailLights.sharedMaterial = on ? bright : dim;
            glow.SetActive(on);
        }
    }
}
