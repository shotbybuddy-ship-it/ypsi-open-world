using System;
using System.Collections.Generic;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using UnityEngine;

namespace LilYpsi.Crime
{
    /// <summary>What the police can know about the player.</summary>
    public struct Suspect
    {
        public Vector3 position, velocity, forward;
        public bool onFoot;
        /// <summary>In jail or while loading: nothing to see.</summary>
        public bool hidden;
    }

    /// <summary>
    /// The police radio. It keeps a few computer cruisers on the streets around the player, sends one for
    /// each wanted star, remembers where the player was seen last, and puts cars that are far away or stuck
    /// back on a road where the player does not look. Player officers can Join later.
    /// </summary>
    public class PoliceDispatch : MonoBehaviour, IDispatch
    {
        [SerializeField] PoliceCar cruiser;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] GetInAndOut player;
        [SerializeField] CarController playerCar;
        [SerializeField] Gps gps;
        [SerializeField] WantedManager wanted;
        [SerializeField] JailManager jail;
        [SerializeField] int cruisers = 3;
        [Tooltip("How many drive around when nobody is wanted.")]
        [SerializeField] int patrols = 2;

        const float Guess = 3.5f; // seconds they think ahead when they lose sight
        const float TooFar = 420f, PlanEvery = 0.5f, InView = 170f;

        /// <summary>Off in tests that are about something else.</summary>
        public static bool Quiet { get; set; }

        readonly List<IPoliceUnit> units = new();
        readonly List<PoliceCar> cars = new(), ready = new();
        // Where cruisers got stuck lately. The next one comes another way.
        readonly Queue<Vector2> trouble = new();
        const int Remembered = 6;
        const float TroubleReach = 10f;
        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly Collider[] near = new Collider[4];
        Rigidbody playerBody;
        Vector3 lastSpot, footSpeed;
        float planAt;

        public IReadOnlyList<IPoliceUnit> Units => units;
        public IReadOnlyList<PoliceCar> Cars => cars;
        public RoadGraph Roads => gps.Roads;
        public int Stars => wanted.Stars;
        public bool InSight { get; private set; }
        public Vector3? LastKnown { get; private set; }
        /// <summary>A circle that patrols stay out of, or null. See JailManager.KeepsPatrolsAway.</summary>
        public (Vector2 middle, float reach)? Standoff { get; private set; }
        public Suspect Suspect { get; private set; }
        internal Vector3 PlayersSpeedBefore { get; private set; }
        public event Action<DispatchCall> Called;

        void Awake() => playerBody = playerCar.GetComponent<Rigidbody>();

        void Start()
        {
            for (int i = 0; i < cruisers; i++)
            {
                PoliceCar car = Instantiate(cruiser, transform);
                car.Begin(this, i);
                car.name = car.Name;
                car.TakeOff();
                cars.Add(car);
                Join(car);
            }
        }

        // ---- The radio ----

        public void Join(IPoliceUnit unit) { if (!units.Contains(unit)) units.Add(unit); }
        public void Leave(IPoliceUnit unit) => units.Remove(unit);

        public void Call(CallKind kind, Vector3 where, bool last = false)
        {
            LastKnown = where;
            var call = new DispatchCall { kind = kind, where = where, stars = wanted.Stars, last = last };
            foreach (IPoliceUnit unit in units) if (unit.OnDuty) unit.Hear(call);
            planAt = 0f;
            Called?.Invoke(call);
        }

        /// <summary>The chase is over: nobody remembers anything, and the cars leave.</summary>
        public void StandDown()
        {
            LastKnown = null;
            InSight = false;
            foreach (PoliceCar car in cars) car.TakeOff();
        }

        internal bool IsPlayersCar(Rigidbody body) => body != null && body == playerBody;
        internal void Rammed(PoliceCar car) => wanted.Offend(Offence.RammedCruiser, car.Position);

        /// <summary>Metres to the closest cruiser on the case that sees the player.</summary>
        public float ClosestGap()
        {
            float best = float.MaxValue;
            foreach (IPoliceUnit unit in units)
                if (unit.OnDuty && unit.Responding && unit.SeesSuspect) best = Mathf.Min(best, Vector3.Distance(unit.Position, Suspect.position));
            return best;
        }

