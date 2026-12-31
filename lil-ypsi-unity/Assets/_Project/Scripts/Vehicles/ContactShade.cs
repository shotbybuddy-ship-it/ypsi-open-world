using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Vehicles
{
    /// <summary>Keeps the soft dark patch under a car flat on the road, also on hills and while the springs move.</summary>
    public class ContactShade : MonoBehaviour
    {
        const float Most = 1.6f;
        Transform car;
        Renderer look;

        void Awake()
        {
            car = GetComponentInParent<CarController>().transform;
            look = GetComponent<Renderer>();
        }

        void LateUpdate()
        {
            // Starts inside the car's own box, which a ray does not see from the inside.
            bool ground = Physics.Raycast(car.position + car.up * 0.1f, Vector3.down, out RaycastHit hit, Most, ~(1 << TreeTrunks.Layer), QueryTriggerInteraction.Ignore);
            if (look.enabled != ground) look.enabled = ground;
            if (!ground) return;
            transform.SetPositionAndRotation(hit.point + hit.normal * 0.025f, Quaternion.LookRotation(Vector3.ProjectOnPlane(car.forward, hit.normal), hit.normal));
        }
    }
}
