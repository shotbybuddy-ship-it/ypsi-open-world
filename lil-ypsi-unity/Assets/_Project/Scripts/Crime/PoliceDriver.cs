using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// The hands and feet of a computer driver. It follows a route in the right lane and slows for corners,
    /// or steers straight at a spot close by. When it gets nowhere it backs out, and says when that did not
    /// help either (Wedged), so the car can be put somewhere else.
    /// </summary>
    public class PoliceDriver
    {
        const float Lane = 1.7f, StuckAfter = 1.5f, BackFor = 1.3f, FreeAgain = 12f;
        const int MostTries = 3;

        readonly CarController car;
        readonly Transform body;
        float slow, backing, backSteer = 1f;
        int tries;
        Vector2 stuckAt;

        public Route Route { get; private set; }
        public float Along { get; private set; }
        public float Left => Route == null ? 0f : Route.Length - Along;
        public bool BackingUp => backing > 0f;
        /// <summary>It tried to get free a few times, and could not.</summary>
        public bool Wedged => tries >= MostTries;

        public PoliceDriver(CarController car) => (this.car, body) = (car, car.transform);

        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        public void Take(Route route) => (Route, Along) = (route, 0f);

        public void Forget()
        {
            Take(null);
            (slow, backing, tries) = (0f, 0f, 0);
        }

        /// <summary>Drives on along the route.</summary>
        /// <param name="most">Metres per second on a straight road.</param>
        /// <param name="room">Metres of free road ahead.</param>
        public void Follow(float dt, float most, float room)
        {
            if (Route == null) { Stop(); return; }
            Vector2 here = Flat(body.position);
            Along = Route.Closest(here, Along - 15f, Along + 60f).at;
            float speed = Mathf.Abs(car.ForwardSpeed), look = Along + 6f + speed * 0.55f;
            Vector2 way = WayAt(look), goal = Route.PointAt(look) + new Vector2(way.y, -way.x) * Lane;

            // Every bend ahead has a speed, and there is some distance left to brake for it.
            float allowed = most;
            Vector2 now = WayAt(Along + 2f);
            for (float d = 8f; d < 75f && Along + d < Route.Length; d += 9f)
            {
                float bend = Vector2.Angle(now, WayAt(Along + d));
                float there = Mathf.Lerp(most, 6.5f, bend / 75f);
                allowed = Mathf.Min(allowed, Mathf.Sqrt(there * there + 2f * 5.5f * Mathf.Max(d - 6f, 0f)));
            }
            allowed = Mathf.Min(allowed, Mathf.Sqrt(2f * 6f * Mathf.Max(Left - 3f, 0f)), Mathf.Sqrt(2f * 6f * Mathf.Max(room - 2f, 0f)));
            Steer(dt, goal, allowed, room < 5f);
        }

        Vector2 WayAt(float at)
        {
            at = Mathf.Min(at, Route.Length - 1f);
            Vector2 way = Route.PointAt(at + 1.5f) - Route.PointAt(at - 1.5f);
            return way == Vector2.zero ? Flat(body.forward).normalized : way.normalized;
        }

        /// <summary>Straight to a spot, without looking at roads.</summary>
        public void Aim(float dt, Vector3 goal, float speed) => Steer(dt, Flat(goal), speed, false);

        public void Stop() => car.SetInput(0f, 0f, true);

        void Steer(float dt, Vector2 goal, float wanted, bool waiting)
        {
            Vector2 here = Flat(body.position);
            float speed = car.ForwardSpeed;
            if (backing > 0f)
            {
                backing -= dt;
                car.SetInput(-1f, backSteer, false);
                if (backing <= 0f) slow = 0f;
                return;
            }
            if (tries > 0 && Vector2.Distance(here, stuckAt) > FreeAgain) tries = 0;

            float angle = Vector2.SignedAngle(goal - here, Flat(body.forward)); // right is positive
            // A goal behind the car needs a slow, tight turn.
            if (Mathf.Abs(angle) > 60f) wanted = Mathf.Min(wanted, 6f);
            slow = !waiting && wanted > 2.5f && Mathf.Abs(speed) < 0.8f ? slow + dt : 0f;
            if (slow > StuckAfter)
            {
                if (tries == 0) stuckAt = here;
                tries++;
                (backing, slow) = (BackFor + tries * 0.4f, 0f);
                backSteer = angle > 0f ? -1f : 1f;
                if (tries == 2) backSteer = -backSteer;
                return;
            }
            float steer = Mathf.Clamp(angle / Mathf.Max(car.FullSteer, 1f), -1f, 1f), more = wanted - speed;
            if (wanted < 0.5f && speed < 1f) car.SetInput(0f, steer, true);
            else car.SetInput(more > 0f ? Mathf.Clamp(more * 0.5f, 0.15f, 1f) : more < -2f ? -1f : 0f, steer, false);
        }
    }
}
