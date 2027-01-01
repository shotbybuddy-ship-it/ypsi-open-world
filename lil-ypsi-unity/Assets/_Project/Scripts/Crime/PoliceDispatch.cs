using System;
using System.Collections.Generic;
using LilYpsi.Combat;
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
        const float SceneFor = 75f, SameScene = 5f; // seconds a house is watched after a call, metres
        const float TooFar = 420f, PlanEvery = 0.5f, InView = 170f;

        /// <summary>Off in tests that are about something else.</summary>
        public static bool Quiet { get; set; }

        readonly List<IPoliceUnit> units = new();
        readonly List<PoliceCar> cars = new(), ready = new(), busy = new();
        // Where cruisers got stuck lately. The next one comes another way.
        readonly Queue<Vector2> trouble = new();
        const int Remembered = 6;
        const float TroubleReach = 10f;
        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly Collider[] near = new Collider[4];
        Rigidbody playerBody;
        Vector3 lastSpot, footSpeed;
        float planAt, sceneUntil;
        Vector3? scene;
        int misses;

        public IReadOnlyList<IPoliceUnit> Units => units;
        public IReadOnlyList<PoliceCar> Cars => cars;
        public RoadGraph Roads => gps.Roads;
        public int Stars => wanted.Stars;
        public bool InSight { get; private set; }
        public Vector3? LastKnown { get; private set; }
        /// <summary>A circle that patrols stay out of, or null. See JailManager.KeepsPatrolsAway.</summary>
        public (Vector2 middle, float reach)? Standoff { get; private set; }
        public Suspect Suspect { get; private set; }
        /// <summary>The house the last burglary call was about, as long as somebody should still go and look there.</summary>
        public Vector3? Scene => scene != null && Time.time < sceneUntil && wanted.Stars > 0 ? scene : null;
        /// <summary>
        /// The porch of the house the player is in right now, when the police were called to it. They know where the
        /// player is then: officers wait outside, and nobody gives up before the player comes out.
        /// </summary>
        public Vector3? StakeOut => player.Porch is Vector3 porch && wanted.Stars > 0 && scene is Vector3 place && Vector3.Distance(place, porch) < SameScene ? porch : null;
        /// <summary>An officer already stood at that door.</summary>
        internal bool SceneChecked { get; set; }
        /// <summary>They have the player, who is on the way to the yard.</summary>
        internal bool Arrested => jail.Arriving;
        /// <summary>For showing the cruisers of other players.</summary>
        public PoliceCar Cruiser => cruiser;
        /// <summary>The player is on foot with a pistol, or just fired one. Officers then shoot instead of making an arrest.</summary>
        public bool Danger { get; set; }
        /// <summary>An officer takes aim: which cruiser, from, to, and how far along from 0 to 1. Every frame until the shot.</summary>
        public event Action<int, Vector3, Vector3, float> TakesAim;
        /// <summary>An officer fired: which cruiser, from, to, and how much it hurts the player, or 0 for a miss.</summary>
        public event Action<int, Vector3, Vector3, float> Fired;
        /// <summary>The player hit an officer.</summary>
        public event Action<PoliceOfficer, HitKind> OfficerHit;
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
            if (kind is CallKind.HouseAlarm or CallKind.BurglarySeen or CallKind.Burglary)
            {
                if (scene is not Vector3 old || Vector3.Distance(old, where) > SameScene || Time.time > sceneUntil) SceneChecked = false;
                (scene, sceneUntil) = (where, Time.time + SceneFor);
            }
            var call = new DispatchCall { kind = kind, where = where, stars = wanted.Stars, last = last };
            foreach (IPoliceUnit unit in units) if (unit.OnDuty) unit.Hear(call);
            (planAt, misses) = (0f, 0);
            Called?.Invoke(call);
        }

        /// <summary>The chase is over: nobody remembers anything, and the cars leave.</summary>
        public void StandDown()
        {
            LastKnown = scene = null;
            InSight = false;
            foreach (PoliceCar car in cars) car.TakeOff();
        }

        internal bool IsPlayersCar(Rigidbody body) => body != null && body == playerBody;
        internal void Rammed(PoliceCar car) => wanted.Offend(Offence.RammedCruiser, car.Position);

        internal void Aims(PoliceCar car, Vector3 from, Vector3 to, float part) => TakesAim?.Invoke(cars.IndexOf(car), from, to, part);
        internal void Fires(PoliceCar car, Vector3 from, Vector3 to, float damage) => Fired?.Invoke(cars.IndexOf(car), from, to, damage);
        internal void Hit(PoliceOfficer who, HitKind kind)
        {
            wanted.Offend(who.Downed ? Offence.OfficerDown : Offence.HitOfficer, who.Position);
            OfficerHit?.Invoke(who, kind);
        }

        internal void PassThroughPlayersCar(Collider who) { foreach (Collider c in playerCar.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(who, c); }

        /// <summary>
        /// Metres to the closest one on the case that sees the player and can make the arrest. Somebody on foot is
        /// arrested by an officer on foot, not by a car.
        /// </summary>
        public float ClosestGap()
        {
            float best = float.MaxValue;
            foreach (IPoliceUnit unit in units)
                if (unit.OnDuty && unit.Responding && unit.SeesSuspect && !(Suspect.onFoot && unit is PoliceCar) && unit is not PoliceOfficer { Stunned: true }) best = Mathf.Min(best, Vector3.Distance(unit.Position, Suspect.position));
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
            else if (StakeOut is Vector3 porch) (LastKnown, sceneUntil) = (porch, Time.time + SceneFor);
            else if (InSight) LastKnown = Suspect.position;
            else if (saw && LastKnown is Vector3 seen) LastKnown = seen + Suspect.velocity * Guess;
            else LastKnown ??= Suspect.position;
        }

        void Watch(float dt)
        {
            Transform who = player.Current;
            // Somebody in a house is at its porch, and not to be seen. The rooms below the map are nobody's business.
            bool inside = player.Porch != null;
            Vector3 at = player.Outside, step = (at - lastSpot) / Mathf.Max(dt, 1e-4f);
            lastSpot = at;
            footSpeed = step.magnitude < 15f ? Vector3.Lerp(footSpeed, step, 0.3f) : Vector3.zero;
            Suspect = new Suspect
            {
                position = at, forward = who.forward, onFoot = player.Walking, velocity = player.Walking ? footSpeed : playerBody.linearVelocity,
                hidden = jail.State == Custody.Jailed || streamer.Covered || wanted.KnockedOut || inside,
            };
        }

        // Which cars are on the road, and which of them go after the player.
        void Plan()
        {
            Vector3 here = Suspect.position;
            int officers = 0;
            foreach (IPoliceUnit unit in units) if (unit.IsPlayer && unit.OnDuty) officers++;
            int chasing = Mathf.Clamp(wanted.Stars - officers, 0, cars.Count), needed = Mathf.Max(chasing, patrols);

            // Every car that can take the call, and the ones that cannot right now: stuck in view, or with an officer out
            // somewhere else. Those never keep another one from being sent.
            Vector3 goal = LastKnown ?? here;
            ready.Clear();
            busy.Clear();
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
                if (gone || stuck || late || camping) car.TakeOff(); else (chasing == 0 || car.CanTake(goal) ? ready : busy).Add(car);
            }
            // One whose officer is already after the player keeps the case.
            ready.Sort((a, b) => a.OfficerOut != b.OfficerOut ? (a.OfficerOut ? -1 : 1) : Vector3.SqrMagnitude(a.Position - goal).CompareTo(Vector3.SqrMagnitude(b.Position - goal)));
            // All of them busy or stuck: one has to go, even in view, or a crime would get no police at all.
            if (chasing > 0 && ready.Count == 0 && busy.Count == cars.Count)
            {
                PoliceCar worst = busy.Find(c => !Watched(c.Position)) ?? busy[0];
                foreach (PoliceCar car in busy) if (!Watched(car.Position) == !Watched(worst.Position) && Vector3.Distance(car.Position, here) > Vector3.Distance(worst.Position, here)) worst = car;
                worst.TakeOff();
                busy.Remove(worst);
            }
            foreach (PoliceCar car in cars)
            {
                if (ready.Count >= needed) break;
                if (car.OnDuty) continue;
                // No good road found for a call: look a bit further away every time, so somebody always comes.
                if (!FindRoad(110f, chasing > 0 ? 230f + Mathf.Min(misses, 6) * 25f : 330f, out Vector3 spot, out Vector2 way)) { misses++; continue; }
                misses = 0;
                car.PutAt(spot, way);
                ready.Add(car);
            }
            // An extra car of the last chase drives away when nobody sees it.
            if (ready.Count > needed && !Watched(ready[^1].Position)) { ready[^1].TakeOff(); ready.RemoveAt(ready.Count - 1); }
            for (int i = 0; i < ready.Count; i++) ready[i].Send(i < chasing, i);
            // The others keep trying while there is work left.
            for (int i = 0; i < busy.Count; i++) busy[i].Send(ready.Count + i < chasing, ready.Count + i);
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

        internal bool InWater(Vector3 feet) => streamer.ChunkAt(feet) is not MapChunk chunk || chunk.WaterAt(Gps.Flat(feet), out float water) && feet.y < water - 0.3f;

        /// <summary>The cruisers on a case, for the other players in the session.</summary>
        public void Report(List<CopState> to)
        {
            to.Clear();
            for (int i = 0; i < cars.Count; i++) if (cars[i].OnDuty && (cars[i].Responding || cars[i].OfficerOut)) to.Add(cars[i].Report(i));
        }

        internal bool Watched(Vector3 spot)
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
