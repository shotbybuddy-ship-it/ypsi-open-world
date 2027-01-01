using UnityEngine;

namespace LilYpsi.Vehicles
{
    /// <summary>
    /// A simple arcade car. Four invisible springs hold the body off the ground, and each wheel
    /// pushes, brakes and grips. Something else (keyboard, AI, network) calls SetInput.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarController : MonoBehaviour
    {
        [Header("Wheels: front left, front right, rear left, rear right")]
        [SerializeField] Transform[] wheels = new Transform[4];
        [SerializeField] float wheelRadius = 0.35f;

        [Header("Engine and brakes")]
        [Tooltip("Top speed in metres per second. 30 is about 67 mph.")]
        [SerializeField] float topSpeed = 30f;
        [SerializeField] float reverseSpeed = 13f;
        [Tooltip("Pull in the middle of the range, in m/s2. Off the line it is a fifth more, near top speed it fades away.")]
        [SerializeField] float acceleration = 9f;
        [SerializeField] float reverseAcceleration = 9f;
        [SerializeField] float brakeStrength = 16f;
        [Tooltip("The handbrake when going straight. In a corner it makes the tail slide instead.")]
        [SerializeField] float handbrakeStrength = 11f;
        [Tooltip("How quickly the car slows when no key is held.")]
        [SerializeField] float coastSlowdown = 2.5f;

        [Header("Steering and grip")]
        [Tooltip("How far the front wheels turn at low speed, in degrees. Faster, never more than the tyres can hold.")]
        [SerializeField] float steerAngleSlow = 40f;
        [SerializeField] float steerSpeed = 10f;
        [SerializeField] float grip = 1.65f;
        [Tooltip("How much sideways grip the rear wheels keep with the handbrake on in a corner.")]
        [SerializeField] float slideGrip = 0.35f;
        [Tooltip("How fast the car turns around in a handbrake slide with full steering, in radians per second.")]
        [SerializeField] float slideTurn = 2.9f;
        [Tooltip("How much of the engine's pull is held back with full steering, so gas in a corner does not push the car wide.")]
        [SerializeField, Range(0f, 1f)] float cornerLift = 0.8f;

        [Header("Springs")]
        [SerializeField] float suspensionTravel = 0.3f;
        [SerializeField] float springForce = 30000f;
        [SerializeField] float springDamping = 3500f;

        [Header("Starting over")]
        [Tooltip("Below this height (fell off the map, or in the river) the car starts over.")]
        [SerializeField] float fallLimit = -10f;

        const float WheelBase = 2.7f, LaunchPull = 1.2f, DirectionSwitch = 0.9f; // 0.9 m/s is 2 mph
        const float SlideFrom = 5f, SlideUntil = 2.5f, SlideSteer = 0.2f, SlideDrag = 2f, SlideFrontGrip = 0.6f, SettleTime = 0.5f;
        const float YawHold = 10f, MostYawPush = 16f, CarryOut = 3f, MostCarry = 14f;

        readonly Vector3[] anchors = new Vector3[4];
        readonly float[] spin = new float[4];
        readonly RaycastHit[] hits = new RaycastHit[8];
        Rigidbody body;
        Vector3 startPosition;
        Quaternion startRotation;
        float throttle, steer, steerAngle, enginePower = 1f;
        bool brake, parked;
        float slideWay = 1f, settle;
        Vector3 heldVelocity, heldSpin;

        /// <summary>Forward speed in metres per second. Negative when reversing.</summary>
        public float ForwardSpeed => Vector3.Dot(body.linearVelocity, transform.forward);
        public int WheelsOnGround { get; private set; }
        /// <summary>Front left, front right, rear left, rear right.</summary>
        public Transform[] Wheels => wheels;
        public float TopSpeed => topSpeed;
        public float Acceleration => acceleration;
        public float Grip => grip;
        /// <summary>The tail is out: the handbrake is on in a corner.</summary>
        public bool Sliding { get; private set; }
        /// <summary>Below this height the car starts over. The map changes it, because lakes are at different heights.</summary>
        public float FallLimit { get => fallLimit; set => fallLimit = value; }
        /// <summary>Where the car goes when it starts over.</summary>
        public Vector3 StartPosition => startPosition;
        public Quaternion StartRotation => startRotation;
        /// <summary>1 is a healthy engine. Without gas it is 0, and the car rolls out with its brakes and steering still working.</summary>
        public float EnginePower { get => enginePower; set => enginePower = Mathf.Clamp01(value); }
        /// <summary>What the driver asks for, -1 to 1.</summary>
        public float Throttle => throttle;
        public float Steering => steer;
        /// <summary>True while the driver is slowing the car with the brakes. Not when parked.</summary>
        public bool Braking => !parked && (brake || ChangingDirection(ForwardSpeed));

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.centerOfMass = new Vector3(0f, -0.1f, 0f);
            startPosition = transform.position;
            startRotation = transform.rotation;
            // The wheels are placed at their resting height, so the spring starts above them.
            for (int i = 0; i < 4; i++)
                anchors[i] = wheels[i].localPosition + Vector3.up * (suspensionTravel * 0.67f);
        }

