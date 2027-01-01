using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Town;
using LilYpsi.UI;
using LilYpsi.Wayfinding;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Pose = LilYpsi.People.Pose;

namespace LilYpsi.Tests
{
    /// <summary>Somebody to hit who never hits back.</summary>
    class Dummy : ITarget
    {
        public readonly List<HitKind> hits = new();
        public Vector3 Feet { get; set; }
        public float Tall => 1.8f;
        public bool CanBeHit => true;
        public void Take(HitKind kind, Vector3 way, float strength) => hits.Add(kind);
    }

    /// <summary>Fists, the pistol and HP in the real city, without police.</summary>
    public class YpsiCombatTests : CrimeTest
    {
        static PlayerCombat Combat => The<PlayerCombat>();
        static PlayerHealth HP => The<PlayerHealth>();
        static CombatHud Bars => The<CombatHud>();
        static PersonBody Me => The<WalkingPerson>().GetComponentInChildren<PersonBody>();
        readonly Dummy dummy = new();
        Mouse mouse;

        [UnitySetUp]
        public IEnumerator StepOut()
        {
            mouse = InputSystem.AddDevice<Mouse>();
            The<MouseLook>().NeedsClick = false;
            Player.WalkFrom(car.transform.position - car.transform.right * 3f, car.transform.eulerAngles.y);
            yield return new WaitForSeconds(0.6f);
        }

        [TearDown]
        public void PutAway()
        {
            Targets.Remove(dummy);
            InputSystem.RemoveDevice(mouse);
        }

        IEnumerator Click()
        {
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return new WaitForSeconds(0.05f);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSeconds(0.05f);
        }

        void PutDummy(float ahead)
        {
            Transform me = Player.Current;
            dummy.Feet = me.position + me.forward * ahead;
            Targets.Add(dummy);
        }

        static void Close(string name, Transform who, Vector3 from, float wide = 40f)
        {
            var eye = new GameObject("Eye").AddComponent<Camera>();
            (eye.fieldOfView, eye.nearClipPlane) = (wide, 0.05f);
            eye.transform.position = who.TransformPoint(from);
            eye.transform.LookAt(who.position + Vector3.up * 1.15f);
            Photo(name, eye);
            Object.Destroy(eye.gameObject);
        }

        [UnityTest]
        public IEnumerator ClicksAreJabHookAndElbow()
        {
            var swung = new List<int>();
            Combat.Swung += swung.Add;
            PutDummy(1.3f);
            float energy = The<DinerManager>().Energy.Level;
            for (int i = 0; i < 3; i++)
            {
                yield return Click();
                yield return new WaitForSeconds(0.1f);
                Close("fight_punch" + i, Player.Current, new Vector3(2f, 1.5f, 1.6f));
                yield return Until(() => !Combat.Combo.Busy, 1.5f, "the swing never ends");
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, swung);
            CollectionAssert.AreEqual(new[] { HitKind.Punch, HitKind.Hook, HitKind.Elbow }, dummy.hits);
            Assert.Less(The<DinerManager>().Energy.Level, energy - 10f, "punching is hard work");
            Assert.AreEqual(1, Wanted.Stars, "a fight in the street");
            Assert.Greater(Combat.Effects.Flashes + 1, 0);
            yield return new WaitForSeconds(0.9f);
            Assert.IsTrue(Me.Fighting, "fists stay up for a moment");
            Close("fight_idle", Player.Current, new Vector3(1.6f, 1.5f, 2.2f));

            // Too far, and behind: nothing.
            dummy.hits.Clear();
            PutDummy(5f);
            yield return Click();
            yield return new WaitForSeconds(0.7f);
            PutDummy(-1.3f);
            yield return Click();
            yield return new WaitForSeconds(0.9f);
            Assert.IsEmpty(dummy.hits);
        }

