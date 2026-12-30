using UnityEngine;

namespace LilYpsi.Player
{
    /// <summary>Follows behind a target smoothly.</summary>
    public class FollowCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] float distance = 7f;
        [SerializeField] float height = 3f;
        [SerializeField] float lookHeight = 1f;
        [SerializeField] float turnSmoothTime = 0.25f;
        [SerializeField] float heightSmoothTime = 0.2f;

        float yaw, yawSpeed, y, ySpeed;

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
            Vector3 centre = new Vector3(target.position.x, y, target.position.z);
            transform.position = centre - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance + Vector3.up * height;
            transform.LookAt(centre + Vector3.up * lookHeight);
        }
    }
}
