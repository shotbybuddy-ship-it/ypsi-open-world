using System.Collections.Generic;
using LilYpsi.Combat;
using LilYpsi.Crime;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Sound;
using UnityEngine;

namespace LilYpsi.Zones
{
    /// <summary>Somebody a crew can go after: our player (0) or another one.</summary>
    public struct Prey
    {
        public int id;
        public Vector3 at, speed;
    }

    /// <summary>
    /// One of a crew that watches the crate of a red zone. They stand around until somebody comes close or hits one of them.
    /// Some use their fists, and some keep their distance and take aim, long enough to be seen. Nobody follows far.
    /// In a session the game of one player moves them, and everybody else gets to see the same. They are the characters
    /// of the wardrobe, made up like everything here.
    /// </summary>
    public class Rival : MonoBehaviour, ITarget
    {
        /// <summary>How much they can take. The three punches together are 49 and a bullet is 25.</summary>
        public const float Tough = 60f, ArmedTough = 75f;
        /// <summary>What their hits take. The one who is hit looks it up here.</summary>
        public const float PunchHurts = 9f, ShotHurts = 12f;
        /// <summary>Metres at which they see somebody, and how far from their place they go after them.</summary>
        public const float Notice = 24f, Follow = 48f;
        public const float AimTime = 1.05f;
        const float AngryFor = 12f, Reach = 1.45f, Lands = 0.34f, Settled = 0.16f, Radius = 0.3f, RunSpeed = 5.3f, Near = 11f, Gunfight = 34f, CatchUp = 60f;

        readonly RaycastHit[] hits = new RaycastHit[16];
        CharacterController shape;
        WalkingPerson person;
        PersonBody body;
        RedZoneManager turf;
        PoliceDispatch dispatch;
        Vector3 home, aimAt, still;
        float homeYaw, angryUntil, stunnedUntil, rest, aimed, landAt, offGround, stillFor, sideUntil;
        int side = 1, stage, preyId;
        PlayerTrack track;
        CrewState shown;

        public int Zone { get; private set; }
        public int Number { get; private set; }
        public bool HasPistol { get; private set; }
        /// <summary>Our game moves this one.</summary>
        public bool Ours { get; private set; }
        public Health Health { get; private set; }
        public PersonBody Body => body;
        /// <summary>After somebody right now.</summary>
        public bool Angry { get; private set; }
        public bool Downed { get; private set; }

        public Vector3 Feet => transform.position;
        public float Tall => body.Height;
        public bool CanBeHit => isActiveAndEnabled && !Downed;

        internal static Rival Make(RedZoneManager turf, PoliceDispatch dispatch, int zone, int number)
        {
            RedZones.Zone z = turf.Map.zones[zone];
            var made = new GameObject($"Crew {zone} {number}");
            made.SetActive(false);
            made.transform.SetParent(turf.transform, false);
            var shape = made.AddComponent<CharacterController>();
            (shape.height, shape.radius, shape.center, shape.slopeLimit, shape.stepOffset, shape.skinWidth) = (1.75f, Radius, new Vector3(0f, 0.9f, 0f), 50f, 0.35f, 0.03f);
            var rival = made.AddComponent<Rival>();
            (rival.turf, rival.shape, rival.person, rival.Zone, rival.Number, rival.home) = (turf, shape, made.AddComponent<WalkingPerson>(), zone, number, z.crew[number]);
            rival.person.WaterHeight = -1000f;
            rival.person.SprintTimes = RunSpeed / 6f;
            rival.HasPistol = number >= z.crew.Length - z.armed;
            Vector3 outward = z.crew[number] - z.stash;
            rival.homeYaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg; // back to the crate
            rival.body = PersonBody.Make(made.transform, Look(zone, number));
            rival.dispatch = dispatch;
            made.SetActive(true);
            rival.Stand();
            return rival;
        }

        /// <summary>The same people in everybody's game. Only two fits for each crew, to keep a phone's memory free.</summary>
        static CharacterProfile Look(int zone, int number)
        {
            CharacterProfile look = CharacterProfile.Local(7100 + zone * 10 + number);
            look.frame = number % 2;
            string fit = look.Female ? HerFits[zone % HerFits.Length] : HisFits[zone % HisFits.Length];
            foreach (WearItem f in Wardrobe.Fits) if (f.Id == fit) look.fit = f.Number;
            look.bag = 0;
            return look.Tidy();
        }
        static readonly string[] HisFits = { "fit.crewneck", "fit.v-neck", "fit.grey-sweatsuit" }, HerFits = { "fit.cat-crewneck", "fit.white-tee" };

