using UnityEngine;

namespace LilYpsi.People
{
    /// <summary>
    /// A person who can walk, run and jump. Like the car, something else (keyboard, AI, network)
    /// calls SetInput. The position of this object is the person's feet.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class WalkingPerson : MonoBehaviour
    {
        [Tooltip("Metres per second.")]
        [SerializeField] float walkSpeed = 2.2f;
        [SerializeField] float runSpeed = 6f;
        [SerializeField] float turnSpeed = 150f;
        [SerializeField] float quickness = 10f;
        [SerializeField] float jumpHeight = 1f;
        [SerializeField] float gravity = 20f;

        [Header("Water")]
        [Tooltip("Feet below this height means the person fell in the river.")]
        [SerializeField] float waterHeight = -6.2f;
        [Tooltip("Only ground this far above the water counts as safe.")]
        [SerializeField] float safeMargin = 1f;

        CharacterController controller;
        Vector3 safeSpot;
        Vector3 shove;
        float forward, turn, fall;
        bool run, jump;

        /// <summary>Metres per second. Negative when walking backwards.</summary>
        public float Speed { get; private set; }
        /// <summary>A sprint is this many times as fast. Good food makes it more, and being out of breath less.</summary>
        public float SprintTimes { get; set; } = 1f;
        /// <summary>No running for now: in the middle of a punch, or just after a shot.</summary>
        public bool Steady { get; set; }
        /// <summary>Part of the usual speed, while throwing a punch.</summary>
        public float Pace { get; set; } = 1f;
        public bool OnGround => controller.isGrounded;
        /// <summary>Feet below this height means in the water. The map changes it, because lakes are at different heights.</summary>
        public float WaterHeight { get => waterHeight; set => waterHeight = value; }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            safeSpot = transform.position;
        }

        /// <param name="forward">-1 (back) to 1 (forward)</param>
        /// <param name="turn">-1 (left) to 1 (right)</param>
        /// <param name="jump">true for one frame to jump</param>
        public void SetInput(float forward, float turn, bool run, bool jump)
        {
            this.forward = Mathf.Clamp(forward, -1f, 1f);
            this.turn = Mathf.Clamp(turn, -1f, 1f);
            this.run = run;
            this.jump |= jump;
        }

        /// <summary>Turns at once, in degrees. Used by the mouse.</summary>
        public void Turn(float degrees) => transform.Rotate(0f, degrees, 0f);

        /// <summary>Knocked back by a hit, in metres per second. It fades by itself and still stops at walls.</summary>
        public void Push(Vector3 speed) => shove = Vector3.ClampMagnitude(shove + new Vector3(speed.x, 0f, speed.z), 8f);

        /// <summary>Puts the person somewhere at once, standing still.</summary>
        public void MoveTo(Vector3 feet, float yaw)
        {
            controller.enabled = false; // it would block the jump
            transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = true;
            safeSpot = feet;
            Speed = forward = turn = fall = 0f;
            run = jump = false;
            shove = Vector3.zero;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            transform.Rotate(0f, turn * turnSpeed * dt, 0f);

            float wanted = (forward > 0f && run && !Steady ? runSpeed * SprintTimes : forward * walkSpeed) * Pace;
            Speed = Mathf.Lerp(Speed, wanted, 1f - Mathf.Exp(-quickness * dt));

            if (controller.isGrounded)
            {
                fall = jump ? Mathf.Sqrt(2f * gravity * jumpHeight) : -2f; // a small push down keeps the feet on slopes
                if (transform.position.y > waterHeight + safeMargin) safeSpot = transform.position;
            }
            else fall -= gravity * dt;
            jump = false;

            CollisionFlags hit = controller.Move((transform.forward * Speed + shove + Vector3.up * fall) * dt);
            shove *= Mathf.Exp(-6f * dt);
            if ((hit & CollisionFlags.Above) != 0 && fall > 0f) fall = 0f;

            if (transform.position.y < waterHeight) MoveTo(safeSpot, transform.eulerAngles.y + 180f);
        }
    }
}
