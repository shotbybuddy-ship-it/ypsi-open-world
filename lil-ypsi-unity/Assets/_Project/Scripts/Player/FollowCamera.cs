using UnityEngine;

namespace LilYpsi.Player
{
    /// <summary>Follows behind a target smoothly and moves closer when a wall is in the way.</summary>
    public class FollowCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] float distance = 7f;
        [SerializeField] float height = 3f;
        [SerializeField] float lookHeight = 1f;
        [SerializeField] float turnSmoothTime = 0.25f;
        [SerializeField] float heightSmoothTime = 0.2f;

        [Header("Walls")]
        [Tooltip("How far the camera stays from walls.")]
        [SerializeField] float wallGap = 0.5f;
        [Tooltip("How fast it moves back out after passing a wall, in metres per second.")]
        [SerializeField] float moveBackSpeed = 6f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        float yaw, yawSpeed, y, ySpeed, reach = float.MaxValue;

        void Start()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            y = target.position.y;
            Place();
        }

        void LateUpdate()
        {
            if (target == null) return;
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y, ref yawSpeed, turnSmoothTime);
            y = Mathf.SmoothDamp(y, target.position.y, ref ySpeed, heightSmoothTime);
            Place();
        }

        void Place()
        {
            var centre = new Vector3(target.position.x, y, target.position.z);
            Vector3 look = centre + Vector3.up * lookHeight;
            Vector3 wanted = centre - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance + Vector3.up * height;
            Vector3 back = wanted - look;

            // Move in at once so we never see through a wall, but ease back out.
            float clear = ClearDistance(look, back.normalized, back.magnitude);
            reach = Mathf.Min(clear, reach + moveBackSpeed * Time.deltaTime);
            transform.position = look + back.normalized * reach;
            transform.LookAt(look);
        }

        float ClearDistance(Vector3 from, Vector3 direction, float wanted)
        {
            int count = Physics.SphereCastNonAlloc(from, wallGap, direction, hits, wanted, ~0, QueryTriggerInteraction.Ignore);
            float clear = wanted;
            for (int i = 0; i < count; i++)
                if (!hits[i].transform.IsChildOf(target)) clear = Mathf.Min(clear, hits[i].distance);
            return clear;
        }
    }
}