        void OnEnable() => Targets.Add(this);
        void OnDisable() => Targets.Remove(this);

        /// <summary>At their place again, as good as new.</summary>
        internal void Stand()
        {
            Health = new Health(HasPistol ? ArmedTough : Tough);
            (Downed, Angry, angryUntil, stunnedUntil, aimed, landAt, rest, track) = (false, false, 0f, 0f, 0f, 0f, Random.Range(0.2f, 0.9f), null);
            (body.Down, body.Armed, body.Fighting) = (false, false, false);
            PutAt(home, homeYaw);
        }

        // Somebody whom another game moves is not solid here. The player's car goes through the others too, as with officers,
        // and Unity forgets that whenever they are switched off.
        void PutAt(Vector3 feet, float yaw)
        {
            person.MoveTo(feet, yaw);
            shape.enabled = person.enabled = Ours;
            if (Ours) dispatch.PassThroughPlayersCar(shape);
        }

        /// <summary>Our game moves them from now on, or not any more.</summary>
        internal void SetOurs(bool ours)
        {
            if (Ours == ours) return;
            Ours = ours;
            track = null;
            PutAt(transform.position, transform.eulerAngles.y);
            (aimed, landAt, stillFor) = (0f, 0f, 0f);
        }

        /// <summary>The game is paused or the map is loading.</summary>
        internal void Hold(bool on)
        {
            bool walks = Ours && !on;
            if (person.enabled != walks) person.enabled = walks;
            if (body.Rig != null) body.Rig.animator.speed = on ? 0f : 1f;
        }

        /// <summary>The whole session knows that this one is on the ground, or up again.</summary>
        internal void SetDown(bool down)
        {
            if (Downed == down) return;
            if (!down) { Stand(); return; }
            (Downed, Angry, aimed, landAt) = (true, false, 0f, 0f);
            (body.Down, body.Armed, body.Fighting) = (true, false, false);
            person.SetInput(0f, 0f, false, false);
        }

        // ---- Being hit ----

        /// <summary>Our player hit this one.</summary>
        public void Take(HitKind kind, Vector3 way, float strength)
        {
            if (!CanBeHit) return;
            body.Flinch(way, kind == HitKind.Elbow ? 1.4f : 1f);
            if (Ours) Suffer(kind, way, strength, 0); else turf.AskToStrike(this, kind, way, strength);
        }

        /// <param name="by">Which player did it, 0 is ours.</param>
        internal void Suffer(HitKind kind, Vector3 way, float strength, int by)
        {
            if (!CanBeHit || !Ours) return;
            Health.Damage(Hits.Damage(kind) * Mathf.Clamp01(strength));
            person.Push(way * Hits.Push(kind));
            body.Flinch(way, kind == HitKind.Elbow ? 1.4f : 1f);
            (stunnedUntil, aimed, landAt) = (Time.time + Hits.Stagger(kind), 0f, 0f);
            Anger(by);
            turf.WasStruck(this, kind, way, by);
        }

        internal void Anger(int by) => (angryUntil, preyId) = (Time.time + AngryFor, by);

        // ---- Thinking, when our game moves them ----

        internal void Think(float dt, IReadOnlyList<Prey> prey)
        {
            offGround = person.OnGround ? 0f : offGround + dt;
            (body.Speed, body.Jumping) = (person.Speed, offGround > 0.09f);
            if (Downed || Time.time < stunnedUntil)
            {
                person.SetInput(0f, 0f, false, false);
                return;
            }
            if (landAt > 0f && Time.time >= landAt) Land(prey);

            Vector3 here = transform.position;
            Prey? goal = Choose(prey, here);
            bool was = Angry;
            Angry = goal != null;
            if (Angry && !was) { turf.Alert(this, goal.Value.id); turf.Shout(this, goal.Value.id); rest = Mathf.Max(rest, 0.5f); }
            body.Fighting = Angry && !HasPistol;
            body.Armed = Angry && HasPistol;
            if (goal is not Prey who)
            {
                aimed = 0f;
                Health.Heal(dt * 4f);
                GoTo(home, 0.7f, false, dt, Quaternion.Euler(0f, homeYaw, 0f) * Vector3.forward);
                return;
            }
            Vector3 to = Flat(who.at - here);
            rest -= dt;
            if (HasPistol) Gun(dt, who, to); else Fists(dt, who, to);
        }