        // ---- Every frame ----

        void FixedUpdate() => PlayersSpeedBefore = playerBody.linearVelocity;

        void Update()
        {
            bool run = wanted.Running && !Quiet;
            foreach (PoliceCar car in cars) if (car.OnDuty) car.Hold(!run);
            if (!run) return;
            float dt = Time.deltaTime;
            Watch(dt);
            Standoff = jail.KeepsPatrolsAway && wanted.Stars == 0 ? (Gps.Flat(jail.WayOutSpot), JailManager.Standoff) : null;
            if (Time.time >= planAt)
            {
                planAt = Time.time + PlanEvery;
                Plan();
            }
            bool saw = InSight;
            InSight = false;
            foreach (PoliceCar car in cars) if (car.OnDuty) car.Think(dt);
            foreach (IPoliceUnit unit in units) InSight |= unit.OnDuty && unit.SeesSuspect;
            // Out of sight they only know the last place and which way the player went. It does not follow the
            // player: only a sighting, a ping or a call moves it.
            if (wanted.Stars == 0) LastKnown = null;
            else if (InSight) LastKnown = Suspect.position;
            else if (saw && LastKnown is Vector3 seen) LastKnown = seen + Suspect.velocity * Guess;
            else LastKnown ??= Suspect.position;
        }

        void Watch(float dt)
        {
            Transform who = player.Current;
            Vector3 step = (who.position - lastSpot) / Mathf.Max(dt, 1e-4f);
            lastSpot = who.position;
            footSpeed = step.magnitude < 15f ? Vector3.Lerp(footSpeed, step, 0.3f) : Vector3.zero;
            Suspect = new Suspect
            {
                position = who.position, forward = who.forward, onFoot = player.Walking, velocity = player.Walking ? footSpeed : playerBody.linearVelocity,
                hidden = jail.State == Custody.Jailed || streamer.Covered,
            };
        }

        // Which cars are on the road, and which of them go after the player.
        void Plan()
        {
            Vector3 here = Suspect.position;
            int officers = 0;
            foreach (IPoliceUnit unit in units) if (unit.IsPlayer && unit.OnDuty) officers++;
            int chasing = Mathf.Clamp(wanted.Stars - officers, 0, cars.Count), needed = Mathf.Max(chasing, patrols);

            ready.Clear();
            foreach (PoliceCar car in cars)
            {
                if (!car.OnDuty) continue;
                bool gone = Vector3.Distance(car.Position, here) > TooFar || streamer.ChunkAt(car.Position) is not MapChunk chunk
                            || chunk.WaterAt(Gps.Flat(car.Position), out float water) && car.Position.y < water;
                bool stuck = car.NeedsHelp && (!Watched(car.Position) || Vector3.Distance(car.Position, here) > 40f);
                // One that takes too long hands the call to a closer car.
                bool late = car.Late && !InSight && !Watched(car.Position);
                bool camping = KeepsOff(Gps.Flat(car.Position)) && !Watched(car.Position);
                if (stuck || late)
                {
                    trouble.Enqueue(Gps.Flat(car.Position));
                    if (trouble.Count > Remembered) trouble.Dequeue();
                }
                if (gone || stuck || late || camping) car.TakeOff(); else ready.Add(car);
            }
            Vector3 goal = LastKnown ?? here;
            ready.Sort((a, b) => Vector3.SqrMagnitude(a.Position - goal).CompareTo(Vector3.SqrMagnitude(b.Position - goal)));
            foreach (PoliceCar car in cars)
            {
                if (ready.Count >= needed) break;
                if (car.OnDuty || !FindRoad(110f, chasing > 0 ? 230f : 330f, out Vector3 spot, out Vector2 way)) continue;
                car.PutAt(spot, way);
                ready.Add(car);
            }
            // An extra car of the last chase drives away when nobody sees it.
            if (ready.Count > needed && !Watched(ready[^1].Position)) { ready[^1].TakeOff(); ready.RemoveAt(ready.Count - 1); }
            for (int i = 0; i < ready.Count; i++) ready[i].Send(i < chasing, i);
        }

        // ---- Places ----

