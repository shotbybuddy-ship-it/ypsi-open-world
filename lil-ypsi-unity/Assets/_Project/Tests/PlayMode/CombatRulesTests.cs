using System.Collections.Generic;
using LilYpsi.Combat;
using LilYpsi.Crime;
using LilYpsi.Net;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>The rules of HP, fists, the pistol and the messages about them, without the city.</summary>
    public class CombatRulesTests
    {
        static void Run(MeleeCombo combo, float seconds, bool tired = false) { for (float t = 0f; t < seconds; t += 0.02f) combo.Tick(0.02f, tired); }
        static void Run(Pistol pistol, float seconds) { for (float t = 0f; t < seconds; t += 0.02f) pistol.Tick(0.02f); }

        [Test]
        public void HealthGoesDownUpAndOut()
        {
            var health = new Health();
            int outs = 0;
            health.WentDown += () => outs++;
            Assert.AreEqual(30f, health.Damage(30f));
            Assert.AreEqual(20f, health.Heal(20f));
            Assert.AreEqual(10f, health.Heal(50f), "never more than full");
            Assert.AreEqual((0f, 0f), (health.Damage(-5f), health.Heal(-5f)), "nothing the wrong way round");
            Assert.AreEqual(100f, health.Damage(400f), "never less than nothing");
            Assert.AreEqual((true, 1), (health.Down, outs));
            Assert.AreEqual((0f, 0f, 1), (health.Heal(20f), health.Damage(10f), outs), "only waking up helps now");
            health.Refill();
            Assert.AreEqual((100f, false), (health.Level, health.Down));
        }

        [Test]
        public void ThreePressesAreJabHookAndElbow()
        {
            var combo = new MeleeCombo();
            var landed = new List<HitKind>();
            var started = new List<int>();
            combo.Landed += landed.Add;
            combo.Started += started.Add;
            for (int i = 0; i < 3; i++) { combo.Press(false); Run(combo, MeleeCombo.Swings[i].length + 0.05f); }
            CollectionAssert.AreEqual(new[] { HitKind.Punch, HitKind.Hook, HitKind.Elbow }, landed);
            Assert.IsFalse(combo.Press(false), "a short rest after the elbow");
            Run(combo, MeleeCombo.AfterElbow + 0.05f);
            Assert.IsTrue(combo.Press(false));
            Assert.AreEqual(0, started[^1], "and the jab again");
            Run(combo, 2f);
            combo.Press(false);
            Assert.AreEqual(0, started[^1], "waited too long for the hook");
            Assert.Less(Hits.Damage(HitKind.Punch), Hits.Damage(HitKind.Hook));
            Assert.Less(Hits.Damage(HitKind.Hook), Hits.Damage(HitKind.Elbow));
        }

        [Test]
        public void MashingBooksOnlyTheNextSwingAndTiredIsSlower()
        {
            var combo = new MeleeCombo();
            int swings = 0;
            combo.Started += _ => swings++;
            for (int i = 0; i < 10; i++) combo.Press(false);
            Run(combo, 1.5f);
            Assert.AreEqual(2, swings);

            float Takes(bool tired)
            {
                var one = new MeleeCombo();
                one.Press(tired);
                float t = 0f;
                for (; one.Busy; t += 0.01f) one.Tick(0.01f, tired);
                return t;
            }
            Assert.Greater(Takes(true), Takes(false) * 1.3f);
            combo = new MeleeCombo();
            combo.Press(true);
            Assert.Less(combo.Strength, 1f);
        }

        [Test]
        public void ThePistolCountsItsRounds()
        {
            var pistol = new Pistol();
            Assert.IsFalse(pistol.Reload(), "still full");
            Assert.IsTrue(pistol.TryFire());
            Assert.IsFalse(pistol.TryFire(), "one shot at a time");
            for (int i = 1; i < Pistol.Magazine; i++) { Run(pistol, Pistol.Every + 0.04f); Assert.IsTrue(pistol.TryFire()); }
            Run(pistol, 1f);
            Assert.AreEqual((0, false), (pistol.Loaded, pistol.TryFire()));
            Assert.IsTrue(pistol.Reload());
            Assert.IsFalse(pistol.TryFire() || pistol.Reload());
            Run(pistol, Pistol.ReloadTime / 2f);
            Assert.That(pistol.ReloadPart, Is.InRange(0.4f, 0.6f));
            pistol.StopReload();
            Assert.AreEqual((0, Pistol.StartSpare), (pistol.Loaded, pistol.Spare), "put away too early");
            pistol.Reload();
            Run(pistol, Pistol.ReloadTime + 0.1f);
            Assert.AreEqual((Pistol.Magazine, Pistol.StartSpare - Pistol.Magazine), (pistol.Loaded, pistol.Spare));
            pistol.Add(1000);
            Assert.AreEqual(Pistol.MostSpare, pistol.Spare);
        }

        [Test]
        public void ViolenceBringsStarsAndAShootoutBringsThree()
        {
            var level = new WantedLevel();
            level.Offend(Offence.Fighting);
            Assert.AreEqual(1, level.Stars);
            for (int i = 0; i < 6; i++) level.Offend(Offence.Fighting);
            Assert.AreEqual(1, level.Stars, "fists alone never bring SWAT");

            level = new WantedLevel();
            Assert.IsTrue(level.Offend(Offence.GunFire));
            Assert.AreEqual(2, level.Stars);
            Assert.IsFalse(level.Offend(Offence.GunFire), "a few quick shots are one offence");
            for (int i = 0; i < 3; i++) { level.Tick(2f, true, 0f); level.Offend(Offence.GunFire); }
            Assert.AreEqual(3, level.Stars, "it goes on and on");

            level = new WantedLevel();
            level.Offend(Offence.HitOfficer);
            Assert.AreEqual(2, level.Stars);
            level.Offend(Offence.OfficerDown);
            Assert.AreEqual(3, level.Stars);
        }

        [Test]
        public void ALineFindsWhoStandsOnIt()
        {
            var feet = new Vector3(0f, 0f, 10f);
            Assert.IsTrue(Targets.Crosses(Vector3.up * 1.4f, Vector3.forward, feet, 1.8f, out float away));
            Assert.That(away, Is.InRange(9.4f, 10f));
            Assert.IsFalse(Targets.Crosses(Vector3.up * 1.4f, Vector3.back, feet, 1.8f, out _), "behind");
            Assert.IsFalse(Targets.Crosses(Vector3.up * 2.4f, Vector3.forward, feet, 1.8f, out _), "over the head");
            Assert.IsFalse(Targets.Crosses(new Vector3(0.6f, 1.4f, 0f), Vector3.forward, feet, 1.8f, out _), "beside");
        }

        [Test]
        public void FightNewsGoOverTheLine()
        {
            static FightNews Sent(FightNews news)
            {
                // The relay puts in who it is from, and takes out who is hit.
                string text = news.Encode();
                text = news.what == FightNews.What.Hit ? "f|3|h|" + text.Split('|', 4)[3] : "f|3|" + text.Substring(2);
                Assert.IsTrue(FightNews.TryDecode(text, out int id, out FightNews got), text);
                Assert.AreEqual((3, news.what), (id, got.what));
                return got;
            }
            Vector3 a = new(-1234.56f, 3.25f, 88.1f), b = new(20f, -1.5f, 7777.77f);
            Assert.AreEqual(2, Sent(FightNews.Punch(2)).number);
            FightNews shot = Sent(FightNews.Shot(a, b)), cop = Sent(FightNews.CopShot(1, a, b)), hit = Sent(FightNews.Hit(5, HitKind.Elbow, Vector3.right, 0.6f));
            Assert.Less(Vector3.Distance(shot.from, a) + Vector3.Distance(shot.to, b) + Vector3.Distance(cop.to, b), 0.03f);
            Assert.AreEqual(1, cop.number);
            Assert.AreEqual((HitKind.Elbow, 0.6f), (hit.kind, hit.strength));
            Assert.Greater(hit.way.x, 0.99f);
            Assert.AreEqual(HitKind.Bullet, Sent(FightNews.WasHit(HitKind.Bullet, Vector3.back)).kind);
            Sent(FightNews.Reload());
            foreach (string bad in new[] { null, "", "f|", "f|3", "f|3|x", "f|3|p", "f|3|p|NaN", "f|3|s|1|2|3", "f|x|r", "f|3|h|9|1|0|1", "f|3|s|1|2|3|4|5|1e30" }) Assert.IsFalse(FightNews.TryDecode(bad, out _, out _), bad);
        }
    }
}