        // The closest one they can see, and whoever hit them from wherever that was.
        Prey? Choose(IReadOnlyList<Prey> prey, Vector3 here)
        {
            Prey? best = null;
            float least = float.MaxValue;
            bool angry = Time.time < angryUntil;
            foreach (Prey p in prey)
            {
                float away = Flat(p.at - here).magnitude;
                if (Flat(p.at - home).magnitude > Follow && !(angry && p.id == preyId && away < CatchUp) || Mathf.Abs(p.at.y - here.y) > 9f) continue;
                if (away > (Angry ? Follow : Notice) && !(angry && p.id == preyId)) continue;
                if (!Angry && !angry && !Sees(p.at)) continue;
                if (away < least) (best, least) = (p, away);
            }
            return best;
        }

        bool Sees(Vector3 feet)
        {
            Vector3 eye = transform.position + Vector3.up * 1.6f, to = feet + Vector3.up * 1.3f - eye;
            Targets.Wall(eye, to.normalized, to.magnitude, out bool wall);
            return !wall;
        }

        void Fists(float dt, Prey who, Vector3 to)
        {
            if (to.magnitude > Reach)
            {
                GoTo(who.at, Reach * 0.8f, to.magnitude > 3f, dt, to);
                return;
            }
            person.SetInput(0f, 0f, false, false);
            stillFor = 0f;
            Face(to, dt);
            if (rest > 0f || landAt > 0f) return;
            stage = (stage + 1) % 2; // jab and hook. The elbow is the player's own
            body.Punch(stage);
            turf.Swings(this, stage);
            (landAt, rest) = (Time.time + Lands, Random.Range(1f, 1.5f));
        }

        void Land(IReadOnlyList<Prey> prey)
        {
            landAt = 0f;
            foreach (Prey p in prey)
            {
                Vector3 to = Flat(p.at - transform.position);
                if (to.magnitude > Hits.Reach || Mathf.Abs(p.at.y - transform.position.y) > 1.3f || to.magnitude > 0.45f && Vector3.Angle(transform.forward, to) > 65f) continue;
                turf.Hit(this, p.id, stage == 0 ? HitKind.Punch : HitKind.Hook, to.normalized, p.at);
                return;
            }
        }

        void Gun(float dt, Prey who, Vector3 to)
        {
            bool clear = Sees(who.at);
            if (aimed <= 0f && (!clear || to.magnitude > Gunfight || rest > 0f && to.magnitude > Near))
            {
                GoTo(who.at, clear ? Near * 0.8f : 1f, to.magnitude > 16f || !clear, dt, to);
                return;
            }
            person.SetInput(0f, 0f, false, false);
            stillFor = 0f;
            float off = Face(to, dt);
            body.AimPitch = Mathf.Clamp(-Mathf.Atan2(who.at.y - transform.position.y, to.magnitude) * Mathf.Rad2Deg, -40f, 40f);
            if (rest > 0f) return;
            if (!clear) { (aimed, rest) = (0f, 0.4f); return; }
            if (aimed <= 0f && (off > 15f || Mathf.Abs(person.Speed) > 0.8f)) return;
            aimed += dt;
            // The last moment it does not follow any more: whoever moves then is missed. As with the police.
            if (aimed < AimTime - Settled || aimAt == default) aimAt = who.at + Vector3.up * 1.2f;
            turf.Aims(this, aimAt, Mathf.Clamp01(aimed / AimTime));
            if (aimed < AimTime) return;
            Vector3 from = body.Muzzle;
            Vector2 wide = Random.insideUnitCircle * (who.speed.magnitude > 3f ? 4f : 2.4f);
            Vector3 way = Quaternion.LookRotation(aimAt - from) * Quaternion.Euler(wide.y, wide.x, 0f) * Vector3.forward;
            float wall = Targets.Wall(from, way, Hits.Range, out _);
            bool hit = Targets.Crosses(from, way, who.at, 1.78f, out float away) && away < wall;
            body.Kick();
            turf.Shoots(this, from, from + way * (hit ? away : wall));
            if (hit) turf.Hit(this, who.id, HitKind.Bullet, Flat(way).normalized, who.at);
            (aimed, aimAt, rest) = (0f, default, Random.Range(1.4f, 2.4f));
        }

