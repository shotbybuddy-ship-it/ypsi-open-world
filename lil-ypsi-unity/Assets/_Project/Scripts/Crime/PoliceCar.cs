using LilYpsi.Core;
using LilYpsi.People;
using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using LilYpsi.World;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>
    /// A YPD cruiser driven by the computer. Without a call it patrols the streets. On a call it follows the
    /// roads to where the player was seen last, looks around there, and once it sees them it tries to box them
    /// in. PoliceDispatch says which cars go and puts them on the road.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class PoliceCar : MonoBehaviour, IPoliceUnit
    {
        [SerializeField] Renderer red, blue;
        [SerializeField] Material redOn, redOff, blueOn, blueOff;
        [SerializeField] AudioSource siren;
        [Tooltip("Red and blue light on the street and the walls.")]
        [SerializeField] CityLight redBeam, blueBeam;

        /// <summary>A cruiser on a call that gets less far than this in this time backs out and goes around, in metres and seconds.</summary>
        public const float StuckReach = 2.5f, StuckTime = 2.5f;
        /// <summary>How close to somebody on foot, and to the place of a call, the officer steps out.</summary>
        public const float FootFrom = 22f, SceneReach = 45f;
        const float SceneClose = 20f, BlockedFor = 4f, TooFarToWalk = 110f;

        /// <summary>The cone in front of the car, and how close it notices anybody, in metres.</summary>
        public const float SightLong = 95f, SightHalf = 55f, SightNear = 20f;
        // How a cruiser drives: on patrol, and with 1, 2 and 3 stars. The player's beater does 30 m/s, pulls 9 and grips 1.65.
        static readonly (float topSpeed, float acceleration, float grip, float nerve)[] tunes = { (33f, 8.5f, 1.35f, 1f), (37.5f, 11f, 1.73f, 1.18f), (41.5f, 12.5f, 1.77f, 1.23f), (45.5f, 14f, 1.81f, 1.29f) };
        // Metres per second they dare on a straight road.
        static readonly float[] chaseSpeed = { 25f, 30.5f, 34f, 37.5f };
        const float PatrolSpeed = 11f, LookEvery = 0.12f, AskEvery = 1.2f, Close = 45f, YelpFrom = 70f, Searching = 150f, RamSpeed = 4f, Holding = 6.4f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        CarController car;
        Rigidbody body;
        PoliceDispatch dispatch;
        PoliceDriver driver;
        PoliceLights lights;
        PoliceOfficer officer;
        float hurtUntil; // its officer was knocked out, and another car has to come
        float lookAt, askAt, room = 100f, onRoadsUntil, upsideDown;
        float stillFor, blockedUntil, noDoorUntil;
        Vector3 anchor;
        Rigidbody blocker;
        bool blocked, reversedWay;
        Vector2 asked;
        Vector3 before;
        int slot;
        bool searching;
        float late, waiting, nearest;
        int tuned = -1;

        internal int Number { get; private set; }
        public string Name { get; private set; }
        public bool IsPlayer => false;
        public bool OnDuty => gameObject.activeSelf;
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public bool SeesSuspect { get; private set; }
        public bool Responding { get; private set; }
        public CarController Car => car;
        public PoliceDriver Driver => driver;
        public bool RedLight => lights.Red;
        public bool BlueLight => lights.Blue;
        public bool SirenOn => lights.SirenOn;
        /// <summary>The officer, in the car or out of it. Null as long as nobody ever stepped out.</summary>
        public PoliceOfficer Officer => officer;
        public bool OfficerOut => officer != null && officer.OnDuty;
        /// <summary>How often it had to get itself free since it was put on the road.</summary>
        public int Recoveries { get; private set; }
        /// <summary>Beside the driver's door.</summary>
        public Vector3 DoorSpot => transform.TransformPoint(new Vector3(StepOut[0].x, 0f, StepOut[0].y));
        /// <summary>It gave up getting free, lies on its roof, or waits for ever behind a parked car.</summary>
        public bool NeedsHelp => !OfficerOut && (driver.Wedged || upsideDown > 2.5f || waiting > 6f);

        /// <summary>It can take a call at a place: not stuck, and its officer is not busy somewhere else.</summary>
        internal bool CanTake(Vector3 place) => !NeedsHelp && Time.time >= hurtUntil && (!OfficerOut || officer.SeesSuspect || Vector3.Distance(transform.position, place) < 90f);

        /// <summary>On a call for a while and still not there, maybe on the wrong side of the river.</summary>
        internal bool Late => Responding && (late > 10f || late > 0.4f && driver.Route != null && driver.Left > 520f);

        internal void Begin(PoliceDispatch dispatch, int number)
        {
            this.dispatch = dispatch;
            (Number, Name) = (number, "YPD " + (number + 1));
            car = GetComponent<CarController>();
            body = GetComponent<Rigidbody>();
            car.FallLimit = -1000f; // the dispatch takes care of a car in the river
            driver = new PoliceDriver(car);
            lights = new PoliceLights(red, blue, redOn, redOff, blueOn, blueOff, siren, redBeam, blueBeam);
        }

        public void Hear(DispatchCall call)
        {
            askAt = 0f; // go there now, not in a second
            if (OfficerOut && !officer.SeesSuspect && Vector3.Distance(transform.position, call.where) > 90f) officer.Recall();
        }

        /// <summary>Somewhere on the road, standing still.</summary>
        public void PutAt(Vector3 spot, Vector2 way)
        {
            gameObject.SetActive(true);
            Quaternion turn = Quaternion.LookRotation(new Vector3(way.x, 0f, way.y));
            car.SetStart(spot + Vector3.up * 0.65f, turn);
            car.ResetToStart();
            transform.SetPositionAndRotation(car.StartPosition, turn);
            driver.Forget();
            late = waiting = hurtUntil = 0f;
            nearest = float.MaxValue;
            (askAt, upsideDown, SeesSuspect, onRoadsUntil, before) = (0f, 0f, false, 0f, Vector3.zero);
            (stillFor, blockedUntil, noDoorUntil, anchor, Recoveries, blocked, reversedWay) = (0f, 0f, 0f, transform.position, 0, false, false);
        }

        internal void TakeOff()
        {
            SeesSuspect = Responding = false;
            if (OfficerOut) officer.GetIn();
            gameObject.SetActive(false);
        }

        /// <param name="slot">0 comes from behind, 1 cuts off the way ahead, 2 comes beside.</param>
        public void Send(bool responding, int slot)
        {
            this.slot = slot;
            if (Responding == responding) return;
            Responding = responding;
            waiting = 0f;
            late = 0f;
            nearest = float.MaxValue;
            driver.Take(null);
            askAt = 0f;
        }

        internal void Hold(bool still)
        {
            car.Hold(still);
            if (OfficerOut) officer.Hold(still);
            if (still) lights.Pause();
        }

        internal void Think(float dt)
        {
            Suspect suspect = dispatch.Suspect;
            if (Time.time >= lookAt)
            {
                lookAt = Time.time + LookEvery;
                SeesSuspect = !OfficerOut && Sees(suspect); // nobody in it
                room = RoomAhead();
                blocked = blocker != null && blocker.linearVelocity.sqrMagnitude < 1f && !(dispatch.IsPlayersCar(blocker) && !suspect.onFoot);
            }
            bool siren = Responding && !OfficerOut;
            lights.Show(dt, Responding || OfficerOut, siren, siren && SeesSuspect && Vector3.Distance(suspect.position, transform.position) < YelpFrom);
            Tune(Responding ? dispatch.Stars : 0);
            upsideDown = transform.up.y < 0.35f ? upsideDown + dt : 0f;
            if (OfficerOut)
            {
                driver.Stop();
                late = waiting = stillFor = 0f;
                anchor = transform.position;
                WithOfficer(dt, suspect);
                return;
            }
            // A parked car in the lane: start steering around it in time.
            if (blocked && room < 6f + Mathf.Abs(car.ForwardSpeed) * 1.2f && !driver.Passing && !driver.TurningAround && !Holds(suspect)) driver.Pass(FreeSide(), 1.3f);
            if (!Responding) Patrol(dt);
            else if (!StepsOut(suspect)) Pursue(dt, suspect);
            Progress(dt, suspect);
        }

        // ---- Getting free ----

        // The suspect's car is right here and stands still, so waiting beside it is the job.
        bool Holds(Suspect suspect) => Responding && !suspect.onFoot && suspect.velocity.magnitude < 3f && Vector3.Distance(suspect.position, transform.position) < Holding * 2f;

        // A car that wants to drive and gets nowhere: against a parked car, a curb, a house, whatever it is.
        void Progress(float dt, Suspect suspect)
        {
            bool tries = driver.Asked > 1.5f || blocked && room < 5f;
            if (!tries || Holds(suspect) || driver.BackingUp || driver.TurningAround || Vector3.Distance(transform.position, anchor) > StuckReach)
            {
                (anchor, stillFor) = (transform.position, 0f);
                return;
            }
            stillFor += dt;
            if (stillFor < StuckTime) return;
            stillFor = 0f;
            Recoveries++;
            blockedUntil = Time.time + BlockedFor;
            driver.BackOut(FreeSide());
            // A new way: the second time one that starts in the other direction, if there is one.
            reversedWay = Responding && Recoveries % 2 == 0;
            onRoadsUntil = Time.time + 5f;
            if (Responding) { Ask(asked == default ? Gps.Flat(dispatch.LastKnown ?? suspect.position) : asked, true); reversedWay = false; }
        }

        // Which side of the thing in front has room. Left when both do: that is the middle of the road.
        float FreeSide()
        {
            float lean = -1f;
            if (blocked && blocker != null && transform.InverseTransformPoint(blocker.worldCenterOfMass).x < -0.3f) lean = 1f;
            if (Open(lean) || !Open(-lean)) return lean;
            return -lean;

            bool Open(float side)
            {
                int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(new Vector3(side * 2.9f, 1f, 4.5f)), new Vector3(0.9f, 0.5f, 2.6f), near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++) if (near[i].attachedRigidbody != body) return false;
                return true;
            }
        }

        // ---- The officer ----

        // True while it stops to let the officer out.
        bool StepsOut(Suspect suspect)
        {
            if (Time.time < noDoorUntil || Time.time < hurtUntil || dispatch.Arrested || transform.up.y < 0.7f) return false;
            float gap = Vector3.Distance(suspect.position, transform.position);
            bool still = suspect.velocity.magnitude < 3f, close = suspect.onFoot && SeesSuspect && gap < FootFrom;
            bool scene = false;
            if (!dispatch.InSight && dispatch.Scene is Vector3 place && (suspect.onFoot || !dispatch.SceneChecked))
            {
                float away = Vector3.Distance(place, transform.position);
                scene = away < SceneClose || away < SceneReach && driver.Route != null && !driver.TurningAround && Vector2.Distance(asked, Gps.Flat(place)) < 25f && driver.Left < 14f;
            }
            // Stuck, but close: then the rest of the way on foot.
            Vector3 goal = dispatch.InSight ? suspect.position : dispatch.LastKnown ?? suspect.position;
            bool near = Time.time < blockedUntil && (suspect.onFoot || still) && Vector3.Distance(goal, transform.position) < SceneReach;
            if (!close && !scene && !near) return false;
            driver.Stop();
            if (body.linearVelocity.magnitude > 1f) return true;
            if (!FindDoor(out Vector3 feet, out float yaw)) { noDoorUntil = Time.time + 3f; return false; }
            if (officer == null) officer = PoliceOfficer.Make(this, dispatch);
            officer.StepOut(feet, yaw, dispatch.Stars >= WantedLevel.Most ? PersonBody.Swat : slot % 2);
            SeesSuspect = false;
            if (scene) dispatch.SceneChecked = true;
            return true;
        }

        void WithOfficer(float dt, Suspect suspect)
        {
            officer.Think(dt, suspect);
            bool droveOff = !suspect.onFoot && dispatch.InSight && suspect.velocity.magnitude > 5f && Vector3.Distance(officer.Position, suspect.position) > 12f;
            bool lost = !officer.SeesSuspect && Vector3.Distance(officer.Position, transform.position) > TooFarToWalk;
            if (!dispatch.Arrested && (!Responding || droveOff || lost || officer.GaveUp || dispatch.InWater(officer.Position))) officer.Recall();
            if (!officer.AtTheCar && !(officer.ReturningFor > 2.5f && !dispatch.Watched(officer.Position)) && !dispatch.InWater(officer.Position)) return;
            if (officer.Downed) hurtUntil = Time.time + 25f;
            officer.GetIn();
            (askAt, lookAt, late, nearest) = (0f, 0f, 0f, float.MaxValue);
            noDoorUntil = Time.time + 2f;
            driver.Forget();
        }

        // Beside the car, the driver's door first. The same spots as for the player. x is right, z is forward.
        static readonly Vector2[] StepOut = { new(-1.6f, 0.2f), new(1.6f, 0.2f), new(0f, -2.9f), new(0f, 2.9f) };
        readonly Collider[] near = new Collider[8];

        bool FindDoor(out Vector3 feet, out float yaw)
        {
            const float radius = 0.3f;
            Quaternion level = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            yaw = transform.eulerAngles.y;
            foreach (Vector2 door in StepOut)
            {
                feet = default;
                if (!Physics.Raycast(transform.position + level * new Vector3(door.x, 1.5f, door.y), Vector3.down, out RaycastHit ground, 3.5f, ~0, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.7f || ground.rigidbody != null) continue;
                feet = ground.point + Vector3.up * 0.06f;
                if (Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (radius + 0.1f), feet + Vector3.up * (1.75f - radius), radius, near, ~0, QueryTriggerInteraction.Ignore) > 0) continue;
                // A thin wall between the seat and the spot also counts as in the way.
                if (!dispatch.ClearLine(transform.position + Vector3.up * 0.7f, feet + Vector3.up)) continue;
                if (door.y == StepOut[0].y) yaw += door.x < 0f ? -90f : 90f;
                return true;
            }
            feet = default;
            return false;
        }

        void Tune(int stars)
        {
            if (tuned == stars) return;
            tuned = stars;
            (float topSpeed, float acceleration, float grip, float nerve) = tunes[stars];
            car.Tune(topSpeed, acceleration, grip);
            driver.Nerve = nerve;
        }

        void Patrol(float dt)
        {
            if (driver.Route == null || driver.Left < 25f && !driver.TurningAround) Wander(Gps.Flat(dispatch.Suspect.position), 380f);
            waiting = room < 4f && body.linearVelocity.magnitude < 0.5f ? waiting + dt : 0f;
            driver.Follow(dt, PatrolSpeed, room);
        }

        void Pursue(float dt, Suspect suspect)
        {
            float top = chaseSpeed[dispatch.Stars], gap = Vector3.Distance(suspect.position, transform.position);
            if (SeesSuspect && gap < Close && Time.time > onRoadsUntil)
            {
                float fast = suspect.velocity.magnitude;
                Vector3 goal = suspect.position + suspect.velocity * Mathf.Clamp(gap / 30f, 0f, 0.8f);
                float stopAt = suspect.onFoot ? 3.4f : 4.6f;
                if (!suspect.onFoot)
                {
                    Vector3 ahead = suspect.forward, side = Vector3.Cross(Vector3.up, ahead);
                    if (slot == 1) goal += ahead * (fast > 3f ? 9f : 5f);
                    else if (slot == 2) goal += side * (Vector3.Dot(transform.position - suspect.position, side) > 0f ? 2.6f : -2.6f) + ahead * 2f;
                }
                // Up to the player quickly, then with them, never through them.
                float speed = Mathf.Min(top, fast + Mathf.Max(gap - stopAt, 0f) * 0.9f);
                if (fast < 3f && !suspect.onFoot)
                {
                    // They have the car: stand still. Pushing on would only shove it out of reach again.
                    if (gap < Holding) { driver.Stop(); return; }
                    speed = Mathf.Min(speed, room * 0.9f); // and no pushing of the cruiser in front
                }
                if (gap < stopAt + 0.8f && fast < 1.5f) { driver.Stop(); return; }
                driver.Aim(dt, goal, speed);
                if (driver.BackingUp) onRoadsUntil = Time.time + 4f;
                return;
            }

            Vector3 spot = dispatch.InSight || dispatch.LastKnown == null ? suspect.position : dispatch.LastKnown.Value;
            bool there = !dispatch.InSight && Vector3.Distance(spot, transform.position) < 28f;
            Vector2 to = Gps.Flat(spot);
            // Only one that gets no closer is late. Taking away a car that is well on its way cost more time than it saved.
            float left = driver.Route == null ? float.MaxValue : driver.Left;
            if (left < nearest - 12f) (nearest, late) = (left, 0f);
            late = there || searching || SeesSuspect || Vector3.Distance(spot, transform.position) < 90f ? 0f : late + dt;
            if (there || !dispatch.InSight && driver.Route != null && driver.Left > 15f && searching)
            {
                // Nobody here: look in the streets around.
                if (!searching || driver.Left < 20f && !driver.TurningAround) Wander(to, Searching);
                searching = true;
                driver.Follow(dt, 15f, room);
                return;
            }
            searching = false;
            if (dispatch.InSight && slot > 0 && !suspect.onFoot) to += Gps.Flat(suspect.velocity) * 3.5f; // not behind, but across the way
            if (driver.Route == null || Vector2.Distance(asked, to) > 22f || driver.Left < 10f) Ask(to, false);
            driver.Follow(dt, top, blocked ? Mathf.Max(room, 3.5f) : 100f);
        }

        // To some place around here. Of a few, the first one it can drive to without turning around.
        void Wander(Vector2 middle, float reach)
        {
            Vector2 nose = Gps.Flat(transform.forward).normalized;
            for (int i = 0; i < 8; i++)
            {
                Ask(dispatch.SomewhereNear(middle, reach), true);
                Route way = driver.Route;
                if (way == null || way.Length < 40f || dispatch.KeepsOff(way)) continue;
                if (Vector2.Dot(way.PointAt(4f) - way.PointAt(0f), nose) > 0f && !way.turns.Exists(t => t.kind == TurnKind.UTurn)) return;
            }
        }

        void Ask(Vector2 to, bool now)
        {
            if (!now && Time.time < askAt) return;
            askAt = Time.time + AskEvery;
            asked = to;
            driver.Take(dispatch.Roads.Find(Gps.Flat(transform.position), to, Gps.Flat(transform.forward).normalized * (reversedWay ? -1f : 1f)));
        }

        /// <summary>In the cone or very close, and nothing solid in between.</summary>
        bool Sees(Suspect suspect)
        {
            if (suspect.hidden) return false;
            Vector3 eye = transform.position + Vector3.up * 1.1f, to = suspect.position + Vector3.up * (suspect.onFoot ? 1.3f : 0.6f) - eye;
            float away = to.magnitude;
            if (away > SightLong || away > SightNear && Vector3.Angle(transform.forward, to) > SightHalf) return false;
            return dispatch.ClearLine(eye, eye + to);
        }

        // Free road in front of the bumper. Only things that move count: the road itself takes care of the rest.
        float RoomAhead()
        {
            const float most = 26f;
            int count = Physics.SphereCastNonAlloc(transform.position + Vector3.up * 0.4f, 0.8f, transform.forward, hits, most, ~0, QueryTriggerInteraction.Ignore);
            float free = 100f;
            blocker = null;
            for (int i = 0; i < count; i++)
                if (hits[i].rigidbody != body && (hits[i].rigidbody != null || hits[i].collider is CharacterController) && hits[i].distance - 1.5f < free) (free, blocker) = (hits[i].distance - 1.5f, hits[i].rigidbody);
            return Mathf.Max(free, 0f);
        }

        void FixedUpdate() => before = body.linearVelocity;

        // Who hit whom: the one who was driving at the other faster.
        void OnCollisionEnter(Collision hit)
        {
            if (dispatch == null || !dispatch.IsPlayersCar(hit.rigidbody)) return;
            Vector3 to = transform.position - hit.rigidbody.position;
            to.y = 0f;
            to.Normalize();
            float theirs = Vector3.Dot(dispatch.PlayersSpeedBefore, to), ours = Vector3.Dot(before, -to);
            if (theirs > RamSpeed && theirs > ours + 1f) dispatch.Rammed(this);
        }

        // ---- For the other players ----

        /// <summary>What the others see of this cruiser and its officer.</summary>
        internal CopState Report(int number)
        {
            var s = new CopState { slot = number, at = transform.position, turn = transform.eulerAngles, speed = body.isKinematic ? Vector3.zero : body.linearVelocity, steer = car.Steering };
            if (Responding || OfficerOut) s.flags |= CopState.Flag.Lights;
            if (lights.SirenOn) s.flags |= CopState.Flag.Siren;
            if (siren.clip == Sound.SoundBank.Yelp) s.flags |= CopState.Flag.Yelp;
            if (car.Braking && !OfficerOut) s.flags |= CopState.Flag.Braking;
            if (!OfficerOut) return s;
            s.flags |= CopState.Flag.OfficerOut;
            if (officer.Body.Armed) s.flags |= CopState.Flag.Armed;
            if (officer.Body.Jumping) s.flags |= CopState.Flag.InAir;
            if (officer.Downed) s.flags |= CopState.Flag.Down;
            if (officer.Body.Flinching) s.flags |= CopState.Flag.Hurt;
            (s.uniform, s.feet, s.feetYaw, s.feetSpeed) = (officer.Body.Uniform, officer.Position, officer.transform.eulerAngles.y, officer.Person.enabled ? officer.Person.Speed : 0f);
            return s;
        }

        /// <summary>A cruiser of another player: the same looks, lights and siren, and nothing that can push anybody.</summary>
        internal static RemoteCruiser MakeRemote(PoliceCar prefab, Transform parent)
        {
            var shelf = new GameObject("Shelf"); // switched off, so nothing in the copy wakes up before it is stripped
            shelf.SetActive(false);
            PoliceCar copy = Instantiate(prefab, shelf.transform);
            GameObject made = copy.gameObject;
            var lights = new PoliceLights(copy.red, copy.blue, copy.redOn, copy.redOff, copy.blueOn, copy.blueOff, copy.siren, copy.redBeam, copy.blueBeam);
            var engine = made.GetComponent<CarController>();
            Transform[] wheels = engine.Wheels;
            DestroyImmediate(copy);
            DestroyImmediate(engine);
            DestroyImmediate(made.GetComponent<Rigidbody>());
            foreach (Collider c in made.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            var cruiser = made.AddComponent<RemoteCruiser>();
            cruiser.Begin(lights, wheels);
            made.SetActive(false);
            made.transform.SetParent(parent, false);
            Destroy(shelf);
            return cruiser;
        }
    }
}