        [UnityTest]
        public IEnumerator ThePistolFiresReloadsAndHits()
        {
            Assert.IsFalse(Combat.Armed || Bars.CrosshairShows);
            Me.Rig.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // no camera draws in a test, and then the bones would stand still
            yield return Tap(Key.Digit2);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(Combat.Armed && Me.Armed && Bars.CrosshairShows);
            StringAssert.Contains("12 / 48", Bars.Rounds);
            Transform hand = Me.Rig.animator.GetBoneTransform(HumanBodyBones.RightHand);
            Close("pistol_side", Player.Current, new Vector3(1.7f, 1.5f, 0.7f));
            Close("pistol_hand", Player.Current, new Vector3(0.8f, 1.45f, 0.9f), 30f);
            PhotoOfScreen("pistol_screen");
            Debug.Log($"[Combat] gun {Player.Current.InverseTransformPoint(Me.Rig.sidearm.transform.position):F3} muzzle {Player.Current.InverseTransformPoint(Me.Muzzle):F3} barrel {Player.Current.InverseTransformDirection(Me.Rig.sidearm.transform.forward):F2}");
            Assert.IsTrue(Me.Rig.sidearm.activeInHierarchy && Me.Rig.sidearm.transform.IsChildOf(hand), "in the right hand");
            Assert.Less(Vector3.Distance(Me.Rig.sidearm.transform.position, hand.position), 0.14f);
            yield return Until(() => Vector3.Angle(Me.Rig.sidearm.transform.forward, Player.Current.forward) < 20f, 0.6f, "does not point ahead");

            // Right under the crosshair.
            Transform eye = Camera.main.transform;
            Vector3 ahead = new Vector3(eye.forward.x, 0f, eye.forward.z).normalized, spot = eye.position + ahead * 9f;
            dummy.Feet = new Vector3(spot.x, Player.Current.position.y, spot.z);
            dummy.Feet = new Vector3(spot.x, eye.position.y + eye.forward.y / new Vector2(eye.forward.x, eye.forward.z).magnitude * 9f - 1.2f, spot.z);
            Targets.Add(dummy);
            yield return null;
            yield return null;
            Assert.IsTrue(Combat.OnTarget, "the crosshair is on them");
            int flashes = Combat.Effects.Flashes;
            yield return Click();
            Assert.AreEqual((11, 1), (Combat.Pistol.Loaded, dummy.hits.Count));
            Assert.AreEqual(HitKind.Bullet, dummy.hits[0]);
            Assert.Greater(Combat.Effects.Flashes, flashes);
            Assert.AreEqual(2, Wanted.Stars, "everybody heard that");
            yield return new WaitForSeconds(Pistol.Every);
            Combat.Attack();
            yield return null;
            PhotoOfScreen("pistol_shot");
            yield return new WaitForSeconds(0.4f);

            yield return Tap(Key.R);
            Assert.IsTrue(Combat.Pistol.Reloading && Player.Walking, "R reloads and does not start over");
            Close("pistol_reload", Player.Current, new Vector3(1.7f, 1.5f, 0.9f));
            yield return new WaitForSeconds(Pistol.ReloadTime);
            Assert.AreEqual((12, 46), (Combat.Pistol.Loaded, Combat.Pistol.Spare));

            // The last round, and then it reloads by itself.
            for (int i = 0; i < 12; i++) { Combat.Attack(); yield return new WaitForSeconds(Pistol.Every + 0.05f); }
            Assert.AreEqual(0, Combat.Pistol.Loaded);
            Combat.Attack();
            Assert.IsTrue(Combat.Pistol.Reloading);

            // Walking with it, the wheel, and the car.
            Press(Key.W);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(Pose.Walk, Me.Pose);
            Close("pistol_walk", Player.Current, new Vector3(1.9f, 1.4f, 1.2f));
            Press();
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = new Vector2(0f, 120f) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(Combat.Armed, "the wheel puts it away");
            Assert.IsFalse(Me.Armed || Me.Rig.sidearm.activeInHierarchy);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator KnockedOutAndBackOnTheirFeet()
        {
            Assert.AreEqual(1f, Bars.Part, 0.01f);
            Assert.AreEqual(30f, HP.Damage(30f));
            yield return null;
            Assert.AreEqual(0.7f, Bars.Part, 0.01f);
            StringAssert.Contains("70", Bars.Words);
            Assert.AreEqual(10f, HP.Heal(10f), "like food will do");
            Combat.Equip(true);
            Wanted.Offend(Offence.GunFire, Player.Current.position);
            int cash = Wallet.Cash;
            HP.Damage(500f);
            Assert.IsTrue(HP.Down);
            yield return new WaitForSeconds(1.6f);
            Assert.AreEqual(Pose.Down, Me.Pose);
            Assert.IsTrue(Bars.KnockedOutShows && Controls.InMenu && !Combat.Armed);
            StringAssert.Contains("KNOCKED OUT", Bars.KnockedOutWords);
            Assert.AreEqual((0, 0f), (Wanted.Stars, HP.Heal(50f)));
            Close("ko_body", Player.Current, new Vector3(3f, 1.8f, 1f), 50f);
            PhotoOfScreen("ko_screen");
            yield return Until(() => !HP.Down, 4f, "never wakes up");
            yield return MapToLoad();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual((100f, 0, cash - HP.ClinicFee), (HP.Level, Wanted.Stars, Wallet.Cash));
            Assert.IsTrue(Player.Walking && !Controls.InMenu && !Bars.KnockedOutShows && !Me.Down);
            Assert.Less(The<Travel.BusStops>().Hubs.Min(h => Vector3.Distance(h.stop, Player.Current.position)), 4f, "at a stop");
            Assert.AreEqual(0f, HP.Damage(50f), "a moment of peace");
            // Nothing is stuck: walks, and can be knocked out again without any cash.
            Vector3 from = Player.Current.position;
            yield return Hold(0.8f, Key.W);
            Press();
            Assert.Greater(Vector3.Distance(from, Player.Current.position), 0.8f);
            yield return new WaitForSeconds(PlayerHealth.SafeFor);
            Wallet.TryPay(Wallet.Cash - 15);
            HP.Damage(500f);
            yield return Until(() => !HP.Down, 6f, "the second time");
            Assert.AreEqual((0, 100f), (Wallet.Cash, HP.Level), "pays what there is");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator KnockedOutInJailStaysInJail()
        {
            yield return GoToJail(1);
            Assert.IsFalse(Combat.Equip(true), "no pistol in the yard");
            HP.Damage(500f);
            yield return Until(() => !HP.Down, 6f, "never wakes up");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(Custody.Jailed, Jail.State);
            Assert.IsTrue(Player.Walking && !Controls.InMenu);
        }
    }

    /// <summary>Officers and SWAT who shoot back.</summary>
    public class YpsiShootoutTests : CrimeTest
    {
        protected override bool Police => true;
        static PlayerCombat Combat => The<PlayerCombat>();
        static PlayerHealth HP => The<PlayerHealth>();

        // Out of the car, with an officer close by.
        IEnumerator Meet(int stars)
        {
            yield return Until(() => Radio.Cars.Count(c => c.OnDuty) == 2, 5f, "no patrols");
            Wanted.Offend(stars == 1 ? Offence.HouseAlarm : Offence.OfficerDown, car.transform.position);
            Assert.AreEqual(stars, Wanted.Stars);
            Vector3 way = car.transform.forward, spot = car.transform.position - way * 15f;
            spot.y = SurfaceAt(Gps.Flat(spot)).point.y;
            Radio.Cars[0].PutAt(spot, Gps.Flat(way).normalized);
            Radio.Cars[0].Send(true, 0);
            Physics.SyncTransforms();
            Player.WalkFrom(car.transform.position - car.transform.right * 1.8f, car.transform.eulerAngles.y + 180f);
            if (stars == 3) Combat.Equip(true);
            yield return Until(() => Radio.Cars[0].OfficerOut, 8f, "nobody stepped out");
        }

        // Turns the player and the view to somebody.
        static void LookAt(Vector3 spot)
        {
            Transform eye = Camera.main.transform;
            Vector3 to = spot - eye.position;
            float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(eye.forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);
            float up = Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg - Mathf.Asin(eye.forward.y) * Mathf.Rad2Deg;
            The<WalkingPerson>().Turn(turn);
            The<FollowCamera>().TurnWithTarget(turn);
            The<FollowCamera>().Look(0f, up);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator PunchingAnOfficerDown()
        {
            yield return Meet(1);
            PoliceOfficer officer = Radio.Cars[0].Officer;
            Assert.Less(officer.Body.Uniform, PersonBody.Swat);
            for (float end = Time.time + 25f; Time.time < end && !officer.Downed;)
            {
                LookAt(Targets.Chest(officer));
                if (Vector3.Distance(officer.Position, Player.Current.position) < 1.8f) Combat.Attack();
                Assert.AreEqual(Custody.Free, Jail.State, "a punch stops the arrest");
                yield return null;
            }
            Assert.IsTrue(officer.Downed, $"{officer.Health.Level} HP left");
            Assert.AreEqual(3, Wanted.Stars);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(Pose.Down, officer.Body.Pose);
            yield return Until(() => !Radio.Cars[0].OfficerOut, 12f, "lies there for ever");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator SwatTakesAimAndShootsBack()
        {
            int aims = 0, shots = 0;
            float aimed = 0f, atShot = 0f;
            Radio.TakesAim += (_, _, _, part) => { aims++; aimed = part; };
            Radio.Fired += (_, _, _, _) => { if (shots++ == 0) atShot = aimed; };
            yield return Meet(3);
            PoliceOfficer officer = Radio.Cars[0].Officer;
            Assert.AreEqual((PersonBody.Swat, PoliceOfficer.SwatTough), (officer.Body.Uniform, officer.Health.Most));
            bool photo = false;
            for (float end = Time.time + 20f; Time.time < end && !HP.Down && (shots < 12 || HP.Part == 1f);)
            {
                LookAt(Targets.Chest(officer));
                if (!photo && aimed > 0.6f) { photo = true; PhotoOfScreen("swat_aims"); }
                yield return null;
            }
            Assert.Greater(aims, 10, "no warning");
            Assert.Greater(atShot, 0.95f, "shot before the aim was done");
            Assert.GreaterOrEqual(shots, 3);
            Assert.Less(HP.Part, 1f, $"{shots} shots and none hit somebody who stands still");
            Assert.AreEqual(Custody.Free, Jail.State, "shoots instead of an arrest");
            Debug.Log($"[Combat] {shots} shots of SWAT took {HP.Most - HP.Level} HP");

            // And the player shoots back.
            HP.Heal(100f);
            float had = officer.Health.Level;
            for (float end = Time.time + 8f; Time.time < end && !HP.Down && officer.OnDuty && officer.Health.Level >= had;)
            {
                LookAt(Targets.Chest(officer));
                yield return null;
                if (Combat.OnTarget) Combat.Attack();
            }
            Assert.Less(officer.Health.Level, had, "the bullets go past the officer");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator KnockedOutByThePoliceEndsTheChase()
        {
            yield return Meet(3);
            HP.Damage(95f);
            yield return Until(() => HP.Down, 40f, "they never hit");
            yield return new WaitForSeconds(0.5f);
            StringAssert.Contains("BUSTED", The<CombatHud>().KnockedOutWords);
            yield return Until(() => !HP.Down, 6f, "never wakes up");
            yield return MapToLoad();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual((0, 100f, Custody.Free), (Wanted.Stars, HP.Level, Jail.State));
            Assert.IsFalse(Radio.Cars.Any(c => c.Responding));
        }
    }

    /// <summary>A fight with another player, over a pretend relay.</summary>
    public class YpsiFightOnlineTests : OnlineTest
    {
        PretendLine line;
        protected override System.Func<ILine> Line => () => line = new PretendLine { Open = true, Answer = new[] { PretendLine.Card(3, new CharacterProfile { name = "Tasha", frame = 1, fit = 10 }) } };

        // She stands there for a while.
        IEnumerator Stands(float seconds, Vector3 at, PlayerState.Flag flags = 0)
        {
            for (float from = Time.time, next = from; Time.time - from < seconds;)
            {
                if (Time.time >= next)
                {
                    next += 1f / 12f;
                    line.coming.Add(new PlayerState { time = Time.realtimeSinceStartupAsDouble, at = at, turn = new Vector3(0f, 90f, 0f), flags = flags, carAt = at + Vector3.right * 30f }.Encode().Insert(2, "3|"));
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PunchesShotsAndHitsGoBothWays()
        {
            yield return null;
            Player.WalkFrom(car.transform.position - car.transform.right * 3f, car.transform.eulerAngles.y);
            yield return new WaitForSeconds(0.5f);
            var combat = The<PlayerCombat>();
            PlayerHealth hp = combat.Health;
            Transform me = Player.Current;
            Vector3 there = me.position + me.forward * 1.3f;
            yield return Stands(0.6f, there);
            RemotePlayer her = Net.Others[3];
            Assert.IsTrue(her.CanBeHit);

            combat.Attack();
            yield return Stands(0.6f, there);
            Assert.Contains("f|p|0", line.sent);
            string hit = line.sent.FirstOrDefault(t => t.StartsWith("f|h|3|0|"));
            Assert.IsNotNull(hit, "no hit was sent");
            Assert.IsEmpty(her.GetComponentsInChildren<Collider>(true), "still cannot push anybody");

            // She hits back, and ends it.
            line.coming.Add("f|3|p|1");
            line.coming.Add("f|3|h|1|0|1|1");
            yield return Stands(0.2f, there, PlayerState.Flag.Fighting);
            Assert.AreEqual(100f - Hits.Damage(HitKind.Hook), hp.Level);
            Assert.IsTrue(line.sent.Any(t => t.StartsWith("f|w|1|")), "the others see us flinch");

            // Her pistol, her shot, and the officer after her.
            int flashes = combat.Effects.Flashes;
            yield return Stands(0.5f, there, PlayerState.Flag.Pistol);
            Assert.IsTrue(her.Body.Armed && her.Body.Rig.sidearm.activeInHierarchy);
            string N(Vector3 v) => FormattableString(v);
            line.coming.Add($"f|3|s|{N(there + Vector3.up * 1.4f)}|{N(there + Vector3.up * 1.4f + Vector3.right * 20f)}");
            line.coming.Add($"f|3|c|1|{N(there + Vector3.right * 9f + Vector3.up * 1.4f)}|{N(there + Vector3.up)}");
            yield return Stands(0.2f, there, PlayerState.Flag.Pistol);
            Assert.AreEqual(flashes + 2, combat.Effects.Flashes);
            line.coming.Add("f|3|w|3|0|1");
            yield return Stands(0.8f, there, PlayerState.Flag.Down);
            Assert.IsTrue(her.Body.Down && !her.CanBeHit);
            Assert.AreEqual(Pose.Down, her.Body.Pose);

            // And what we send about ourselves.
            combat.Equip(true);
            line.sent.Clear();
            yield return Stands(0.5f, there + Vector3.right * 5f);
            combat.Attack();
            yield return null;
            combat.Reload();
            Assert.IsTrue(line.sent.Any(t => t.StartsWith("f|s|")) && line.sent.Contains("f|r"));
            Assert.IsTrue(Ours().Any(f => (f & PlayerState.Flag.Pistol) != 0));
            hp.Damage(500f);
            line.sent.Clear();
            yield return Stands(0.8f, there + Vector3.right * 5f);
            Assert.IsTrue(Ours().Any(f => (f & PlayerState.Flag.Down) != 0));
            yield return Until(() => !hp.Down);
            yield return MapToLoad();
            line.sent.Clear();
            yield return new WaitForSeconds(0.8f);
            Assert.IsTrue(Ours().Any() && Ours().All(f => (f & (PlayerState.Flag.Down | PlayerState.Flag.Pistol)) == 0), "on our feet again");
        }

        IEnumerable<PlayerState.Flag> Ours() => line.sent.Where(t => t.StartsWith("s|")).Select(t => (PlayerState.Flag)int.Parse(t.Split('|')[12])).ToArray();
        static string FormattableString(Vector3 v) => string.Join("|", new[] { v.x, v.y, v.z }.Select(f => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));

        static IEnumerator Until(System.Func<bool> done)
        {
            for (float end = Time.time + 7f; !done() && Time.time < end;) yield return null;
            Assert.IsTrue(done());
        }
    }
}
