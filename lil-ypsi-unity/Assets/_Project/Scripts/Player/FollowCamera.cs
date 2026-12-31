using LilYpsi.Core;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Player
{
    /// <summary>
    /// Follows behind a target smoothly and moves closer when a wall is in the way.
    /// The player can look around with Look; behind a moving car the view then drifts back by itself.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FollowCamera : MonoBehaviour
    {
        [System.Serializable]
        public struct View
        {
            public float distance, height, lookHeight;
            [Tooltip("How far the camera stays from walls.")]
            public float wallGap;
            public float nearClip;
            [Tooltip("Drift back behind the target after looking around.")]
            public bool returnsBehind;
        }

        [SerializeField] Transform target;
        [SerializeField] View view = new()
            { distance = 7f, height = 3f, lookHeight = 1f, wallGap = 0.5f, nearClip = 0.4f, returnsBehind = true };
        [SerializeField] float turnSmoothTime = 0.25f;
        [SerializeField] float heightSmoothTime = 0.2f;

        [Tooltip("How fast it moves back out after passing a wall, in metres per second.")]
        [SerializeField] float moveBackSpeed = 6f;

        [Header("Looking around")]
        [Tooltip("Lowest and highest camera angle, in degrees. Below 0 looks up from near the ground.")]
        [SerializeField] Vector2 angleLimits = new(-20f, 65f);
        [Tooltip("Seconds without looking around before the view drifts back.")]
        [SerializeField] float returnDelay = 1.5f;
        [Tooltip("The same with touch controls. A thumb that steers cannot also turn the view.")]
        [SerializeField] float touchReturnDelay = 0.6f;
        [Tooltip("The target must move at least this fast for the view to drift back, in metres per second.")]
        [SerializeField] float returnSpeed = 2f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        Camera lens;
        float yaw, yawSpeed, y, ySpeed, reach = float.MaxValue;
        float lookYaw, lookPitch, lastLook;
        Vector3 lastPosition;

        public View CurrentView => view;

        /// <summary>Shows off the car and the street from low in front, slowly swinging. For behind the neighborhood picker.</summary>
        public bool Showcase { get; set; }

        /// <summary>Switches to following something else, such as a person instead of a car.</summary>
        public void Follow(Transform newTarget, View newView)
        {
            target = newTarget;
            view = newView;
            lens.nearClipPlane = view.nearClip;
            y = target.position.y;
            ySpeed = 0f;
            reach = float.MaxValue;
            lookYaw = lookPitch = 0f;
            lastPosition = target.position;
        }

        /// <summary>Jumps right behind the target. Use after the target was moved far away.</summary>
        public void SnapBehind()
        {
            Follow(target, view);
            yaw = target.eulerAngles.y;
            yawSpeed = 0f;
            Place();
        }

        /// <summary>Swings the camera around the target, in degrees.</summary>
        public void Look(float right, float up)
        {
            if (right == 0f && up == 0f) return;
            lookYaw = Mathf.DeltaAngle(0f, lookYaw + right);
            lookPitch = Mathf.Clamp(lookPitch - up, angleLimits.x - RestAngle, angleLimits.y - RestAngle);
            lastLook = Time.time;
        }

        /// <summary>Turns at once instead of smoothly. Use when the target is turned by the same amount.</summary>
        public void TurnWithTarget(float degrees) => yaw += degrees;

        float RestAngle => Mathf.Atan2(view.height - view.lookHeight, view.distance) * Mathf.Rad2Deg;

        void Awake() => lens = GetComponent<Camera>();

        void Start()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            y = target.position.y;
            lastPosition = target.position;
            Place();
        }

        void LateUpdate()
        {
            if (target == null) return;
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y, ref yawSpeed, turnSmoothTime);
            y = Mathf.SmoothDamp(y, target.position.y, ref ySpeed, heightSmoothTime);
            if (view.returnsBehind) ReturnBehind();
            Place();
        }

        void ReturnBehind()
        {
            float moved = Vector3.Distance(target.position, lastPosition);
            lastPosition = target.position;
            if (moved < returnSpeed * Time.deltaTime || Time.time - lastLook < (GameSettings.TouchControls ? touchReturnDelay : returnDelay)) return;
            float keep = Mathf.Exp(-3f * Time.deltaTime);
            lookYaw *= keep;
            lookPitch *= keep;
        }

        void Place()
        {
            Vector3 look = new Vector3(target.position.x, y, target.position.z) + Vector3.up * (Showcase ? 1.05f : view.lookHeight);
            Vector3 back = Showcase
                ? Quaternion.Euler(3.5f, yaw + 152f + Mathf.Sin(Time.time * 0.12f) * 9f, 0f) * Vector3.back
                : Quaternion.Euler(RestAngle + lookPitch, yaw + lookYaw, 0f) * Vector3.back;
            float wanted = Showcase ? 6.8f : new Vector2(view.distance, view.height - view.lookHeight).magnitude;

            // Move in at once so we never see through a wall, but ease back out.
            float clear = ClearDistance(look, back, wanted);
            reach = Mathf.Min(clear, reach + moveBackSpeed * Time.deltaTime);
            transform.position = look + back * reach;
            transform.rotation = Quaternion.LookRotation(-back);
        }

        float ClearDistance(Vector3 from, Vector3 direction, float wanted)
        {
            int count = Physics.SphereCastNonAlloc(from, view.wallGap, direction, hits, wanted, ~(1 << TreeTrunks.Layer), QueryTriggerInteraction.Ignore);
            float clear = wanted;
            for (int i = 0; i < count; i++)
                if (!hits[i].transform.IsChildOf(target)) clear = Mathf.Min(clear, hits[i].distance);
            return clear;
        }
    }
}