        /// <summary>A stronger or weaker engine and tyres. The police use it: the more stars, the harder they drive.</summary>
        public void Tune(float topSpeed, float acceleration, float grip) => (this.topSpeed, this.acceleration, this.grip) = (topSpeed, acceleration, grip);

        /// <param name="throttle">-1 (back) to 1 (forward)</param>
        /// <param name="steer">-1 (left) to 1 (right)</param>
        public void SetInput(float throttle, float steer, bool brake)
        {
            this.throttle = Mathf.Clamp(throttle, -1f, 1f);
            this.steer = Mathf.Clamp(steer, -1f, 1f);
            this.brake = brake;
            parked = false;
        }

        /// <summary>Nobody driving: holds the car still, with the brake lights off.</summary>
        public void Park()
        {
            SetInput(0f, 0f, true);
            parked = true;
        }

        /// <summary>How far the front wheels can turn at the speed of this moment, in degrees.</summary>
        public float FullSteer => FullSteerAt(ForwardSpeed);
        // Slowly the wheels turn all the way. From there on it is the sharpest corner the tyres can hold, and a
        // little less of that near top speed, so full steering never spins the car.
        float FullSteerAt(float speed)
        {
            speed = Mathf.Abs(speed);
            float sideways = grip * 9.81f * Mathf.Lerp(0.94f, 0.62f, Mathf.InverseLerp(16f, topSpeed, speed));
            return Mathf.Min(steerAngleSlow, Mathf.Atan(sideways * WheelBase / Mathf.Max(speed * speed, 0.01f)) * Mathf.Rad2Deg);
        }

        /// <summary>Freezes the car in the middle of what it does, and lets it go on with the same speed.</summary>
        public void Hold(bool still)
        {
            if (body.isKinematic == still) return;
            if (still)
            {
                (heldVelocity, heldSpin) = (body.linearVelocity, body.angularVelocity);
                body.isKinematic = true;
                return;
            }
            body.isKinematic = false;
            (body.linearVelocity, body.angularVelocity) = (heldVelocity, heldSpin);
        }

        /// <summary>Changes where the car goes when it starts over.</summary>
        public void SetStart(Vector3 position, Quaternion rotation)
        {
            startPosition = position;
            startRotation = rotation;
        }

        /// <summary>Puts the car back where it started, the right way up.</summary>
        public void ResetToStart()
        {
            body.position = startPosition;
            body.rotation = startRotation;
            heldVelocity = heldSpin = Vector3.zero;
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            (steerAngle, settle, Sliding) = (0f, 0f, false);
        }

        /// <summary>Back on its wheels right here, standing still.</summary>
        public void Upright()
        {
            Quaternion level = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            transform.SetPositionAndRotation(transform.position + Vector3.up * 0.6f, level);
            (body.position, body.rotation) = (transform.position, level);
            heldVelocity = heldSpin = Vector3.zero;
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            (steerAngle, settle, Sliding) = (0f, 0f, false);
        }

        void FixedUpdate()
        {
            if (body.isKinematic) return; // held still
            if (body.position.y < fallLimit) { ResetToStart(); return; }

            float dt = Time.fixedDeltaTime;
            float speed = ForwardSpeed;
            float maxAngle = FullSteerAt(speed);
            steerAngle = Mathf.Lerp(steerAngle, steer * maxAngle, 1f - Mathf.Exp(-steerSpeed * dt));
            Slide(speed, dt);

            WheelsOnGround = 0;
            for (int i = 0; i < 4; i++) UpdateWheel(i, speed, dt);
        }

        // The handbrake in a corner. The rear tyres let go, and the steering decides how fast the car turns around:
        // full steering swings it, no steering holds the angle, the other way catches it. The direction is that of
        // the start, so it goes on past 90 degrees into a full half turn. Letting go gives all grip back at once.
        void Slide(float speed, float dt)
        {
            float rolling = Vector3.ProjectOnPlane(body.linearVelocity, transform.up).magnitude;
            bool before = Sliding;
            if (!brake || parked || WheelsOnGround < 3 || rolling < SlideUntil) Sliding = false;
            else if (!Sliding && rolling > SlideFrom && Mathf.Abs(steer) > SlideSteer) (Sliding, slideWay) = (true, speed < 0f ? -1f : 1f);
            if (before && !Sliding) settle = SettleTime;
            if (Sliding) settle = 0f;
            else if (settle > 0f) settle -= dt;
            if (!Sliding && settle <= 0f || WheelsOnGround < 3) return;

            // Just after the slide the car turns as its front wheels point, and does not swing on.
            float wanted = Sliding ? steer * slideWay * slideTurn : Mathf.Clamp(speed * Mathf.Tan(steerAngle * Mathf.Deg2Rad) / WheelBase, -slideTurn, slideTurn);
            float now = Vector3.Dot(body.angularVelocity, transform.up);
            body.AddTorque(transform.up * Mathf.Clamp((wanted - now) * YawHold, -MostYawPush, MostYawPush), ForceMode.Acceleration);

            // With gas, part of the sideways speed becomes speed out of the corner, instead of all of it burning off.
            if (Sliding || throttle * enginePower <= 0f || speed < 0f) return;
            float sideways = Mathf.Abs(Vector3.Dot(body.linearVelocity, transform.right));
            body.AddForce(transform.forward * Mathf.Min(sideways * CarryOut, MostCarry), ForceMode.Acceleration);
        }