        // ---- Walking ----

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void GoTo(Vector3 spot, float stopAt, bool run, float dt, Vector3 thenLook)
        {
            Vector3 here = transform.position, way = Flat(spot - here);
            if (way.magnitude < stopAt)
            {
                stillFor = 0f;
                Face(thenLook, dt);
                person.SetInput(0f, 0f, false, false);
                return;
            }
            stillFor = Vector3.Distance(here, still) > 0.8f ? 0f : stillFor + dt;
            if (stillFor == 0f) still = here;
            bool hop = stillFor > 0.7f && Mathf.Repeat(stillFor, 1.1f) < dt;
            if (stillFor > 2.2f) (side, sideUntil, stillFor) = (-side, Time.time + 1.5f, 0.01f);
            // Nobody saw them get stuck behind a fence on the way back.
            if (!Angry && Flat(home - here).magnitude > CatchUp * 1.5f) { PutAt(home, homeYaw); return; }
            float off = Face(Around(way), dt);
            person.SetInput(off > 80f ? 0f : 1f, 0f, run, hop);
        }

        bool Free(Vector3 way, float far)
        {
            int count = Physics.SphereCastNonAlloc(transform.position + Vector3.up * 0.95f, Radius * 0.9f, way.normalized, hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (hits[i].collider is not CharacterController && hits[i].normal.y < 0.6f) return false;
            return true;
        }

        // Walls and cars in the way: the smallest turn that is free, and then a while on the same side.
        Vector3 Around(Vector3 way)
        {
            float feel = Mathf.Min(2.4f, way.magnitude);
            if (Time.time > sideUntil && Free(way, feel)) return way;
            for (int i = 0; i < 10; i++)
            {
                int s = i < 5 ? side : -side;
                Vector3 other = Quaternion.Euler(0f, 25f * (i % 5 + 1) * s, 0f) * way;
                if (!Free(other, feel)) continue;
                (side, sideUntil) = (s, Time.time + 0.5f);
                return other;
            }
            return way;
        }

        float Face(Vector3 way, float dt)
        {
            if (way.sqrMagnitude < 1e-4f) return 0f;
            float off = Vector3.SignedAngle(Flat(transform.forward), way, Vector3.up), step = Mathf.Clamp(off, -540f * dt, 540f * dt);
            person.Turn(step);
            return Mathf.Abs(off - step);
        }

        // ---- Pictures, when somebody else's game moves them ----

        internal CrewState State() => new()
        {
            number = Number, at = transform.position, yaw = transform.eulerAngles.y, speed = body.Speed, aim = aimed > 0f ? Mathf.Clamp01(aimed / AimTime) : 0f, aimAt = aimAt,
            flags = (body.Armed ? CrewState.Flag.Armed : 0) | (body.Fighting ? CrewState.Flag.Fighting : 0) | (body.Jumping ? CrewState.Flag.InAir : 0) | (Downed ? CrewState.Flag.Down : 0),
        };

        internal void Hear(CrewState s, double time, double now)
        {
            shown = s;
            (track ??= new PlayerTrack()).Add(new PlayerState { time = time, driving = true, at = s.at, turn = new Vector3(0f, s.yaw, 0f), speed = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward * s.speed }, now);
        }

        internal void Show(double now)
        {
            if (track == null || track.Count == 0) { body.Speed = 0f; return; }
            PlayerState s = track.At(now);
            transform.SetPositionAndRotation(s.at, Quaternion.Euler(0f, s.turn.y, 0f));
            Angry = !Downed && (shown.Has(CrewState.Flag.Armed) || shown.Has(CrewState.Flag.Fighting));
            (body.Speed, body.Jumping) = (Vector3.Dot(s.speed, transform.forward), shown.Has(CrewState.Flag.InAir));
            (body.Armed, body.Fighting) = (!Downed && shown.Has(CrewState.Flag.Armed), !Downed && shown.Has(CrewState.Flag.Fighting));
            if (shown.aim > 0f && !Downed) turf.Aims(this, shown.aimAt, shown.aim);
        }
    }
}
