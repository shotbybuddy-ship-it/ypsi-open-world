using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Net
{
    /// <summary>The car of another player. Only the looks: wheels that roll and steer, and the lights.</summary>
    [RequireComponent(typeof(CarLights))]
    public class RemoteCar : MonoBehaviour
    {
        [Tooltip("Front left, front right, rear left, rear right.")]
        [SerializeField] Transform[] wheels = new Transform[4];
        [SerializeField] float wheelRadius = 0.35f;

        const float MostSteer = 32f;
        CarLights lights;
        float spin, turned;

        public CarLights Lights => lights;
        public Transform Wheel(int number) => wheels[number];

        void Awake() => lights = GetComponent<CarLights>();

        public void Place(Vector3 at, Quaternion rotation, Vector3 speed, float steer, bool braking)
        {
            transform.SetPositionAndRotation(at, rotation);
            float along = Vector3.Dot(speed, rotation * Vector3.forward);
            spin = Mathf.Repeat(spin + along / wheelRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
            // Fast cars steer little. About what CarController does.
            turned = Mathf.Lerp(turned, steer * MostSteer / (1f + Mathf.Abs(along) * 0.12f), 1f - Mathf.Exp(-10f * Time.deltaTime));
            for (int i = 0; i < 4; i++) wheels[i].localRotation = Quaternion.Euler(0f, i < 2 ? turned : 0f, 0f) * Quaternion.Euler(spin, 0f, 0f);
            if (lights != null) lights.Braking = braking;
        }
    }
}
