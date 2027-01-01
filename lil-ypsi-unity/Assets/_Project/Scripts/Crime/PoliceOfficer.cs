using System.Collections.Generic;
using LilYpsi.People;
using LilYpsi.Streaming;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// The officer of a cruiser, on foot. Steps out on the driver's side, runs after the player, and makes the arrest by
    /// staying close to them. Around houses the officer follows the way the player went. When the call is over, or the
    /// player drives off, the officer walks back to the car. It walks with the same WalkingPerson as the player, so the
    /// feet stay on the ground and stop at the same walls.
    /// </summary>
    public class PoliceOfficer : MonoBehaviour, IPoliceUnit
    {
        public enum Duty { Inside, Chasing, Searching, Returning }

        /// <summary>How much smaller the officer's view is than that of a cruiser: 47 m ahead and 10 m all around.</summary>
        public const float SightPart = 0.5f;
        /// <summary>Metres per second at 1, 2 and 3 stars. The player runs 6, and faster after a good meal.</summary>
        public static readonly float[] Speeds = { 5.7f, 5.7f, 6f, 6.3f };
        const float StopAt = 1.25f, ArmedFrom = 9f, LookEvery = 0.12f, Remember = 5f, SearchFor = 22f, SearchReach = 14f, GiveUpReturning = 14f, TrailStep = 1.2f, Radius = 0.3f;

        readonly List<Vector3> trail = new();
        readonly RaycastHit[] hits = new RaycastHit[16];
        CharacterController shape;
        WalkingPerson person;
        PersonBody body;
        PoliceDispatch dispatch;
        PoliceCar car;
        Vector3 goal, searchAt, still;
        float lookAt, seenAt, dutyAt, stillFor, sideUntil, aroundUntil, nextSearch;
        int side = 1;

        public string Name { get; private set; }
        public bool IsPlayer => false;
        public bool OnDuty => gameObject.activeSelf;
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public bool SeesSuspect { get; private set; }
        public bool Responding => Now is Duty.Chasing or Duty.Searching;
        public Duty Now { get; private set; }
        public PersonBody Body => body;
        public WalkingPerson Person => person;
        /// <summary>Seconds since the officer stepped out.</summary>
        public float Out { get; private set; }

        /// <summary>Waits inside the car, and is seen by nobody.</summary>
        internal static PoliceOfficer Make(PoliceCar car, PoliceDispatch dispatch)
        {
            var made = new GameObject(car.Name + " officer");
            made.SetActive(false);
            made.transform.SetParent(dispatch.transform, false);
            var shape = made.AddComponent<CharacterController>();
            (shape.height, shape.radius, shape.center, shape.slopeLimit, shape.stepOffset, shape.skinWidth) = (1.75f, Radius, new Vector3(0f, 0.9f, 0f), 50f, 0.35f, 0.03f);
            var officer = made.AddComponent<PoliceOfficer>();
            (officer.shape, officer.person, officer.car, officer.dispatch, officer.Name) = (shape, made.AddComponent<WalkingPerson>(), car, dispatch, made.name);
            officer.person.WaterHeight = -1000f; // the cruiser fetches an officer out of the river
            dispatch.Join(officer);
            return officer;
        }

        /// <param name="uniform">A number in PersonBody.Uniforms.</param>
        internal void StepOut(Vector3 feet, float yaw, int uniform)
        {
            gameObject.SetActive(true);
            if (body == null) body = PersonBody.MakeOfficer(transform, uniform, person); else body.WearUniform(uniform);
            person.MoveTo(feet, yaw);
            dispatch.PassThroughPlayersCar(shape);
            trail.Clear();
            (Out, stillFor, lookAt, nextSearch, SeesSuspect) = (0f, 0f, 0f, 0f, false);
            (seenAt, still, goal) = (Time.time, feet, feet);
            Go(Duty.Chasing);
        }

        internal void GetIn()
        {
            SeesSuspect = false;
            Now = Duty.Inside;
            if (body != null) body.Armed = false;
            gameObject.SetActive(false);
        }

        /// <summary>Back to the car.</summary>
        internal void Recall() { if (OnDuty && Now != Duty.Returning) Go(Duty.Returning); }

        /// <summary>The search is over and nobody was found.</summary>
        internal bool GaveUp => Now == Duty.Searching && Time.time - dutyAt > SearchFor;

        void Go(Duty what)
        {
            if (Now == what) return;
            (Now, dutyAt, stillFor) = (what, Time.time, 0f);
        }

        public void Hear(DispatchCall call)
        {
            if (Now == Duty.Searching) (nextSearch, dutyAt) = (0f, Time.time);
        }

        internal void Hold(bool on)
        {
            if (person.enabled == !on) return;
            person.enabled = !on;
            if (body != null && body.Rig != null) body.Rig.animator.speed = on ? 0f : 1f;
        }

        internal void Think(float dt, Suspect suspect)
        {
            Out += dt;
            if (Time.time >= lookAt)
            {
                lookAt = Time.time + LookEvery;
                Look(suspect);
            }
            Vector3 here = transform.position;
            bool busy = Now != Duty.Returning;
            float gap = Vector3.Distance(here, suspect.position);
            bool has = busy && SeesSuspect && gap < StopAt + (stillFor > 0f ? 0.35f : 0f);

            // Out of the way of somebody who drives at the officer.
            Vector3 way = Flat(goal - here), from = Flat(here - suspect.position);
            bool dive = !suspect.onFoot && suspect.velocity.magnitude > 5f && gap < 3f + suspect.velocity.magnitude * 0.7f && Vector3.Dot(suspect.velocity.normalized, from.normalized) > 0.8f;
            if (dive)
            {
                Vector3 across = Vector3.Cross(Vector3.up, suspect.velocity).normalized;
                way = across * (Vector3.Dot(from, across) < 0f ? -4f : 4f);
            }
            bool there = !dive && (has || way.magnitude < (Now == Duty.Chasing ? StopAt * 0.8f : 1f));
            // Stands still with a clear aim once the player has nowhere to go.
            body.Armed = busy && SeesSuspect && gap < ArmedFrom && there;
            if (there)
            {
                stillFor = has ? 1f : 0f;
                still = here;
                Face(has ? Flat(suspect.position - here) : transform.forward, dt);
                person.SetInput(0f, 0f, false, false);
                return;
            }

            stillFor = Vector3.Distance(here, still) > 0.8f ? 0f : stillFor + dt;
            if (stillFor == 0f) still = here;
            bool hop = stillFor > 0.7f && Mathf.Repeat(stillFor, 1.1f) < dt; // over a low fence, like the player
            if (stillFor > 2.2f) { side = -side; sideUntil = aroundUntil = Time.time + 1.5f; stillFor = 0.01f; }
            Vector3 to = dive ? way : Around(way);
            float off = Face(to, dt);
            bool calm = Now == Duty.Searching && !SeesSuspect;
            person.SprintTimes = Speeds[dispatch.Stars] / 6f;
            person.SetInput(off > 80f ? 0f : 1f, 0f, !calm, hop);
        }

        // ---- Where to ----

        void Look(Suspect suspect)
        {
            Vector3 here = transform.position;
            SeesSuspect = Now != Duty.Returning && Sees(suspect);
            if (Now == Duty.Returning) { goal = car.DoorSpot; return; }
            if (SeesSuspect) { seenAt = Time.time; Go(Duty.Chasing); }
            // Just around a corner the officer still knows which way they went.
            bool fresh = Time.time - seenAt < Remember;
            if (fresh && suspect.onFoot && (trail.Count == 0 || Vector3.Distance(trail[^1], suspect.position) > TrailStep)) trail.Add(suspect.position);
            if (trail.Count > 60) trail.RemoveAt(0);
            if (Now == Duty.Chasing && !fresh) { trail.Clear(); nextSearch = 0f; Go(Duty.Searching); }

            if (Now == Duty.Chasing)
            {
                if (SeesSuspect && Clear(here, suspect.position)) { trail.Clear(); goal = suspect.position; return; }
                // The newest of their steps that can be walked to in a straight line.
                int reached = trail.FindLastIndex(t => Vector3.Distance(t, here) < 1f);
                if (reached >= 0) trail.RemoveRange(0, reached + 1);
                for (int i = trail.Count - 1, tries = 0; i >= 0 && tries < 6; i -= Mathf.Max(1, trail.Count / 6), tries++)
                    if (Clear(here, trail[i])) { goal = trail[i]; return; }
                goal = trail.Count > 0 ? trail[0] : fresh ? suspect.position : here;
                return;
            }
            // First the place of the call, then a look around it.
            if (nextSearch == 0f)
            {
                searchAt = dispatch.LastKnown ?? here;
                (goal, nextSearch) = (searchAt, Time.time + 9f);
            }
            else if (Time.time > nextSearch || Flat(goal - here).magnitude < 1.6f)
            {
                Vector2 spot = Random.insideUnitCircle * SearchReach;
                (goal, nextSearch) = (new Vector3(searchAt.x + spot.x, here.y, searchAt.z + spot.y), Time.time + 4f);
            }
        }

        bool Sees(Suspect suspect)
        {
            if (suspect.hidden) return false;
            Vector3 eye = transform.position + Vector3.up * 1.6f, to = suspect.position + Vector3.up * (suspect.onFoot ? 1.3f : 0.6f) - eye;
            float away = to.magnitude;
            if (away > PoliceCar.SightLong * SightPart || away > PoliceCar.SightNear * SightPart && Vector3.Angle(transform.forward, to) > PoliceCar.SightHalf) return false;
            return dispatch.ClearLine(eye, eye + to);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // Room for a body all the way.
        bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 way = Flat(to - from);
            return Free(from, way, way.magnitude - 0.8f);
        }

        bool Free(Vector3 from, Vector3 way, float far)
        {
            if (far <= 0.05f) return true;
            int count = Physics.SphereCastNonAlloc(from + Vector3.up * 0.95f, Radius * 0.9f, way.normalized, hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (hits[i].collider is not CharacterController && hits[i].normal.y < 0.6f) return false;
            return true;
        }

        // Walls and cars in the way: the closest direction that is free. Keeps to one side all the way round, or the officer
        // would go back and forth behind a parked car for ever.
        Vector3 Around(Vector3 way)
        {
            float feel = Mathf.Min(2.4f, way.magnitude);
            if (Time.time > sideUntil && Free(transform.position, way, feel)) return way;
            bool going = Time.time < aroundUntil;
            for (int i = 0; i < 10; i++)
            {
                // Already on the way round: every direction on this side first. Otherwise the smallest turn of the two sides.
                int s = going ? i < 5 ? side : -side : i % 2 == 0 ? side : -side;
                float turn = 25f * (going ? i % 5 + 1 : i / 2 + 1);
                Vector3 other = Quaternion.Euler(0f, turn * s, 0f) * way;
                if (!Free(transform.position, other, feel)) continue;
                if (s != side) sideUntil = Time.time + 0.5f;
                (side, aroundUntil) = (s, Time.time + 1.5f);
                return other;
            }
            return way;
        }

        /// <summary>Turns to a direction, and says how many degrees are left.</summary>
        float Face(Vector3 way, float dt)
        {
            if (way.sqrMagnitude < 1e-4f) return 0f;
            float off = Vector3.SignedAngle(Flat(transform.forward), way, Vector3.up), step = Mathf.Clamp(off, -600f * dt, 600f * dt);
            person.Turn(step);
            return Mathf.Abs(off - step);
        }

        /// <summary>Close enough to the door, or there is no way back.</summary>
        internal bool AtTheCar => Now == Duty.Returning && (Flat(car.DoorSpot - transform.position).magnitude < 1.1f || Time.time - dutyAt > GiveUpReturning);
        internal float ReturningFor => Now == Duty.Returning ? Time.time - dutyAt : 0f;
    }
}
