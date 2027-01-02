using System;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Sound;
using LilYpsi.Town;
using UnityEngine;

namespace LilYpsi.Combat
{
    /// <summary>
    /// The player's fists and pistol, on foot only. A click, the right trigger or the Hit button punches, or fires when the pistol is
    /// out. 1, 2 and the wheel change weapons and R reloads. It finds out who is hit, tells the police about it, and
    /// shows the officers' shots. The rules are in MeleeCombo, Pistol and Hits.
    /// </summary>
    [DefaultExecutionOrder(20)] // after the player turned and walked
    public class PlayerCombat : MonoBehaviour
    {
        [SerializeField] GetInAndOut player;
        [SerializeField] WalkingPerson person;
        [SerializeField] PersonBody body;
        [SerializeField] MouseLook mouse;
        [SerializeField] FollowCamera followCamera;
        [SerializeField] DinerManager diners;
        [SerializeField] WantedManager wanted;
        [SerializeField] PoliceDispatch dispatch;
        [SerializeField] JailManager jail;
        [SerializeField] PlayerHealth health;
        [SerializeField] CombatEffects effects;

        const float FistsUpFor = 4f, SteadyFor = 0.55f, StillDangerous = 8f, TurnReach = 3f, TurnWithin = 75f, HitWithin = 65f, ScrollGap = 0.25f;
        const float AssistReach = 45f, AssistWithin = 8f;
        const int FromAnOfficer = 12;

        float fistsUntil, steadyUntil, firedAt = -100f, scrolledAt;
        bool walked;
        Transform eye;

        public MeleeCombo Combo { get; } = new();
        public Pistol Pistol { get; } = new();
        /// <summary>The pistol is out.</summary>
        public bool Armed { get; private set; }
        /// <summary>On foot and free to fight: no menu, not knocked out, not on the way to jail.</summary>
        public bool Ready => player.Walking && !health.Down && !Controls.InMenu && wanted.Running && !jail.Arriving;
        public bool FistsUp => Time.time < fistsUntil;
        /// <summary>Somebody who can be hit is under the crosshair.</summary>
        public bool OnTarget { get; private set; }
        public PlayerHealth Health => health;
        public CombatEffects Effects => effects;
        /// <summary>How far down the player aims, in degrees.</summary>
        public float AimPitch => eye != null && followCamera.enabled ? Mathf.DeltaAngle(0f, eye.eulerAngles.x) : 0f;

        /// <summary>In a red zone nobody calls the police for a fist fight, and shots bring fewer of them. RedZoneManager knows where that is.</summary>
        public Func<Vector3, bool> InRedZone { get; set; } = _ => false;

        /// <summary>For the other players.</summary>
        public event Action<int> Swung;
        public event Action<Vector3, Vector3> Shot;
        public event Action Reloaded;
        /// <summary>A hit that did land, for the mark around the crosshair.</summary>
        public event Action<HitKind> Landed;

        void Awake()
        {
            Combo.Started += Swing;
            Combo.Landed += Land;
            dispatch.TakesAim += (car, from, to, part) => effects.TakeAim(car, from, to, part);
            dispatch.Fired += Shoots;
            dispatch.OfficerHit += (who, _) => { if (who.Downed) Pistol.Add(FromAnOfficer); };
            health.WentDown += (_, _) => { Combo.Stop(); Equip(false); };
            health.WokeUp += _ => Pistol.Refill();
        }

        // ---- Weapons ----

        /// <summary>The pistol out, or back in. False when that is not possible right now.</summary>
        public bool Equip(bool pistol)
        {
            if (pistol == Armed) return false;
            if (pistol && (!player.Walking || health.Down || jail.State == Custody.Jailed)) return false;
            Armed = pistol;
            Combo.Stop();
            Pistol.StopReload();
            if (health.Down) return true;
            effects.Play(SoundBank.Empty, person.transform.position + Vector3.up, 0.5f);
            return true;
        }

        public bool Reload()
        {
            if (!Armed || !Pistol.Reload()) return false;
            effects.Play(SoundBank.Reload, body.Muzzle, 0.7f);
            Reloaded?.Invoke();
            return true;
        }

        void Update()
        {
            if (eye == null && Camera.main != null) eye = Camera.main.transform;
            float dt = Controls.Paused ? 0f : Time.deltaTime;
            if (walked != player.Walking)
            {
                walked = player.Walking;
                Combo.Stop();
                Pistol.StopReload();
                if (!walked && Stocks) Pistol.Refill(); // there is more in the glove box
            }
            if (Armed && jail.State == Custody.Jailed) Equip(false);
            bool ready = Ready;
            if (ready) Buttons();
            Pistol.Tick(dt);
            if (ready) Combo.Tick(dt, Tired); else if (Combo.Busy) Combo.Stop();

            body.Armed = Armed;
            body.Fighting = FistsUp && !Armed;
            body.AimPitch = AimPitch + (Pistol.Reloading ? 22f * Mathf.Sin(Pistol.ReloadPart * Mathf.PI) : 0f);
            person.Steady = Time.time < steadyUntil || Combo.Busy;
            person.Pace = Combo.Busy ? 0.35f : 1f;
            player.Reloads = Armed && walked;
            followCamera.Aiming = Armed && walked;
            dispatch.Danger = walked && !health.Down && (Armed || Time.time - firedAt < StillDangerous);
            OnTarget = Armed && ready && eye != null && Aim(out _, out _) != null;
        }

        bool Stocks => wanted.Stars == 0;
        bool Tired => diners.Energy.Winded;

