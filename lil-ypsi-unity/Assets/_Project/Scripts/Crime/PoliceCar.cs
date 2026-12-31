using LilYpsi.Core;
using LilYpsi.Sound;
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

        /// <summary>The cone in front of the car, and how close it notices anybody, in metres.</summary>
        public const float SightLong = 95f, SightHalf = 55f, SightNear = 20f;
        // How a cruiser drives: on patrol, and with 1, 2 and 3 stars. The player's beater does 30 m/s, pulls 9 and grips 1.65.
        static readonly (float topSpeed, float acceleration, float grip, float nerve)[] tunes = { (33f, 8.5f, 1.35f, 1f), (36f, 10f, 1.68f, 1.15f), (40f, 11.5f, 1.71f, 1.2f), (44f, 13f, 1.75f, 1.26f) };
        // Metres per second they dare on a straight road.
        static readonly float[] chaseSpeed = { 25f, 29f, 32.5f, 36f };
        const float PatrolSpeed = 11f, LookEvery = 0.12f, AskEvery = 1.2f, Close = 45f, Searching = 150f, RamSpeed = 4f, Holding = 6.4f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        CarController car;
        Rigidbody body;
        PoliceDispatch dispatch;
        PoliceDriver driver;
        float lookAt, askAt, blink, room = 100f, onRoadsUntil, upsideDown;
        Vector2 asked;
        Vector3 before;
        int slot;
        bool searching;
        float late, waiting, nearest, otherSirenAt;
        int tuned = -1;

        public string Name { get; private set; }
        public bool IsPlayer => false;
        public bool OnDuty => gameObject.activeSelf;
        public Vector3 Position => transform.position;
        public Vector3 Forward => transform.forward;
        public bool SeesSuspect { get; private set; }
        public bool Responding { get; private set; }
        public CarController Car => car;
        public PoliceDriver Driver => driver;
        public bool RedLight => red.sharedMaterial == redOn;
        public bool BlueLight => blue.sharedMaterial == blueOn;
        /// <summary>It gave up getting free, lies on its roof, or waits for ever behind a parked car.</summary>
        public bool NeedsHelp => driver.Wedged || upsideDown > 2.5f || waiting > 6f;

        /// <summary>On a call for a while and still not there, maybe on the wrong side of the river.</summary>
        internal bool Late => Responding && (late > 10f || late > 0.4f && driver.Route != null && driver.Left > 520f);

        internal void Begin(PoliceDispatch dispatch, int number)
        {
            this.dispatch = dispatch;
            Name = "YPD " + (number + 1);
            car = GetComponent<CarController>();
            body = GetComponent<Rigidbody>();
            car.FallLimit = -1000f; // the dispatch takes care of a car in the river
            driver = new PoliceDriver(car);
            siren.clip = SoundBank.Wail;
            siren.loop = true;
            Loudness.Follow(siren, Channel.Sirens);
        }

        public void Hear(DispatchCall call) => askAt = 0f; // go there now, not in a second

        /// <summary>Somewhere on the road, standing still.</summary>
        internal void PutAt(Vector3 spot, Vector2 way)
        {
            gameObject.SetActive(true);
            Quaternion turn = Quaternion.LookRotation(new Vector3(way.x, 0f, way.y));
            car.SetStart(spot + Vector3.up * 0.65f, turn);
            car.ResetToStart();
            transform.SetPositionAndRotation(car.StartPosition, turn);
            driver.Forget();
            late = waiting = 0f;
            nearest = float.MaxValue;
            (askAt, upsideDown, SeesSuspect, onRoadsUntil, before) = (0f, 0f, false, 0f, Vector3.zero);
        }

        internal void TakeOff()
        {
            SeesSuspect = Responding = false;
            gameObject.SetActive(false);
        }

        /// <param name="slot">0 comes from behind, 1 cuts off the way ahead, 2 comes beside.</param>
        internal void Send(bool responding, int slot)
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
            if (still && siren.isPlaying) siren.Pause();
        }

        internal void Think(float dt)
        {
            Suspect suspect = dispatch.Suspect;
            if (Time.time >= lookAt)
            {
                lookAt = Time.time + LookEvery;
                SeesSuspect = Sees(suspect);
                room = RoomAhead();
            }
            Lights(dt);
            Tune(Responding ? dispatch.Stars : 0);
            upsideDown = transform.up.y < 0.35f ? upsideDown + dt : 0f;
            if (!Responding) Patrol(dt); else Pursue(dt, suspect);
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
            driver.Follow(dt, top, 100f);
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
            driver.Take(dispatch.Roads.Find(Gps.Flat(transform.position), to, Gps.Flat(transform.forward).normalized));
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
            for (int i = 0; i < count; i++)
                if (hits[i].rigidbody != body && (hits[i].rigidbody != null || hits[i].collider is CharacterController)) free = Mathf.Min(free, hits[i].distance - 1.5f);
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

        void Lights(float dt)
        {
            blink += dt * (Responding ? 5.5f : 0.9f);
            bool one = Mathf.Repeat(blink, 2f) < 1f;
            Material r = one ? redOn : redOff, b = one ? blueOff : blueOn;
            if (red.sharedMaterial != r) red.sharedMaterial = r;
            if (blue.sharedMaterial != b) blue.sharedMaterial = b;
            float bright = Responding ? 3.2f : 0.7f;
            redBeam.Strength = one ? bright : 0f;
            blueBeam.Strength = one ? 0f : bright;
            // The slow wail on the way, the quick yelp once they are on somebody's bumper.
            AudioClip wants = SeesSuspect && Vector3.Distance(dispatch.Suspect.position, transform.position) < Close ? SoundBank.Yelp : SoundBank.Wail;
            if (siren.clip != wants && Time.time > otherSirenAt) (siren.clip, otherSirenAt) = (wants, Time.time + 5f); // this stops it
            if (Responding != siren.isPlaying) { if (Responding) siren.Play(); else siren.Stop(); }
        }
    }
}
