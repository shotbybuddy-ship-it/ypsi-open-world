using LilYpsi.Vehicles;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>A cruiser that is after another player. Only the looks: wheels that roll, brake lights, light bar and siren.</summary>
    public class RemoteCruiser : MonoBehaviour
    {
        const float WheelRadius = 0.34f, MostSteer = 32f;
        PoliceLights bar;
        CarLights lights;
        Transform[] wheels;
        float spin, turned;

        public PoliceLights Bar => bar;

        internal void Begin(PoliceLights bar, Transform[] wheels) => (this.bar, this.wheels, lights) = (bar, wheels, GetComponent<CarLights>());

        public void Place(Vector3 at, Quaternion rotation, Vector3 speed, float steer, CopState.Flag flags)
        {
            transform.SetPositionAndRotation(at, rotation);
            float along = Vector3.Dot(speed, rotation * Vector3.forward);
            spin = Mathf.Repeat(spin + along / WheelRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
            turned = Mathf.Lerp(turned, steer * MostSteer / (1f + Mathf.Abs(along) * 0.12f), 1f - Mathf.Exp(-10f * Time.deltaTime));
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = Quaternion.Euler(0f, i < 2 ? turned : 0f, 0f) * Quaternion.Euler(spin, 0f, 0f);
            if (lights != null) lights.Braking = (flags & CopState.Flag.Braking) != 0;
            bar.Show(Time.deltaTime, (flags & CopState.Flag.Lights) != 0, (flags & CopState.Flag.Siren) != 0, (flags & CopState.Flag.Yelp) != 0);
        }
    }
}