        void UpdateWheel(int i, float speed, float dt)
        {
            Vector3 up = transform.up;
            Vector3 anchor = transform.TransformPoint(anchors[i]);
            float reach = suspensionTravel + wheelRadius;
            Quaternion turn = i < 2 ? Quaternion.Euler(0f, steerAngle, 0f) : Quaternion.identity;
            float drop = suspensionTravel;

            if (FindGround(anchor, -up, reach, out RaycastHit hit))
            {
                WheelsOnGround++;
                drop = Mathf.Max(0f, hit.distance - wheelRadius);

                Vector3 velocity = body.GetPointVelocity(hit.point);
                float load = Mathf.Max(0f, (suspensionTravel - drop) * springForce
                                           - Vector3.Dot(velocity, up) * springDamping);
                body.AddForceAtPosition(up * load, anchor);

                Vector3 forward = Vector3.ProjectOnPlane(transform.rotation * turn * Vector3.forward, hit.normal).normalized;
                Vector3 side = Vector3.Cross(hit.normal, forward);
                float share = body.mass * 0.25f;

                float sideways = -Vector3.Dot(velocity, side) * share / dt * 0.5f;
                float push = WheelPush(Vector3.Dot(velocity, forward), speed, share, dt);
                Vector3 tyre = Vector3.ClampMagnitude(side * sideways + forward * push, load * grip * (!Sliding ? 1f : i >= 2 ? slideGrip : SlideFrontGrip));

                // Pushing near the car's middle height keeps it from tipping over in corners.
                Vector3 pushPoint = hit.point + up * (Vector3.Dot(body.worldCenterOfMass - hit.point, up) * 0.8f);
                body.AddForceAtPosition(tyre, pushPoint);
            }

            if (i < 2 || !brake) spin[i] = Mathf.Repeat(spin[i] + speed / wheelRadius * Mathf.Rad2Deg * dt, 360f);
            wheels[i].localPosition = anchors[i] + Vector3.down * drop;
            wheels[i].localRotation = turn * Quaternion.Euler(spin[i], 0f, 0f);
        }

        float WheelPush(float wheelSpeed, float speed, float share, float dt)
        {
            if (Sliding) return SlowDown(wheelSpeed, throttle * enginePower > 0f ? 0f : SlideDrag, share, dt);
            if (ChangingDirection(speed)) return SlowDown(wheelSpeed, brakeStrength, share, dt);
            if (brake) return SlowDown(wheelSpeed, handbrakeStrength, share, dt);
            if (Mathf.Approximately(throttle * enginePower, 0f)) return SlowDown(wheelSpeed, coastSlowdown, share, dt);

            (float limit, float pull) = throttle > 0f ? (topSpeed, acceleration) : (reverseSpeed, reverseAcceleration);
            float held = 1f - cornerLift * Mathf.InverseLerp(3f, 8f, Mathf.Abs(speed)) * Mathf.Clamp01(Mathf.Abs(steerAngle) / Mathf.Max(FullSteerAt(speed), 1f));
            return throttle * enginePower * pull * held * share * Torque(Mathf.Abs(speed) / limit);
        }

        // Strongest off the line, full for most of the way, and gone at top speed.
        static float Torque(float part) => Mathf.Lerp(LaunchPull, 1f, part / 0.35f) * Mathf.Clamp01(1f - part * part);

        // Gas against the way it rolls is the brake. Below walking pace the engine takes over at once.
        bool ChangingDirection(float speed) => throttle * speed < 0f && Mathf.Abs(speed) > DirectionSwitch;

        // Never more than what is needed to stop, so a stopped car stays still.
        static float SlowDown(float wheelSpeed, float strength, float share, float dt)
        {
            float needed = Mathf.Abs(wheelSpeed) / dt * 0.5f;
            return -Mathf.Sign(wheelSpeed) * Mathf.Min(needed, strength) * share;
        }

        // Closest thing under the wheel that is not part of this car.
        bool FindGround(Vector3 from, Vector3 direction, float distance, out RaycastHit best)
        {
            best = default;
            bool found = false;
            int count = Physics.RaycastNonAlloc(from, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].rigidbody == body || (found && hits[i].distance >= best.distance)) continue;
                best = hits[i];
                found = true;
            }
            return found;
        }
    }
}
