using System.Collections.Generic;
using LilYpsi.Crime;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>The rules of burglaries, wanted stars, arrest, jail and the ankle monitor, without the game around them.</summary>
    public class CrimeRulesTests
    {
        static Burglaries Heist(params float[] dice)
        {
            var rolls = new Queue<float>(dice);
            return new Burglaries(3) { Dice = () => rolls.Count > 0 ? rolls.Dequeue() : 0.99f };
        }

        static readonly LootKind[] all = { LootKind.Cash, LootKind.Jewelry, LootKind.Electronics, LootKind.Safe, LootKind.Cash };

        static void Wait(Burglaries b, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f) b.Tick(0.05f);
        }

        [Test]
        public void PayIsWhatWasAgreedAndGrowsWithTheHouse()
        {
            int lastCash = 0, lastGoods = 0;
            float lastQuiet = 999f;
            foreach (Toughness t in new[] { Toughness.Easy, Toughness.Medium, Toughness.Tough })
                for (float roll = 0f; roll <= 1f; roll += 0.25f)
                {
                    var b = new Burglaries(1) { Dice = () => roll };
                    Haul haul = default;
                    b.Done += h => haul = h;
                    Assert.IsTrue(b.Enter(0, t, all));
                    foreach (int i in new[] { 0, 1, 2, 4 }) { Assert.IsTrue(b.Grab(i)); Assert.Greater(b[i].value, 0); }
                    Assert.IsFalse(b.Alarmed);
                    Assert.That(b.Taken.cash, Is.InRange(25, 60), $"{t} {roll}");
                    Assert.That(b[3].value, Is.InRange(Burglaries.Safe(t).low, Burglaries.Safe(t).high));
                    b.Leave();
                    Assert.That(haul.goods, Is.InRange(120, 350), $"{t} {roll}");
                    Assert.AreEqual(haul.goods, b.HotGoods);
                    if (roll > 0f) continue;
                    Assert.Greater(haul.cash, lastCash);
                    Assert.Greater(haul.goods, lastGoods);
                    Assert.Less(Burglaries.QuietTime(t), lastQuiet);
                    (lastCash, lastGoods, lastQuiet) = (haul.cash, haul.goods, Burglaries.QuietTime(t));
                }
            Assert.AreEqual(25, Burglaries.Cash(Toughness.Easy).low);
            Assert.AreEqual(60, Burglaries.Cash(Toughness.Tough).high);
            Assert.AreEqual(120, Burglaries.Goods(Toughness.Easy).low);
            Assert.AreEqual(350, Burglaries.Goods(Toughness.Tough).high);
        }

        [Test]
        public void TheSameHouseHasToWait()
        {
            Burglaries b = Heist();
            Assert.IsTrue(b.Enter(1, Toughness.Easy, all));
            Assert.IsFalse(b.Enter(2, Toughness.Easy, all), "in one house at a time");
            Assert.IsTrue(b.Grab(0));
            Assert.IsFalse(b.Grab(0), "nothing can be taken twice");
            Assert.AreEqual(Burglaries.Cooldown, b.Waits()[1], "loading the page again does not fill it up");
            b.Leave();
            Assert.IsFalse(b.Busy);
            Assert.IsFalse(b.IsOpen(1));
            Assert.IsFalse(b.Enter(1, Toughness.Easy, all));
            Assert.IsTrue(b.IsOpen(2), "other houses stay open");
            for (int i = 0; i < Burglaries.Cooldown - 5; i++) b.Tick(1f);
            Assert.IsFalse(b.IsOpen(1));
            for (int i = 0; i < 6; i++) b.Tick(1f);
            Assert.IsTrue(b.Enter(1, Toughness.Easy, all));
        }

        [Test]
        public void JustLookingAroundCostsNothing()
        {
            Burglaries b = Heist();
            int gaveUp = 0;
            b.GaveUp += () => gaveUp++;
            b.Enter(0, Toughness.Easy, all);
            Wait(b, 2f);
            b.Leave();
            Assert.AreEqual((1, 0), (gaveUp, b.HotGoods));
            Assert.IsTrue(b.IsOpen(0), "a quiet look can be done again");
        }

        [Test]
        public void StayingTooLongSetsOffTheAlarmOnce()
        {
            Burglaries b = Heist();
            int rang = 0;
            b.AlarmTripped += house => { rang++; Assert.AreEqual(2, house); };
            b.Enter(2, Toughness.Tough, all);
            Wait(b, Burglaries.QuietTime(Toughness.Tough) - 1f);
            Assert.AreEqual(0, rang);
            Assert.That(b.QuietLeft, Is.InRange(0.5f, 1.1f));
            Wait(b, 2f);
            Assert.AreEqual(1, rang);
            b.Grab(3);
            Assert.AreEqual(1, rang);
            b.Leave();
            Assert.IsFalse(b.IsOpen(2), "after an alarm this door stays shut for a while");
        }

        [Test]
        public void TheSafeIsWired()
        {
            Burglaries b = Heist();
            int rang = 0;
            Haul haul = default;
            b.AlarmTripped += _ => rang++;
            b.Done += h => haul = h;
            b.Enter(0, Toughness.Medium, all);
            b.Grab(1);
            Assert.AreEqual(0, rang);
            b.Grab(3);
            Assert.AreEqual((1, true, 0f), (rang, b.Alarmed, b.QuietLeft));
            b.Leave();
            Assert.IsTrue(haul.alarmed);
            Assert.AreEqual(90, haul.cash, "a safe is paid in cash");
        }

        [Test]
        public void WhatAnotherPlayerTookIsGone()
        {
            Burglaries b = Heist();
            b.Enter(0, Toughness.Medium, all);
            b.Gone(1);
            Assert.IsFalse(b.Grab(1));
            Assert.AreEqual(0, b.HotGoods);
            b.Shut(1, 300f);
            b.Shut(1, 20f);
            Assert.AreEqual((300f, 0f), (b.WaitFor(1), b.WaitFor(2)), "the longest wait counts");
            b.Shut(2, float.NaN);
            b.Shut(7, 50f);
            Assert.AreEqual(0f, b.WaitFor(2));
        }

        [Test]
        public void GoodsAreTakenOnce()
        {
            Burglaries b = Heist();
            b.Restore(200, new[] { 0f, 50f, 9999f });
            Assert.AreEqual(200, b.TakeGoods());
            Assert.AreEqual(0, b.TakeGoods());
            Assert.AreEqual(50f, b.WaitFor(1));
            Assert.AreEqual(Burglaries.Cooldown, b.WaitFor(2), "nonsense is cut to size");
        }

        // ---- Stars ----

        static void Pass(WantedLevel w, float seconds, bool seen = false, float speed = 0f)
        {
            for (float t = 0f; t < seconds; t += 0.1f) w.Tick(0.1f, seen, speed);
        }

        [Test]
        public void EveryOffenceHasItsStars()
        {
            foreach ((Offence what, int stars) in new[] { (Offence.HouseAlarm, 1), (Offence.BurglarySeen, 1), (Offence.Burglary, 1), (Offence.AlarmedBurglary, 2), (Offence.RammedCruiser, 2), (Offence.Evading, 2), (Offence.Jailbreak, 2) })
            {
                var w = new WantedLevel();
                w.Offend(what);
                Assert.AreEqual(stars, w.Stars, what.ToString());
                w.Offend(Offence.HouseAlarm);
                Assert.GreaterOrEqual(w.Stars, stars, "never down again by a smaller offence");
            }
        }

        [Test]
        public void ALongChaseWithMoreOffencesGivesThree()
        {
            var w = new WantedLevel();
            w.Offend(Offence.HouseAlarm);
            w.Offend(Offence.AlarmedBurglary);
            Pass(w, 11f, true, 15f);
            Assert.AreEqual(2, w.Stars);
            Pass(w, 5f, true, 15f); // now it is also evading
            Assert.AreEqual(3, w.Offences);
            Assert.AreEqual(2, w.Stars, "the chase was short");
            Pass(w, WantedLevel.LongChase, true, 15f);
            Assert.AreEqual(3, w.Stars);
        }

        [Test]
        public void AnythingMoreAfterAJailbreakGivesThree()
        {
            var w = new WantedLevel();
            w.Offend(Offence.Jailbreak);
            Assert.AreEqual(2, w.Stars);
            w.Offend(Offence.RammedCruiser);
            Assert.AreEqual(3, w.Stars);
        }

        [Test]
        public void DrivingAwayFromThePoliceIsAnOffence()
        {
            var w = new WantedLevel();
            int evaded = 0;
            w.Evaded += () => evaded++;
            w.Offend(Offence.HouseAlarm);
            Pass(w, 20f, true, 1f);
            Assert.AreEqual(1, w.Stars, "standing still is not evading");
            Pass(w, 13f, true, 12f);
            Assert.AreEqual(2, w.Stars);
            Assert.AreEqual(1, evaded);
        }

        [Test]
        public void OneCrashCountsOnce()
        {
            var w = new WantedLevel();
            Assert.IsTrue(w.Offend(Offence.RammedCruiser));
            Assert.IsFalse(w.Offend(Offence.RammedCruiser));
            Pass(w, 3.5f);
            Assert.IsTrue(w.Offend(Offence.RammedCruiser));
        }

        [Test]
        public void StarsOnlyCoolDownOutOfSight()
        {
            var w = new WantedLevel();
            w.Offend(Offence.AlarmedBurglary);
            Pass(w, 60f, true);
            Assert.AreEqual(2, w.Stars);
            Assert.IsTrue(w.Seen);
            Pass(w, 12f);
            Assert.IsFalse(w.Seen);
            Assert.That(w.Cooling, Is.InRange(0.5f, 0.95f));
            w.Tick(0.1f, true, 0f); // seen again: all over
            Assert.AreEqual(0f, w.Cooling);
            Pass(w, 12f);
            Assert.AreEqual(2, w.Stars);
            Pass(w, 5f);
            Assert.AreEqual(1, w.Stars);
            Pass(w, WantedLevel.CoolTime + 1f);
            Assert.AreEqual(0, w.Stars);
            Assert.AreEqual(0, w.Offences);
        }

        [Test]
        public void AMonitorKeepsTwoStars()
        {
            var w = new WantedLevel();
            w.KeepAtLeast(2);
            Assert.AreEqual(2, w.Stars);
            Pass(w, 200f);
            Assert.AreEqual(2, w.Stars);
            w.KeepAtLeast(0);
            Pass(w, 40f);
            Assert.AreEqual(0, w.Stars);
        }

        [Test]
        public void StandingStillBesideACruiserIsAnArrest()
        {
            var a = new ArrestClock();
            bool Run(float seconds, float gap, float speed, bool foot)
            {
                for (float t = 0f; t < seconds; t += 0.05f) if (a.Tick(0.05f, gap, speed, foot)) return true;
                return false;
            }
            Assert.IsFalse(Run(20f, 5f, 8f, false), "driving");
            Assert.IsFalse(Run(20f, 15f, 0f, false), "too far");
            Assert.IsFalse(Run(2.5f, 5f, 0f, false));
            Run(4f, 5f, 8f, false);
            Assert.AreEqual(0f, a.Progress, "drove off in time");
            Assert.IsTrue(Run(3.2f, 5f, 0f, false));
            Assert.IsFalse(Run(20f, 4f, 0f, true), "on foot it takes an officer within reach");
            Assert.IsTrue(Run(2f, 2f, 6f, true), "running does not help with an officer right behind");
        }

        // ---- Jail ----

        [Test]
        public void TimeAndBailGrowWithTheStars()
        {
            foreach ((int stars, float time, int bail) in new[] { (1, 60f, 75), (2, 90f, 125), (3, 120f, 175) })
            {
                var s = new JailSentence();
                int served = 0;
                s.Served += () => served++;
                s.Book(stars);
                Assert.AreEqual((time, bail, Custody.Jailed), (s.Left, s.Bail, s.State));
                s.Tick(time - 1f);
                Assert.AreEqual(Custody.Jailed, s.State);
                s.Tick(1.1f);
                Assert.AreEqual((Custody.Free, 1), (s.State, served));
            }
        }

        [Test]
        public void TheMonitorGivesAHeadStartThenPingsEvery22Seconds()
        {
            var s = new JailSentence();
            var pings = new List<float>();
            bool? cut = null;
            float now = 0f;
            s.Pinged += () => pings.Add(now);
            s.MonitorGone += c => cut = c;
            s.Book(1);
            s.Tick(10f);
            s.BreakOut();
            Assert.AreEqual(Custody.OnTheRun, s.State);
            Assert.IsTrue(s.FreshBreakout);
            Assert.IsEmpty(pings, "nobody knows yet");
            Assert.That(JailSentence.HeadStart, Is.InRange(15f, 20f));
            for (; now < 299f; now += 0.1f) s.Tick(0.1f);
            Assert.AreEqual(Custody.OnTheRun, s.State);
            Assert.AreEqual(50f, s.Left, 0.01f, "the time in jail waits");
            for (int i = 1; i < pings.Count; i++) Assert.AreEqual(22f, pings[i] - pings[i - 1], 0.25f);
            Assert.AreEqual(18f, pings[0], 0.25f, "the head start");
            Assert.IsFalse(s.FreshBreakout);
            Assert.AreEqual(13, pings.Count);
            for (; now < 302f; now += 0.1f) s.Tick(0.1f);
            Assert.AreEqual((Custody.Free, false), (s.State, cut.Value));
        }

        [Test]
        public void CuttingItOffMakesOneLastCall()
        {
            var s = new JailSentence();
            int pings = 0;
            bool? cut = null;
            s.Pinged += () => pings++;
            s.MonitorGone += c => cut = c;
            Assert.IsFalse(s.CutOff(), "nothing to cut");
            s.Book(2);
            s.BreakOut();
            Assert.IsTrue(s.CutOff());
            Assert.IsFalse(s.CutOff());
            Assert.AreEqual(1, pings);
            s.Tick(14f);
            Assert.AreEqual(Custody.OnTheRun, s.State);
            s.Tick(1.5f);
            Assert.AreEqual((Custody.Free, true, 1), (s.State, cut.Value, pings));
            Assert.Greater(JailSentence.CutPrice, JailSentence.BailFor(3), "dearer than any first bail");
        }

        [Test]
        public void CaughtWithTheMonitorDoublesEverything()
        {
            var s = new JailSentence();
            s.Book(3);
            s.Tick(20f);
            s.BreakOut();
            s.Tick(30f);
            s.Book(2);
            Assert.AreEqual((Custody.Jailed, 200f, 350), (s.State, s.Left, s.Bail));
            for (int i = 0; i < 10; i++) { s.BreakOut(); s.Book(3); }
            Assert.AreEqual((JailSentence.Longest, JailSentence.HighestBail), (s.Left, s.Bail), "never without an end");
        }

        [Test]
        public void ReloadingKeepsTheHeadStartAndNoMore()
        {
            var s = new JailSentence();
            s.Book(1);
            s.BreakOut();
            s.Tick(5f);
            var record = new CrimeRecord();
            s.Save(record);
            var again = new JailSentence();
            int pings = 0;
            again.Pinged += () => pings++;
            again.Restore(LocalCrimeStore.Read(JsonUtility.ToJson(record)));
            Assert.IsTrue(again.FreshBreakout);
            again.Tick(12.5f);
            Assert.AreEqual(0, pings);
            again.Tick(1f);
            Assert.AreEqual((1, true), (pings, again.Alerted));
            again.Save(record);
            var third = new JailSentence();
            third.Restore(LocalCrimeStore.Read(JsonUtility.ToJson(record)));
            Assert.IsFalse(third.FreshBreakout, "a second head start for reloading");
        }

        [Test]
        public void TroubleIsSavedAndNonsenseIsNot()
        {
            const string key = "LilYpsi.Test.Crime";
            try
            {
                var s = new JailSentence();
                s.Book(2);
                s.BreakOut();
                s.Tick(40f);
                var record = new CrimeRecord { stars = 2, hotGoods = 240, waits = new[] { 3f, 0f } };
                s.Save(record);
                new LocalCrimeStore(key).Save(record);
                CrimeRecord back = new LocalCrimeStore(key).Load();
                var again = new JailSentence();
                again.Restore(back);
                Assert.AreEqual((Custody.OnTheRun, 90f, 125, 260f), (again.State, again.Left, again.Bail, again.Battery));
                Assert.AreEqual((2, 240, 3f), (back.stars, back.hotGoods, back.waits[0]));
            }
            finally { PlayerPrefs.DeleteKey(key); }
            Assert.AreEqual(0, LocalCrimeStore.Read("{broken").stars);
            Assert.AreEqual(0, LocalCrimeStore.Read("").custody);
            CrimeRecord odd = LocalCrimeStore.Read("{\"stars\":99,\"custody\":1,\"left\":1e9,\"bail\":-5}");
            Assert.AreEqual((3, JailSentence.Longest, 75), (odd.stars, odd.left, odd.bail));
        }
    }
}
