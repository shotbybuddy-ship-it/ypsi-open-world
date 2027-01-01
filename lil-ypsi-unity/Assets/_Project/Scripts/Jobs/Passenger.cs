using LilYpsi.People;
using UnityEngine;

namespace LilYpsi.Jobs
{
    /// <summary>
    /// The body of an AI passenger: waits at the curb, walks to the car, and walks away after the ride. It
    /// is only something to look at, so it has no physics and cannot be hit or get stuck.
    /// </summary>
    public class Passenger : MonoBehaviour
    {
        [SerializeField] PersonBody body;

        const float SeeFrom = 250f, CarSide = 1.25f, SeatHeight = 0.62f, WalkSpeed = 1.7f, StayFor = 5f;
        enum Doing { Nothing, Waiting, GettingIn, Leaving }
        Doing doing;
        Transform eye;
        GameObject looks;
        Vector3 from, to;
        float time, duration;
        bool onGround;

        public bool Waiting => doing is Doing.Waiting or Doing.GettingIn;
        /// <summary>True when there is somebody to see.</summary>
        public bool Visible => looks.activeSelf;

        void Awake()
        {
            looks = body.gameObject;
            eye = Camera.main.transform;
            if (doing == Doing.Nothing) looks.SetActive(false);
        }

        public void Hide()
        {
            doing = Doing.Nothing;
            if (looks != null) looks.SetActive(false);
        }

        public void WaitFor(RideRequest ride)
        {
            Hide();
            if (!ride.drawPassenger) return;
            Dress(ride);
            doing = Doing.Waiting;
            onGround = false;
            transform.position = from = ride.pickup.curb;
            Face(ride.pickup.road);
            body.Speed = 0f;
        }

        public void GetIn(Transform car, float seconds)
        {
            if (doing != Doing.Waiting) return;
            from = transform.position;
            to = BesideCar(car, from);
            Walk(Doing.GettingIn, seconds);
        }

        public void GetOut(Transform car, RideRequest ride)
        {
            if (!ride.drawPassenger) return;
            Dress(ride);
            to = OnGround(ride.dropoff.curb);
            from = BesideCar(car, to);
            looks.SetActive(true);
            Walk(Doing.Leaving, Vector3.Distance(from, to) / WalkSpeed);
        }

        void Walk(Doing what, float seconds)
        {
            (doing, time, duration) = (what, 0f, Mathf.Max(seconds, 0.1f));
            transform.position = from;
            Face(to);
        }

        void Update()
        {
            if (doing == Doing.Nothing) return;
            if (doing == Doing.Waiting)
            {
                bool near = (eye.position - from).sqrMagnitude < SeeFrom * SeeFrom;
                if (looks.activeSelf != near) looks.SetActive(near);
                // The map around the curb can still be loading when the ride starts.
                if (near && !onGround) transform.position = from = OnGround(from);
                return;
            }
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            transform.position = Vector3.Lerp(from, to, t);
            body.Speed = t < 1f ? Vector3.Distance(from, to) / duration : 0f;
            if (doing == Doing.GettingIn && t >= 1f || doing == Doing.Leaving && time > duration + StayFor) Hide();
        }

        // The door on the side of the curb.
        static Vector3 BesideCar(Transform car, Vector3 curb)
        {
            float side = Vector3.Dot(curb - car.position, car.right) >= 0f ? 1f : -1f;
            return car.position + car.right * (side * CarSide) - car.forward * 0.5f + Vector3.down * SeatHeight;
        }

        Vector3 OnGround(Vector3 spot)
        {
            onGround = Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore);
            return onGround ? hit.point : spot;
        }

        void Face(Vector3 spot)
        {
            Vector3 way = spot - transform.position;
            way.y = 0f;
            if (way.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(way);
        }

        // The same rider always looks the same.
        void Dress(RideRequest ride)
        {
            int look = 0;
            foreach (char c in ride.rider) look = look * 31 + c & 0xffff;
            body.Wear(CharacterProfile.Local(look));
        }
    }
}
