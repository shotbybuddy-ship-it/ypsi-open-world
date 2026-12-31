using LilYpsi.Core;
using LilYpsi.People;
using LilYpsi.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.Player
{
    /// <summary>
    /// Switches the player between driving and walking with E. On foot, R starts over in the car.
    /// Something else nearby, such as a bus stop, can offer to use E too.
    /// </summary>
    public class GetInAndOut : MonoBehaviour
    {
        [SerializeField] CarController car;
        [SerializeField] PlayerCarInput carInput;
        [SerializeField] Collider carBody;
        [SerializeField] WalkingPerson person;
        [SerializeField] FollowCamera followCamera;
        [SerializeField] Text hint;

        [Tooltip("How close to the car you must be to get in, in metres.")]
        [SerializeField] float reach = 2f;
        [Tooltip("The car must be slower than this to get out, in metres per second.")]
        [SerializeField] float getOutSpeed = 1.5f;
        [SerializeField] FollowCamera.View walkingView = new()
            { distance = 4.2f, height = 2.2f, lookHeight = 1.45f, wallGap = 0.25f, nearClip = 0.15f };

        // Spots around the car to step out to, driver's side first. x is right, z is forward.
        static readonly Vector2[] StepOut = { new(-1.6f, 0.2f), new(1.6f, 0.2f), new(0f, -2.9f), new(0f, 2.9f) };

        /// <summary>Something E can do here instead of getting in or out.</summary>
        public class Offer
        {
            public string words;
            public System.Action accept;
        }

        FollowCamera.View drivingView;
        readonly Collider[] touching = new Collider[8];

        /// <summary>What is on offer right here, or null. Whoever offers it also takes it away.</summary>
        public Offer Nearby { get; set; }
        public bool Walking { get; private set; }
        /// <summary>What E does right now, in one word for the button on the screen.</summary>
        public string UseWord => Walking ? CanReachCar() ? "Enter" : Nearby != null ? "Bus" : "Use" : Nearby != null && Mathf.Abs(car.ForwardSpeed) < getOutSpeed ? "Bus" : "Exit";
        /// <summary>The car, or the person when on foot.</summary>
        public Transform Current => Walking ? person.transform : car.transform;

        void Start()
        {
            drivingView = followCamera.CurrentView;
            person.gameObject.SetActive(false);
        }

        void Update()
        {
            if (Controls.InMenu) { Say(""); return; }
            bool pressed = Controls.Use.WasPressedThisFrame();

            if (Walking)
            {
                bool near = CanReachCar();
                Say(near ? "E  Get in" : Nearby != null ? Nearby.words : "");
                if (Controls.StartOver.WasPressedThisFrame()) StartOver();
                else if (pressed && near) GetIn();
                else if (pressed) Nearby?.accept();
            }
            else
            {
                bool slow = Mathf.Abs(car.ForwardSpeed) < getOutSpeed;
                Say(!slow ? "" : Nearby != null ? Nearby.words : "E  Get out");
                if (pressed && slow && Nearby != null) Nearby.accept();
                else if (pressed && slow && !GetOut()) Say("No room to get out here");
            }
        }

        bool CanReachCar()
        {
            Vector3 chest = person.transform.position + Vector3.up;
            return Vector3.Distance(carBody.ClosestPoint(chest), chest) < reach;
        }

        /// <summary>In the car, back where it started and the right way up.</summary>
        public void StartOver()
        {
            car.ResetToStart();
            if (Walking) GetIn();
        }

        /// <summary>Back in the car at once, wherever it is.</summary>
        public void GetIn()
        {
            Walking = false;
            person.gameObject.SetActive(false);
            carInput.enabled = true;
            followCamera.Follow(car.transform, drivingView);
        }

        bool GetOut()
        {
            if (!FindRoom(out Vector3 feet)) return false;
            Walking = true;
            carInput.enabled = false;
            person.gameObject.SetActive(true);
            person.MoveTo(feet, car.transform.eulerAngles.y);
            followCamera.Follow(person.transform, walkingView);
            return true;
        }

        // The first spot beside the car with ground to stand on and nothing in the way.
        bool FindRoom(out Vector3 feet)
        {
            const float radius = 0.35f, height = 1.75f, gap = 0.1f;
            Quaternion level = Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f);
            foreach (Vector2 spot in StepOut)
            {
                Vector3 above = car.transform.position + level * new Vector3(spot.x, 1.5f, spot.y);
                feet = default;
                if (!Physics.Raycast(above, Vector3.down, out RaycastHit ground, 3.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (ground.normal.y < 0.7f) continue;
                feet = ground.point + Vector3.up * gap;

                int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (radius + gap), feet + Vector3.up * (height - radius),
                                                           radius, touching, ~0, QueryTriggerInteraction.Ignore);
                // A thin wall between the seat and the spot also counts as in the way.
                Vector3 seat = car.transform.position + Vector3.up * 0.7f, chest = feet + Vector3.up;
                if (count == 0 && !Blocked(seat, chest)) return true;
            }
            feet = default;
            return false;
        }

        bool Blocked(Vector3 from, Vector3 to)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(car.transform)) return true;
            return false;
        }

        void Say(string words)
        {
            if (hint != null && hint.text != words) hint.text = words;
        }
    }
}
