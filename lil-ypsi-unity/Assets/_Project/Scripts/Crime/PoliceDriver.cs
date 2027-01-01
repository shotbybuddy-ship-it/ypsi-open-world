using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// The hands and feet of a computer driver. It follows a route in the right lane and slows for corners,
    /// or steers straight at a spot close by. When the route goes the other way it turns around in a few short
    /// moves, forwards and backwards, so it stays on the road. When it gets nowhere it backs out, and says when that did not
    /// help either (Wedged), so the car can be put somewhere else.
    /// </summary>
    public class PoliceDriver
    {
        const float Lane = 1.7f, StuckAfter = 1.5f, BackFor = 1.3f, FreeAgain = 12f;
        const int MostTries = 3;

        readonly CarController car;
        readonly Transform body;
        float slow, backing, backSteer = 1f, passing, passSide;
        const float Reversed = 110f, Straight = 35f, TurnSpeed = 4.5f, HalfRoad = 2.1f;
        const int MostMoves = 9;
        const float PassBy = 3.2f, LongestBack = 2.6f; // metres beside something that stands in the way, seconds

        int tries, gear, moves; // gear: 0 driving normally, 1 and -1 turning around, forwards or backwards
        Vector2 stuckAt;

        public Route Route { get; private set; }
        public float Along { get; private set; }
        public float Left => Route == null ? 0f : Route.Length - Along;
        public bool BackingUp => backing > 0f || gear < 0;
        public bool TurningAround => gear != 0;
        /// <summary>How hard it takes corners. 1 for a quiet patrol, more in a chase.</summary>
        public float Nerve { get; set; } = 1f;
        /// <summary>Metres per second it wants to go right now. 0 when it stands still on purpose.</summary>
        public float Asked { get; private set; }
        /// <summary>On its way around something.</summary>
        public bool Passing => passing > 0f;
        /// <summary>It tried to get free a few times, and could not.</summary>
        public bool Wedged => tries >= MostTries;

        public PoliceDriver(CarController car) => (this.car, body) = (car, car.transform);

        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        public void Take(Route route) => (Route, Along) = (route, 0f);

        public void Forget()
        {
            Take(null);
            (slow, backing, tries, gear, moves, passing, Asked) = (0f, 0f, 0, 0, 0, 0f, 0f);
        }

        /// <summary>Steers around something that stands in the way, for a while.</summary>
        /// <param name="side">-1 left of it, 1 right of it.</param>
        public void Pass(float side, float seconds) => (passSide, passing) = (side, Mathf.Max(passing, seconds));

        /// <summary>Gets off whatever it is pushing against: back, with the nose turning to a side, and then past it there.</summary>
        public void BackOut(float side)
        {
            if (backing > 0f) return;
            if (tries == 0) stuckAt = Flat(body.position);
            tries++;
            gear = 0;
            (backing, slow, backSteer) = (Mathf.Min(BackFor + tries * 0.3f, LongestBack), 0f, -side);
            (passSide, passing) = (side, backing + 2.4f);
        }

        /// <summary>Drives on along the route.</summary>
        /// <param name="most">Metres per second on a straight road.</param>
        /// <param name="room">Metres of free road ahead.</param>
        public void Follow(float dt, float most, float room)
        {
            if (Route == null && backing <= 0f) { Stop(); return; }
            if (Route == null) { Steer(dt, Flat(body.position + body.forward * 10f), most, false); return; }
            Vector2 here = Flat(body.position);
            Along = Route.Closest(here, Along - 15f, Along + 60f).at;
            if (backing <= 0f && TurnAround(dt, here)) return;
            float speed = Mathf.Abs(car.ForwardSpeed), look = Along + 6f + speed * 0.55f;
            Vector2 way = WayAt(look), goal = Route.PointAt(look) + new Vector2(way.y, -way.x) * Lane;

            // Every bend ahead has a speed, and there is some distance left to brake for it.
            float allowed = most;
            Vector2 now = WayAt(Along + 2f);
            for (float d = 8f; d < 75f && Along + d < Route.Length; d += 9f)
            {
                float bend = Vector2.Angle(now, WayAt(Along + d));
                float there = Mathf.Lerp(most, (bend > 75f ? Mathf.Lerp(6.5f, 4.5f, (bend - 75f) / 60f) : 6.5f) * Nerve, bend / 75f);
                allowed = Mathf.Min(allowed, Mathf.Sqrt(there * there + 2f * 5.5f * Nerve * Mathf.Max(d - 6f, 0f)));
            }
            allowed = Mathf.Min(allowed, Mathf.Sqrt(2f * 6f * Mathf.Max(Left - 3f, 0f)), Mathf.Sqrt(2f * 6f * Mathf.Max(room - 2f, 0f)));
            Steer(dt, goal, allowed, room < 5f && passing <= 0f);
        }

        // Turning around on an ordinary street takes more room than there is. So: left until the edge of the
        // road, back the other way, and again, until the nose points along the route.
        bool TurnAround(float dt, Vector2 here)
        {
            Asked = TurnSpeed;
            Vector2 way = WayAt(Along + 2f), nose = Flat(body.forward);
            float off = Vector2.Angle(way, nose), speed = car.ForwardSpeed;
            if (gear == 0)
            {
                if (off < Reversed) return false;
                (gear, moves, slow) = (1, 0, 0f);
            }
            if (off < Straight) { gear = 0; return false; }
            if (gear > 0 && speed > TurnSpeed + 1.5f) { car.SetInput(-1f, 0f, false); return true; } // first slow down

            // Metres from the middle of the road, and whether this move takes it further out.
            Vector2 side = new(way.y, -way.x);
            float out1 = Vector2.Dot(here - Route.PointAt(Along), side), going = Vector2.Dot(nose, side) * gear;
            slow = Mathf.Abs(speed) < 0.5f ? slow + dt : 0f;
            if (out1 * going > 0f && Mathf.Abs(out1) > HalfRoad && speed * gear > -0.2f || slow > 1.1f)
            {
                (gear, slow) = (-gear, 0f);
                if (++moves > MostMoves) { (gear, tries) = (0, MostTries); return false; } // no room at all: help
            }
            // Always round the same way, whichever way the wheels roll.
            float turn = Vector2.SignedAngle(nose, way) > 0f ? -1f : 1f;
            if (off > 165f) turn = -1f;
            float push = Mathf.Abs(speed) > TurnSpeed * 0.7f && speed * gear > 0f ? 0f : gear * 0.8f;
            car.SetInput(push, turn * gear, false);
            return true;
        }

        Vector2 WayAt(float at)
        {
            at = Mathf.Min(at, Route.Length - 1f);
            Vector2 way = Route.PointAt(at + 1.5f) - Route.PointAt(at - 1.5f);
            return way == Vector2.zero ? Flat(body.forward).normalized : way.normalized;
        }

        /// <summary>Straight to a spot, without looking at roads.</summary>
        public void Aim(float dt, Vector3 goal, float speed)
        {
            gear = 0;
            Steer(dt, Flat(goal), speed, false);
        }

        public void Stop()
        {
            (Asked, slow) = (0f, 0f);
            car.SetInput(0f, 0f, true);
        }

        void Steer(float dt, Vector2 goal, float wanted, bool waiting)
        {
            Vector2 here = Flat(body.position);
            float speed = car.ForwardSpeed;
            Asked = wanted;
            if (passing > 0f)
            {
                passing -= dt;
                Vector2 to = (goal - here).normalized;
                goal += new Vector2(to.y, -to.x) * (passSide * PassBy);
                wanted = Mathf.Min(wanted, 9f);
            }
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
                (backing, slow) = (Mathf.Min(BackFor + tries * 0.4f, LongestBack), 0f);
                backSteer = passing > 0f ? -passSide : angle > 0f ? -1f : 1f;
                if (tries == 2 && passing <= 0f) backSteer = -backSteer;
                return;
            }
            float steer = Mathf.Clamp(angle / Mathf.Max(car.FullSteer, 1f), -1f, 1f), more = wanted - speed;
            if (wanted < 0.5f && speed < 1f) car.SetInput(0f, steer, true);
            else car.SetInput(more > 0f ? Mathf.Clamp(more * 0.5f, 0.15f, 1f) : more < -2f ? -1f : 0f, steer, false);
        }
    }
}