        /// <summary>A spot on some road around here.</summary>
        internal Vector2 SomewhereNear(Vector2 middle, float reach)
        {
            for (int i = 0; ; i++)
            {
                RoadGraph.OnRoad on = Roads.Snap(middle + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(reach * 0.35f, reach));
                if (i > 12 || (i > 6 || Fits(on)) && !KeepsOff(on.spot)) return on.spot;
            }
        }

        /// <summary>Inside the circle that patrols stay out of.</summary>
        internal bool KeepsOff(Vector2 spot, float extra = 0f) => Standoff is (Vector2 middle, float reach) && Vector2.Distance(spot, middle) < reach + extra;

        /// <summary>This way goes through that circle. One that starts in it has to leave, so that is fine.</summary>
        internal bool KeepsOff(Route way) => Standoff is (Vector2 middle, float reach) && !KeepsOff(way.PointAt(0f)) && way.Closest(middle).away < reach + 12f;

        bool Fits(RoadGraph.OnRoad on) => on.road >= 0 && Roads.Map.roads[on.road].kind != CityMap.Kind.Private && Vector2.Distance(on.spot, Gps.Flat(Suspect.position)) < TooFar - 30f;

        // A free bit of loaded road, not on a bridge, where the player is not looking.
        bool FindRoad(float least, float most, out Vector3 spot, out Vector2 way)
        {
            // In the hunt for a monitor around the pinged place, not around wherever the player is now.
            Vector2 real = Gps.Flat(Suspect.position), here = jail.State == Custody.OnTheRun && LastKnown is Vector3 known && Vector3.Distance(known, Suspect.position) < TooFar - most ? Gps.Flat(known) : real;
            for (int i = 0; i < 18; i++)
            {
                RoadGraph.OnRoad on = Roads.Snap(here + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(least, most));
                spot = default;
                way = default;
                if (!Fits(on) || KeepsOff(on.spot, 20f) || Mathf.Min(Vector2.Distance(on.spot, here), Vector2.Distance(on.spot, real)) < least * 0.8f) continue;
                CityMap.Road road = Roads.Map.roads[on.road];
                way = Roads.WayOf(on);
                if (!road.oneWay && Vector2.Dot(way, here - on.spot) < 0f) way = -way;
                Vector2 at = on.spot + new Vector2(way.y, -way.x) * Mathf.Min(road.width / 4f, 1.7f);
                if (streamer.ChunkAt(new Vector3(at.x, 0f, at.y)) is not MapChunk chunk || chunk.WaterAt(at, out _) || Array.Exists(chunk.bridges, b => b.IsNear(at, 6f))) continue;
                spot = new Vector3(at.x, chunk.Surface(at), at.y);
                if (Watched(spot)) continue;
                if (LastKnown is Vector3 goal)
                {
                    Route there = Roads.Find(at, Gps.Flat(goal), way);
                    if (!(there?.Length < most * 1.35f)) continue; // close by air, but not by road
                    if (i < 12 && PassesTrouble(there)) continue;
                }
                if (Physics.OverlapBoxNonAlloc(spot + Vector3.up * 1.3f, new Vector3(1.1f, 0.6f, 2.4f), near, Quaternion.LookRotation(new Vector3(way.x, 0f, way.y)), ~0, QueryTriggerInteraction.Ignore) > 0) continue;
                return true;
            }
            spot = default;
            way = default;
            return false;
        }

        bool PassesTrouble(Route way)
        {
            foreach (Vector2 spot in trouble) if (way.Closest(spot).away < TroubleReach) return true;
            return false;
        }

        bool Watched(Vector3 spot)
        {
            Camera eye = Camera.main;
            if (eye == null) return false;
            Vector3 at = eye.WorldToViewportPoint(spot + Vector3.up);
            return at.z > 0f && at.z < InView && at.x > -0.1f && at.x < 1.1f && at.y > -0.1f && at.y < 1.1f && ClearLine(eye.transform.position, spot + Vector3.up);
        }

        /// <summary>Nothing solid between two spots. Cars, people and thin trees do not count.</summary>
        public bool ClearLine(Vector3 from, Vector3 to)
        {
            int count = Physics.RaycastNonAlloc(from, to - from, hits, Vector3.Distance(from, to), ~(1 << TreeTrunks.Layer), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (hits[i].rigidbody == null && hits[i].collider is not CharacterController) return false;
            return true;
        }
    }
}