        void Buttons()
        {
            if (Controls.MenuChanged == Time.frameCount) return; // the click that closed a menu
            if (Controls.Gun.WasPressedThisFrame()) Equip(true);
            else if (Controls.Fists.WasPressedThisFrame()) Equip(false);
            else if (Controls.Swap.WasPressedThisFrame()) Equip(!Armed);
            else if (mouse.TakesClicks && Mathf.Abs(Controls.Scroll.ReadValue<float>()) > 0.01f)
            {
                // One turn of the wheel sends many of these.
                if (Time.unscaledTime - scrolledAt > ScrollGap) Equip(!Armed);
                scrolledAt = Time.unscaledTime;
            }
            if (Controls.Reload.WasPressedThisFrame()) Reload();
            if (Controls.Attack.WasPressedThisFrame() || mouse.TakesClicks && Controls.Click.WasPressedThisFrame()) Attack();
        }

        /// <summary>A punch, or a shot with the pistol out.</summary>
        public void Attack()
        {
            if (!Ready) return;
            if (Armed) Fire(); else Combo.Press(Tired);
        }

        // ---- Fists ----

        void Swing(int stage)
        {
            MeleeCombo.Swing swing = MeleeCombo.Swings[stage];
            diners.Energy.Spend(swing.cost);
            fistsUntil = Time.time + FistsUpFor;
            // Turns to whoever is close, and steps in.
            Vector3 feet = person.transform.position, forward = person.transform.forward;
            if (Targets.InFront(feet, forward, TurnReach, TurnWithin) is ITarget who)
            {
                Vector3 to = who.Feet - feet;
                to.y = 0f;
                person.Turn(Vector3.SignedAngle(forward, to, Vector3.up));
                if (to.magnitude > 1f) person.Push(to.normalized * Mathf.Min(6f, (to.magnitude - 0.9f) * 6f));
            }
            else person.Push(forward * 1.2f);
            body.Punch(stage, Combo.Speed);
            effects.Play(SoundBank.Swing, feet + Vector3.up * 1.3f, 0.5f);
            Swung?.Invoke(stage);
        }

        void Land(HitKind kind)
        {
            Vector3 feet = person.transform.position, chest = feet + Vector3.up * 1.3f;
            if (Targets.InFront(feet, person.transform.forward, Hits.Reach, HitWithin) is not ITarget who) return;
            Vector3 to = Targets.Chest(who) - chest;
            Targets.Wall(chest, to.normalized, to.magnitude, out bool wall);
            if (wall) return;
            to.y = 0f;
            effects.Blow(Targets.Chest(who) - to.normalized * 0.2f, kind == HitKind.Elbow);
            Strike(who, kind, to.normalized, Combo.Strength);
        }

        void Strike(ITarget who, HitKind kind, Vector3 way, float strength)
        {
            who.Take(kind, way, strength);
            if (who is not PoliceOfficer && kind != HitKind.Bullet && !InRedZone(player.Outside)) wanted.Offend(Offence.Fighting, player.Porch ?? who.Feet); // an officer reports it themselves
            Landed?.Invoke(kind);
        }

        // ---- Pistol ----

        void Fire()
        {
            if (!Pistol.TryFire())
            {
                if (Pistol.Loaded > 0 || Pistol.Reloading) return;
                if (!Reload()) effects.Play(SoundBank.Empty, body.Muzzle, 0.7f);
                return;
            }
            firedAt = Time.time;
            steadyUntil = Time.time + SteadyFor;
            ITarget who = Aim(out Vector3 end, out bool solid);
            body.Kick();
            effects.Shot(body.Muzzle, end, solid || who != null);
            Shot?.Invoke(body.Muzzle, end);
            wanted.Offend(InRedZone(player.Outside) ? Offence.RedZoneShots : Offence.GunFire, player.Outside);
            if (who == null) return;
            Vector3 way = end - person.transform.position;
            way.y = 0f;
            Strike(who, HitKind.Bullet, way.normalized, 1f);
        }

        // From the crosshair into the city, and then from the player to that spot: what is in between is hit first.
        ITarget Aim(out Vector3 end, out bool solid)
        {
            Vector3 chest = person.transform.position + Vector3.up * 1.42f, way = eye.forward;
            Vector3 from = eye.position + way * (Vector3.Dot(chest - eye.position, way) + 0.35f);
            Trace(from, way, out Vector3 spot, out _);
            if (GameSettings.TouchControls && Helped(chest, (spot - chest).normalized) is ITarget close) spot = Targets.Chest(close);
            return Trace(chest, (spot - chest).normalized, out end, out solid);
        }

        static ITarget Trace(Vector3 from, Vector3 way, out Vector3 end, out bool solid)
        {
            float wall = Targets.Wall(from, way, Hits.Range, out solid);
            ITarget who = Targets.OnLine(from, way, wall, out float away);
            end = from + way * away;
            return who;
        }

        // A thumb is not as exact as a mouse.
        static ITarget Helped(Vector3 from, Vector3 way)
        {
            ITarget best = null;
            float least = AssistWithin;
            foreach (ITarget who in Targets.All)
            {
                if (!who.CanBeHit) continue;
                Vector3 to = Targets.Chest(who) - from;
                float off = Vector3.Angle(way, to);
                if (off > least || to.magnitude > AssistReach) continue;
                Targets.Wall(from, to.normalized, to.magnitude, out bool hidden);
                if (!hidden) (best, least) = (who, off);
            }
            return best;
        }

        // An officer shot at the player.
        void Shoots(int car, Vector3 from, Vector3 end, float damage)
        {
            effects.Shot(from, end);
            if (damage <= 0f) return;
            Vector3 way = end - from;
            way.y = 0f;
            health.Take(HitKind.Bullet, way.normalized, 1f, true, damage);
        }
    }
}
