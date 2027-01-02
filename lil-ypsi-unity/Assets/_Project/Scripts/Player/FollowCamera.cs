using LilYpsi.Core;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Player
{
    /// <summary>
    /// Follows behind a target smoothly and moves closer when a wall is in the way.
    /// The player can look around with Look; behind a moving car the view then drifts back by itself.
    /// It has some weight: it falls back a little when the target speeds up, swings out in a turn, leans in when it brakes,
    /// and sees a bit wider at speed. At a steady speed it is exactly in its place again.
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

        [Header("Weight")]
        [Tooltip("Seconds it is behind when the target changes its speed.")]
        [SerializeField] float inertia = 0.2f;
        [Tooltip("Most metres out of its place: behind a person, and behind a car.")]
        [SerializeField] Vector2 mostSway = new(0.3f, 1.1f);
        [Tooltip("Degrees wider at full speed: behind a person, and behind a car.")]
        [SerializeField] Vector2 wider = new(4f, 9f);

        readonly RaycastHit[] hits = new RaycastHit[16];
        Camera lens;
        float yaw, yawSpeed, y, ySpeed, reach = float.MaxValue;
        float lookYaw, lookPitch, lastLook;
        Vector3 lastPosition;
        // Over the right shoulder, so the crosshair in the middle is not on the player's own back.
        static readonly View aimView = new() { distance = 2.7f, height = 2f, lookHeight = 1.6f };
        const float Shoulder = 0.62f;
        float aimPart;
        // A quick and a slow memory of how fast the target goes. The difference is how hard it pulls.
        Vector3 quick, calm, sway, swaySpeed, swayFrom;
        float usualAngle, lift, liftSpeed;
        const float RunFrom = 2.6f, RunTo = 7f, DriveFrom = 9f, DriveTo = 42f, Jumped = 6f;

        /// <summary>How far it is out of its usual place now, in metres.</summary>
        public Vector3 Sway => sway;
        /// <summary>How many degrees wider it sees now because of the speed.</summary>
        public float Lift => lift;

        public View CurrentView => view;

        /// <summary>Shows off the car and the street from low in front, slowly swinging. For behind the neighborhood picker.</summary>
        public bool Showcase { get; set; }

        /// <summary>Moves in over the shoulder, for the pistol.</summary>
        public bool Aiming { get; set; }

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
            aimPart = Aiming ? 1f : 0f;
            lastPosition = target.position;
            Settle();
        }

        // Standing still in its place.
        void Settle()
        {
            quick = calm = sway = swaySpeed = Vector3.zero;
            swayFrom = target.position;
        }

        /// <summary>Jumps right behind the target. Use after the target was moved far away.</summary>
        public void SnapBehind()
        {
            if (target == null) return; // the city is closing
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

        float RestAngle => Mathf.Atan2(Rise, Away) * Mathf.Rad2Deg;
        float Rise => Mathf.Lerp(view.height - view.lookHeight, aimView.height - aimView.lookHeight, aimPart);
        float Away => Mathf.Lerp(view.distance, aimView.distance, aimPart);

        void Awake()
        {
            lens = GetComponent<Camera>();
            usualAngle = lens.fieldOfView;
        }

        void OnDisable() { if (lens != null) (lens.fieldOfView, lift, liftSpeed) = (usualAngle, 0f, 0f); }

        void Start()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            y = target.position.y;
            lastPosition = target.position;
            Settle();
            Place();
        }

        void LateUpdate()
        {
            if (target == null) return;
            yaw = Mathf.SmoothDampAngle(yaw, target.eulerAngles.y, ref yawSpeed, turnSmoothTime);
            y = Mathf.SmoothDamp(y, target.position.y, ref ySpeed, heightSmoothTime);
            aimPart = Mathf.MoveTowards(aimPart, Aiming ? 1f : 0f, Time.deltaTime * 6f);
            if (view.returnsBehind) ReturnBehind();
            Feel();
            Place();
        }

        void Feel()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            bool car = view.returnsBehind;
            Vector3 moved = target.position - swayFrom;
            swayFrom = target.position;
            moved.y = 0f;
            if (moved.magnitude > Jumped) { Settle(); return; } // put somewhere else
            quick = Vector3.Lerp(quick, moved / dt, 1f - Mathf.Exp(-dt / 0.07f));
            calm = Vector3.Lerp(calm, quick, 1f - Mathf.Exp(-dt / 0.45f));
            float most = car ? mostSway.y : mostSway.x;
            Vector3 pull = Showcase ? Vector3.zero : Vector3.ClampMagnitude((calm - quick) * inertia, most) * (1f - aimPart);
            sway = Vector3.SmoothDamp(sway, pull, ref swaySpeed, 0.12f);

            float fast = Mathf.InverseLerp(car ? DriveFrom : RunFrom, car ? DriveTo : RunTo, calm.magnitude);
            lift = Mathf.SmoothDamp(lift, Showcase ? 0f : fast * (car ? wider.y : wider.x) * (1f - aimPart), ref liftSpeed, 0.4f);
            lens.fieldOfView = usualAngle + lift;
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
            Vector3 look = new Vector3(target.position.x, y, target.position.z) + Vector3.up * (Showcase ? 1.05f : Mathf.Lerp(view.lookHeight, aimView.lookHeight, aimPart));
            Vector3 back = Showcase
                ? Quaternion.Euler(3.5f, yaw + 152f + Mathf.Sin(Time.time * 0.12f) * 9f, 0f) * Vector3.back
                : Quaternion.Euler(RestAngle + lookPitch, yaw + lookYaw, 0f) * Vector3.back;
            float wanted = Showcase ? 6.8f : new Vector2(Away, Rise).magnitude;
            if (aimPart > 0f && !Showcase)
            {
                Vector3 side = Quaternion.Euler(0f, yaw + lookYaw, 0f) * Vector3.right;
                look += side * ClearDistance(look, side, Shoulder * aimPart);
            }

            if (sway.sqrMagnitude > 1e-6f)
            {
                Vector3 way = sway.normalized;
                look += way * ClearDistance(look, way, sway.magnitude);
            }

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
