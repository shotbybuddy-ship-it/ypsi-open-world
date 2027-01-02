using System;
using System.Collections.Generic;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.Player;
using LilYpsi.Streaming;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LilYpsi.Creator
{
    /// <summary>
    /// The Drone Cam of the staff menu, for filming. Only the camera of this screen flies: the player stays where they are,
    /// nothing can hurt or arrest them, and other players notice nothing. It moves like a heavy camera on a gimbal, and it
    /// can follow a player, a cruiser or a whole chase. Esc or the button always leads out of it.
    /// </summary>
    [DefaultExecutionOrder(-10)] // before the trees are picked for this view
    public class DroneCam : MonoBehaviour, Controls.IHandsOff
    {
        [SerializeField] GetInAndOut player;
        [SerializeField] FollowCamera followCamera;
        [SerializeField] MouseLook mouseLook;
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] Multiplayer net;
        [SerializeField] PoliceDispatch dispatch;
        [SerializeField] WantedManager wanted;
        [SerializeField] JailManager jail;
        [SerializeField] PlayerHealth health;
        [Header("On the screen")]
        [SerializeField] GameObject panel;
        [SerializeField] Slider speed;
        [SerializeField] Text speedWords, targetWords, helpWords;
        [SerializeField] Button exit;

        public const float Slowest = 2f, Fastest = 60f, Usual = 12f, Widest = 85f, Tightest = 8f;
        const float Fast = 3.5f, Slow = 0.18f, MoveTime = 0.45f, LookTime = 0.16f, ZoomTime = 0.3f, FollowTime = 0.35f;
        const float Degrees = 0.1f, LargestJump = 400f, Body = 0.35f, Highest = 380f, Closest = 5f, Furthest = 32f, Orbit = 4f, JoinTime = 1.4f, EscAgain = 0.35f;

        /// <summary>Somebody or something the drone can follow.</summary>
        class Target
        {
            public object who;
            public string name;
            public bool chase;
            /// <summary>Where it is, or null when it is gone.</summary>
            public Func<Vector3?> at;
        }

        readonly HashSet<(object, bool)> seen = new();
        readonly List<Target> around = new();
        Camera lens;
        Target target;
        Vector3 place, velocity, push, focus, focusSpeed, lastAt, targetSpeed, joinFrom;
        float yaw, pitch, yawGoal, pitchGoal, yawSpeed, pitchSpeed, zoom, zoomGoal, zoomSpeed, usualZoom, usualNear;
        float away, orbitYaw, orbitPitch, join, reach, caughtAt, steeredAt;

        public bool Flying { get; private set; }
        public bool Following => target != null;
        /// <summary>Who or what it follows, or nothing.</summary>
        public string FollowingWho => target?.name ?? "";
        /// <summary>The usual speed in metres per second, without Shift and Ctrl.</summary>
        public float Speed { get => speed.value; set => speed.value = Mathf.Clamp(value, Slowest, Fastest); }
        public Vector3 Velocity => velocity;
        public Slider SpeedSlider => speed;
        public Button ExitButton => exit;
        public GameObject Panel => panel;
        /// <summary>How far away the sharp part of the picture is, in metres.</summary>
        public float FocusDistance => target != null ? Mathf.Max(1f, Vector3.Distance(place, focus)) : 0f;
        /// <summary>Like a tight lens, 0 to 1.</summary>
        public float Tight => lens == null ? 0f : Mathf.InverseLerp(45f, 15f, lens.fieldOfView);
        /// <summary>Took off or landed.</summary>
        public event Action Changed;
        /// <summary>Off means the mouse always looks around, without a click first. Used by the tests.</summary>
        public bool NeedsClick { get; set; } = true;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void LilYpsiFilming(int on);
#else
        static void LilYpsiFilming(int on) { }
#endif

        void Awake()
        {
            lens = followCamera.GetComponent<Camera>();
            (speed.minValue, speed.maxValue, speed.value) = (Slowest, Fastest, Usual);
            exit.onClick.AddListener(Leave);
            panel.SetActive(false);
        }

        void OnDisable() => Leave();

        /// <summary>Why it cannot take off right now, or null.</summary>
        public string Trouble => GameSettings.TouchControls ? "The Drone Cam needs a keyboard and a mouse"
            : streamer.Covered ? "Wait until the map is there"
            : jail.Arriving ? "Wait until the YPD is done with you"
            : health.Down ? "Wait until you are back on your feet" : null;

        /// <summary>Takes off from where the camera is now.</summary>
        public bool TakeOff()
        {
            if (Flying || Trouble != null) return false;
            Flying = true;
            (usualZoom, usualNear) = (lens.fieldOfView, lens.nearClipPlane);
            followCamera.enabled = mouseLook.enabled = false;
            Transform eye = lens.transform;
            place = eye.position;
            yaw = yawGoal = eye.eulerAngles.y;
            pitch = pitchGoal = Mathf.DeltaAngle(0f, eye.eulerAngles.x);
            zoom = zoomGoal = Mathf.Clamp(lens.fieldOfView, Tightest, Widest);
            velocity = push = Vector3.zero;
            yawSpeed = pitchSpeed = zoomSpeed = 0f;
            lens.nearClipPlane = 0.15f;
            LetGo();
            (health.Safe, wanted.Filming) = (true, true);
            Controls.SetMenu(this, true);
            Controls.SetDrone(true);
            panel.SetActive(true);
            LilYpsiFilming(1);
            Show();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Back to the player, who gets the controls again. Safe to call at any time.</summary>
        public void Leave()
        {
            if (!Flying) return;
            Flying = false;
            LetGo();
            streamer.Eye = null;
            (health.Safe, wanted.Filming) = (false, false);
            Controls.SetDrone(false);
            Controls.SetMenu(this, false);
            Cursor.lockState = CursorLockMode.None;
            LilYpsiFilming(0);
            if (panel != null) panel.SetActive(false);
            if (lens != null)
            {
                (lens.fieldOfView, lens.nearClipPlane) = (usualZoom, usualNear);
                followCamera.enabled = mouseLook.enabled = true;
                followCamera.SnapBehind();
            }
            // Or the next Enter would press the button again.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Changed?.Invoke();
        }

        void LateUpdate()
        {
            if (!Flying) return;
            // Arrested, or brought somewhere else by staff: then the player has to see that.
            if (jail.Arriving || streamer.Covered) { Leave(); return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dt <= 0f) return;
            bool mine = Controls.Only(this); // not while the staff menu is open over it
            bool looks = Mouse(mine);
            if (!Flying) return; // Esc
            if (mine && Controls.MenuChanged != Time.frameCount)
            {
                if (Controls.Track.WasPressedThisFrame()) Next();
                Speed += Controls.FlySpeed.ReadValue<float>() * Speed * dt;
            }
            Vector3 steer = mine ? new Vector3(Controls.FlyRight.ReadValue<float>(), Controls.FlyUp.ReadValue<float>(), Controls.FlyAhead.ReadValue<float>()) : Vector3.zero;
            Vector2 look = looks ? Controls.Aim.ReadValue<Vector2>() : Vector2.zero;
            if (look.magnitude > LargestJump) look = Vector2.zero; // browsers send one when the mouse is caught
            look *= Degrees * Mathf.Clamp(zoom / 60f, 0.15f, 1.2f); // a tight lens turns slower
            if (mine) zoomGoal = Mathf.Clamp(zoomGoal * Mathf.Exp(-Mathf.Clamp(Controls.Zoom.ReadValue<float>(), -1f, 1f) * 0.09f), Tightest, Widest);
            zoom = Mathf.SmoothDamp(zoom, zoomGoal, ref zoomSpeed, ZoomTime, float.MaxValue, dt);

            if (target != null && steer != Vector3.zero) LetGo();
            if (target != null && target.at() is not Vector3) LetGo();
            if (target != null) Follow(look, dt); else Fly(steer, look, dt);

            lens.transform.SetPositionAndRotation(place, Quaternion.Euler(pitch, yaw, 0f));
            lens.fieldOfView = zoom;
            streamer.Eye = place;
            Show();
        }

        // ---- The mouse ----

        // A click catches it. Esc lets go of it, so the buttons can be clicked, and Esc once more lands the drone.
        bool Mouse(bool mine)
        {
            if (!mine)
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                return false;
            }
            bool caught = MouseLook.Caught, was = Time.unscaledTime - caughtAt < EscAgain;
            if (Controls.LeaveDrone.WasPressedThisFrame() && Controls.MenuChanged != Time.frameCount)
            {
                if (!caught && !was) { Leave(); return false; }
                Cursor.lockState = CursorLockMode.None;
                caughtAt = -100f;
                return false;
            }
            if (caught) caughtAt = Time.unscaledTime;
            bool onButton = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!caught && !onButton && Controls.Press.WasPressedThisFrame()) Cursor.lockState = CursorLockMode.Locked;
            return caught || !NeedsClick;
        }

        // ---- Flying by hand ----

        void Fly(Vector3 steer, Vector2 look, float dt)
        {
            yawGoal += look.x;
            pitchGoal = Mathf.Clamp(pitchGoal - look.y, -88f, 88f);
            yaw = Mathf.SmoothDamp(yaw, yawGoal, ref yawSpeed, LookTime, float.MaxValue, dt);
            pitch = Mathf.SmoothDamp(pitch, pitchGoal, ref pitchSpeed, LookTime, float.MaxValue, dt);

            float pace = Speed * (Controls.FlyFast.IsPressed() ? Fast : 1f) * (Controls.FlySlow.IsPressed() ? Slow : 1f);
            // Level flight: looking down does not make it dive.
            Vector3 wanted = Quaternion.Euler(0f, yaw, 0f) * Vector3.ClampMagnitude(steer, 1f) * pace;
            velocity = Vector3.SmoothDamp(velocity, wanted, ref push, MoveTime, float.MaxValue, dt);
            Vector3 step = velocity * dt, next = Limit(Through(place, step));
            // What a wall took away is gone, or it would push on for a while. The millimetre is for the tiny steps of a fast computer.
            if ((next - place - step).magnitude > step.magnitude * 0.5f + 0.001f) velocity = (next - place) / dt;
            place = next;
        }

        // Slides along walls. Cars and people do not stop it, and what it starts in does not either.
        static Vector3 Through(Vector3 from, Vector3 step)
        {
            for (int i = 0; i < 3; i++)
            {
                float long_ = step.magnitude;
                if (long_ < 1e-4f) return from + step;
                Vector3 way = step / long_;
                if (!Physics.SphereCast(from, Body, way, out RaycastHit hit, long_ + 0.02f, ~(1 << TreeTrunks.Layer), QueryTriggerInteraction.Ignore) || Moves(hit.collider)) return from + step;
                float free = Mathf.Max(0f, hit.distance - 0.02f);
                from += way * Mathf.Min(free, long_);
                step = Vector3.ProjectOnPlane(way * Mathf.Max(0f, long_ - free), hit.normal);
            }
            return from;
        }

        static bool Moves(Collider c) => c.attachedRigidbody != null || c is CharacterController;

        // Over the ground, over the map, and not into space.
        Vector3 Limit(Vector3 next)
        {
            if (!streamer.OnMap(next)) { next.x = place.x; next.z = place.z; }
            next.y = Mathf.Min(next.y, Highest);
            if (streamer.ChunkAt(next) is not MapChunk here) return next;
            float ground = here.Ground(new Vector2(next.x, next.z));
            if (here.WaterAt(new Vector2(next.x, next.z), out float water)) ground = Mathf.Max(ground, water);
            // Far below it are the rooms of the houses.
            if (next.y > ground - 6f) next.y = Mathf.Max(next.y, ground + Body);
            return next;
        }

        // ---- Following ----

        void Follow(Vector2 look, float dt)
        {
            Vector3 at = target.at().Value;
            Vector3 moved = (at - lastAt) / dt;
            lastAt = at;
            if (moved.magnitude > 120f) (moved, focus, focusSpeed) = (Vector3.zero, at, Vector3.zero); // it jumped
            targetSpeed = Vector3.Lerp(targetSpeed, moved, 1f - Mathf.Exp(-6f * dt));
            // Aims a little ahead, so a fast car stays in the middle although the drone is slow to react.
            focus = Vector3.SmoothDamp(focus, at + targetSpeed * FollowTime, ref focusSpeed, FollowTime, float.MaxValue, dt);

            if (look != Vector2.zero) steeredAt = Time.unscaledTime;
            orbitYaw += look.x + (Time.unscaledTime - steeredAt > 1.5f ? Orbit * dt : 0f);
            orbitPitch = Mathf.Clamp(orbitPitch - look.y, 3f, 80f);
            Vector3 back = Quaternion.Euler(orbitPitch, orbitYaw, 0f) * Vector3.back;
            float clear = away;
            if (Physics.SphereCast(focus, Body, back, out RaycastHit hit, away, ~(1 << TreeTrunks.Layer), QueryTriggerInteraction.Ignore) && !Moves(hit.collider)) clear = Mathf.Max(hit.distance, 2f);
            reach = Mathf.Lerp(reach, clear, 1f - Mathf.Exp(-(clear < reach ? 9f : 2f) * dt));

            join = Mathf.MoveTowards(join, 1f, dt / JoinTime);
            float part = Mathf.SmoothStep(0f, 1f, join);
            Vector3 before = place;
            place = Limit(Vector3.Lerp(joinFrom, focus + back * reach, part));
            velocity = Vector3.ClampMagnitude((place - before) / dt, Fastest); // it glides on like this when it lets go

            Vector3 to = focus - place;
            if (to.sqrMagnitude < 0.01f) return;
            Vector3 angles = Quaternion.LookRotation(to).eulerAngles;
            (yawGoal, pitchGoal) = (yaw + Mathf.DeltaAngle(yaw, angles.y), Mathf.DeltaAngle(0f, angles.x));
            float time = Mathf.Lerp(0.5f, 0.06f, part);
            yaw = Mathf.SmoothDamp(yaw, yawGoal, ref yawSpeed, time, float.MaxValue, dt);
            pitch = Mathf.SmoothDamp(pitch, pitchGoal, ref pitchSpeed, time, float.MaxValue, dt);
        }

        /// <summary>Follows a chase first, then whoever is closest, then the next one. After the last one it flies free again.</summary>
        public void Next()
        {
            if (!Flying) return;
            LookAround();
            Target next = around.Find(t => !seen.Contains((t.who, t.chase)));
            if (next == null) { LetGo(); return; }
            seen.Add((next.who, next.chase));
            target = next;
            lastAt = focus = target.at().Value;
            focusSpeed = targetSpeed = Vector3.zero;
            Vector3 from = place - focus;
            away = reach = Mathf.Clamp(from.magnitude, next.chase ? 16f : Closest, Furthest);
            Vector3 angles = Quaternion.LookRotation(-from.normalized + Vector3.forward * 1e-4f).eulerAngles;
            (orbitYaw, orbitPitch) = (angles.y, Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), 8f, 60f));
            (join, joinFrom, steeredAt) = (0f, place, Time.unscaledTime);
        }

        /// <summary>Flies free again, from where it is.</summary>
        public void LetGo()
        {
            target = null;
            seen.Clear();
            push = Vector3.zero;
            (yawGoal, pitchGoal) = (yaw, pitch);
        }

        void LookAround()
        {
            around.Clear();
            Vector3 up = Vector3.up;
            // Chases: the middle between who runs and the closest cruiser.
            if (wanted.Stars > 0) Chase(player, "Chase: you", () => player.Current.position + up, () => Cruisers(dispatch.Cars, c => c.OnDuty && c.Responding));
            foreach (RemotePlayer other in net.Others.Values) Chase(other, "Chase: " + other.Peer.look.name, () => Where(other), () => Cruisers(other.Cops.Cars, c => c != null && c.gameObject.activeInHierarchy));
            int chases = around.Count;

            Add(player, "You", () => player.Current.position + up);
            foreach (RemotePlayer other in net.Others.Values) Add(other, other.Peer.look.name, () => Where(other));
            foreach (PoliceCar car in dispatch.Cars) Add(car, "YPD " + car.Name, () => car != null && car.OnDuty ? car.Position + up : null);
            foreach (RemotePlayer other in net.Others.Values)
                foreach (RemoteCruiser car in other.Cops.Cars) if (car != null) Add(car, "YPD cruiser", () => car != null && car.gameObject.activeInHierarchy ? car.transform.position + up : null);
            around.Sort(chases, around.Count - chases, Comparer<Target>.Create((a, b) => Away(a).CompareTo(Away(b))));

            float Away(Target t) => (t.at().Value - place).sqrMagnitude;
            void Add(object who, string name, Func<Vector3?> at, bool chase = false) { if (at() is Vector3) around.Add(new Target { who = who, name = name, at = at, chase = chase }); }
            void Chase(object who, string name, Func<Vector3?> runs, Func<IEnumerable<Vector3>> cops) => Add(who, name, () =>
            {
                if (runs() is not Vector3 a) return null;
                Vector3? close = null;
                foreach (Vector3 c in cops()) if (close is not Vector3 best || (c - a).sqrMagnitude < (best - a).sqrMagnitude) close = c;
                // Closer to who runs, and never off to a cruiser that is streets away.
                return close is Vector3 b && (b - a).magnitude < 90f ? a + Vector3.ClampMagnitude((b - a) * 0.35f, 14f) : null;
            }, true);
            Vector3? Where(RemotePlayer other) => other != null && !other.Inside && other.Peer.track.Count > 0 ? other.Position + up : null;
            static IEnumerable<Vector3> Cruisers<T>(IEnumerable<T> all, Func<T, bool> counts) where T : Component { foreach (T c in all) if (counts(c)) yield return c.transform.position; }
        }

        // ---- Words ----

        void Show()
        {
            string fast = Controls.FlySlow.IsPressed() ? "  (crawl)" : Controls.FlyFast.IsPressed() ? "  (sweep)" : "";
            Say(speedWords, $"{Mathf.RoundToInt(Speed)} m/s{fast}    Lens {Mathf.RoundToInt(zoom)}\u00B0");
            Say(targetWords, target != null ? "Following " + target.name : "Flying free");
            Say(helpWords, NeedsClick && !MouseLook.Caught ? "Click the city to look around.   Esc: back to your player" : "WASD fly   Q E down, up   Shift fast   Ctrl or C slow   Wheel zoom   T follow   H hide all   Esc mouse");
        }

        static void Say(Text text, string words) { if (text != null && text.text != words) text.text = words; }
    }
}
