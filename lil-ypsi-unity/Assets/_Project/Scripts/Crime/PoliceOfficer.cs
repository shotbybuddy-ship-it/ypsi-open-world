using System.Collections.Generic;
using LilYpsi.Combat;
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
    /// feet stay on the ground and stop at the same walls. When the player has a pistol, officers keep their distance and shoot:
    /// they stand still, take aim long enough to be seen, and fire. Between shots SWAT moves in from the side.
    /// </summary>
    public class PoliceOfficer : MonoBehaviour, IPoliceUnit, ITarget
    {
        public enum Duty { Inside, Chasing, Searching, Returning }

        /// <summary>How much smaller the officer's view is than that of a cruiser: 47 m ahead and 10 m all around.</summary>
        public const float SightPart = 0.5f;
        /// <summary>Metres per second at 1, 2 and 3 stars. The player runs 6, and faster after a good meal.</summary>
        public static readonly float[] Speeds = { 5.7f, 5.7f, 6f, 6.3f };
        const float StopAt = 1.25f, ArmedFrom = 9f, LookEvery = 0.12f, Remember = 5f, SearchFor = 22f, SearchReach = 14f, GiveUpReturning = 14f, TrailStep = 1.2f, Radius = 0.3f;

        /// <summary>How much a patrol officer and SWAT can take. A bullet is 25, and the three punches together 49.</summary>
        public const float Tough = 60f, SwatTough = 150f;
        /// <summary>Seconds an officer takes aim, in which the player can see it and move.</summary>
        public const float AimTime = 0.95f, SwatAimTime = 0.7f;
        /// <summary>Metres from the front door where officers wait for somebody inside. Enough for the player to get going.</summary>
        public const float PostAway = 7f;
        const float Gunfight = 32f, Settled = 0.16f, OnTheGround = 7f, BurstGap = 0.17f, Hurts = 9f, SwatHurts = 8f;

        readonly List<Vector3> trail = new();
        readonly RaycastHit[] hits = new RaycastHit[16];
        CharacterController shape;
        WalkingPerson person;
        PersonBody body;
        PoliceDispatch dispatch;
        PoliceCar car;
        Vector3 goal, searchAt, still;
        float lookAt, seenAt, dutyAt, stillFor, sideUntil, aroundUntil, nextSearch;
        int side = 1, burst;
        float stunnedUntil, downAt, rest, aimed, nextShot;
        Vector3 aimAt;
        Vector3? post; // where this officer waits in front of a house

        public string Name { get; private set; }
        public bool IsPlayer => false;
        public bool OnDuty => gameObject.activeSelf;
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public bool SeesSuspect { get; private set; }
        public bool Responding => !Downed && Now is Duty.Chasing or Duty.Searching;
        public Duty Now { get; private set; }
        public PersonBody Body => body;
        public Health Health { get; private set; } = new(Tough);
        public bool Downed => Health.Down;
        /// <summary>Just hit: cannot run, shoot or make an arrest.</summary>
        public bool Stunned => Downed || Time.time < stunnedUntil;
        public Vector3 Feet => transform.position;
        public float Tall => body != null ? body.Height : 1.78f;
        public bool CanBeHit => OnDuty && !Downed;
        bool IsSwat => body.Uniform == PersonBody.Swat;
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
            Health = new Health(uniform == PersonBody.Swat ? SwatTough : Tough);
            body.Down = body.Fighting = false;
            (stunnedUntil, rest, aimed, burst) = (0f, Random.Range(0.1f, 0.5f), 0f, 0);
            Targets.Add(this);
            dispatch.PassThroughPlayersCar(shape);
            trail.Clear();
            post = null;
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

        void OnDisable() => Targets.Remove(this);

        /// <summary>Back to the car.</summary>
        internal void Recall() { if (OnDuty && !Downed && Now != Duty.Returning) Go(Duty.Returning); }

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

        /// <summary>Punched or shot by the player.</summary>
        public void Take(HitKind kind, Vector3 way, float strength)
        {
            if (!CanBeHit) return;
            Health.Damage(Hits.Damage(kind) * strength);
            person.Push(way * (Hits.Push(kind) * (IsSwat ? 0.6f : 1f)));
            body.Flinch(way, kind == HitKind.Elbow ? 1.4f : 1f);
            stunnedUntil = Time.time + Hits.Stagger(kind) * (IsSwat ? 0.6f : 1f);
            (aimed, burst) = (0f, 0);
            if (Downed)
            {
                (downAt, SeesSuspect, body.Down, body.Armed) = (Time.time, false, true, false);
                person.SetInput(0f, 0f, false, false);
            }
            dispatch.Hit(this, kind);
        }

        internal void Think(float dt, Suspect suspect)
        {
            Out += dt;
            if (Stunned)
            {
                if (!Downed) body.Armed = false;
                person.SetInput(0f, 0f, false, false);
                return;
            }
            if (Time.time >= lookAt)
            {
                lookAt = Time.time + LookEvery;
                Look(suspect);
            }
            Vector3 here = transform.position;
            bool busy = Now != Duty.Returning;
            float gap = Vector3.Distance(here, suspect.position);
            bool fights = busy && SeesSuspect && dispatch.Danger && suspect.onFoot && gap < Gunfight;
            if (fights && Shoots(dt, suspect, gap)) return;
            if (!fights) (aimed, burst) = (0f, 0);
            bool has = !fights && busy && SeesSuspect && gap < StopAt + (stillFor > 0f ? 0.35f : 0f);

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
            body.Armed = fights || busy && SeesSuspect && gap < ArmedFrom && there;
            if (there)
            {
                stillFor = has ? 1f : 0f;
                still = here;
                Face(has || post != null ? Flat(suspect.position - here) : transform.forward, dt); // at a post: eyes on the door
                person.SetInput(0f, 0f, false, false);
                return;
            }

            stillFor = Vector3.Distance(here, still) > 0.8f ? 0f : stillFor + dt;
            if (stillFor == 0f) still = here;
            bool hop = stillFor > 0.7f && Mathf.Repeat(stillFor, 1.1f) < dt; // over a low fence, like the player
            if (stillFor > 2.2f) { side = -side; sideUntil = aroundUntil = Time.time + 1.5f; stillFor = 0.01f; }
            Vector3 to = dive ? way : Around(way);
            float off = Face(to, dt);
            bool calm = Now == Duty.Searching && !SeesSuspect && post == null;
            person.SprintTimes = Speeds[dispatch.Stars] / 6f;
            person.SetInput(off > 80f ? 0f : 1f, 0f, !calm, hop);
        }

        // ---- Shooting ----

        // True while standing still to shoot. False: goal is where to go in the meantime.
        bool Shoots(float dt, Suspect suspect, float gap)
        {
            Vector3 here = transform.position, from = Flat(here - suspect.position), chest = suspect.position + Vector3.up * 1.2f;
            rest -= dt;
            float near = IsSwat ? 8f : 13f;
            if (rest > 0f && burst == 0 && aimed <= 0f && gap > near)
            {
                // Closer, and not all of them from the same side.
                Vector3 spot = suspect.position + Quaternion.Euler(0f, (IsSwat ? 38f : 12f) * side, 0f) * from.normalized * (near * 0.85f);
                goal = Clear(here, spot) ? spot : suspect.position;
                return false;
            }
            body.Armed = true;
            person.SetInput(0f, 0f, false, false);
            (stillFor, still) = (0f, here);
            float off = Face(-from, dt);
            if (rest > 0f) return true;

            float takes = IsSwat ? SwatAimTime : AimTime;
            if (burst == 0)
            {
                if (off > 15f || Mathf.Abs(person.Speed) > 0.8f) return true;
                aimed += dt;
                // The last moment it does not follow any more: whoever moves then is missed.
                if (aimed < takes - Settled || aimAt == default) aimAt = chest;
                dispatch.Aims(car, body.Muzzle, aimAt, Mathf.Clamp01(aimed / takes));
                if (aimed < takes) return true;
                (burst, nextShot) = (IsSwat ? 3 : Random.value < 0.35f ? 2 : 1, 0f);
            }
            nextShot -= dt;
            if (nextShot > 0f) return true;
            Fire(suspect);
            (burst, nextShot) = (burst - 1, BurstGap);
            if (burst == 0) (aimed, rest, aimAt) = (0f, IsSwat ? Random.Range(0.9f, 1.5f) : Random.Range(1.3f, 2.2f), default);
            return true;
        }

        void Fire(Suspect suspect)
        {
            Vector3 from = body.Muzzle;
            float wide = (IsSwat ? 1.5f : 2.2f) * (suspect.velocity.magnitude > 3f ? 1.7f : 1f);
            Vector2 off = Random.insideUnitCircle * wide;
            Vector3 way = Quaternion.LookRotation(aimAt - from) * Quaternion.Euler(off.y, off.x, 0f) * Vector3.forward;
            float wall = Targets.Wall(from, way, Hits.Range, out _);
            bool hit = Targets.Crosses(from, way, suspect.position, 1.78f, out float away) && away < wall;
            body.Kick();
            dispatch.Fires(car, from, from + way * (hit ? away : wall), hit ? IsSwat ? SwatHurts : Hurts : 0f);
        }

        // ---- Where to ----

        void Look(Suspect suspect)
        {
            Vector3 here = transform.position;
            SeesSuspect = Now != Duty.Returning && Sees(suspect);
            if (Now == Duty.Returning) { goal = car.DoorSpot; post = null; return; }
            if (dispatch.StakeOut is Vector3 porch)
            {
                // Waiting for somebody in a house, for as long as it takes.
                Go(Duty.Searching);
                (dutyAt, nextSearch) = (Time.time, 0f);
                trail.Clear();
                goal = post ??= Post(porch);
                return;
            }
            post = null;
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

        // In front of the door with nothing in between, on the side where the cruiser stands.
        Vector3 Post(Vector3 porch)
        {
            Vector3 way = Flat(car.Position - porch).normalized;
            float lean = car.Number * 24f;
            foreach (float turn in new[] { 0f, 25f, -25f, 50f, -50f, 75f, -75f })
            {
                Vector3 to = Quaternion.Euler(0f, turn + lean, 0f) * way;
                if (Free(porch, to, PostAway)) return porch + to * PostAway;
            }
            return porch + way * PostAway;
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
        internal bool AtTheCar => Downed ? Time.time - downAt > OnTheGround : Now == Duty.Returning && (Flat(car.DoorSpot - transform.position).magnitude < 1.1f || Time.time - dutyAt > GiveUpReturning);
        internal float ReturningFor => Now == Duty.Returning ? Time.time - dutyAt : 0f;
    }
}
