using System.Collections.Generic;
using LilYpsi.Crime;
using LilYpsi.Zones;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>The rules of the red zones, without the city.</summary>
    public class ZoneRulesTests
    {
        static RedZones Map()
        {
            var map = ScriptableObject.CreateInstance<RedZones>();
            Vector2[] Square(float x) => new Vector2[] { new(x, 0f), new(x, 100f), new(x + 100f, 100f), new(x + 100f, 0f) };
            map.zones = new[] { new RedZones.Zone { edge = Square(0f), crew = new Vector3[4], pay = 500 }, new RedZones.Zone { edge = Square(300f), crew = new Vector3[3], pay = 400 } };
            return map;
        }

        [Test]
        public void TheLineCountsOnTheWayInAndAFewMetresPastItOnTheWayOut()
        {
            var watch = new ZoneWatch(Map());
            var heard = new List<string>();
            watch.Entered += z => heard.Add("in " + z);
            watch.Left += z => heard.Add("out " + z);
            watch.Look(new(-1f, 50f));
            Assert.AreEqual(-1, watch.Now);
            // Back and forth over the line.
            for (int i = 0; i < 5; i++) { watch.Look(new(1f, 50f)); watch.Look(new(-ZoneWatch.OutAfter + 1f, 50f)); }
            CollectionAssert.AreEqual(new[] { "in 0" }, heard, "once");
            watch.Look(new(-ZoneWatch.OutAfter - 1f, 50f));
            CollectionAssert.AreEqual(new[] { "in 0", "out 0" }, heard);
            watch.Look(new(50f, 50f));
            watch.Look(new(350f, 50f)); // a jump across the map
            CollectionAssert.AreEqual(new[] { "in 0", "out 0", "in 0", "out 0", "in 1" }, heard);
            Assert.AreEqual(1, watch.Now);
        }

        [Test]
        public void TheCrateOpensWhenTheWholeCrewIsDownAndOnlyOnce()
        {
            var board = new ZoneBoard(Map());
            int back = -1;
            board.Back += z => back = z;
            Assert.IsFalse(board.Take(1), "they still watch it");
            Assert.IsTrue(board.Beat(1, 0) && board.Beat(1, 2));
            Assert.IsFalse(board.Beat(1, 0) || board.Beat(1, 3) || board.Beat(1, -1), "down already, or nobody");
            Assert.AreEqual((1, false), (board[1].Standing, board[1].CrateOpen));
            board.Beat(1, 1);
            Assert.IsTrue(board[1].CrateOpen && board.Take(1));
            Assert.IsFalse(board.Take(1), "empty");
            Assert.AreEqual(4, board[0].Standing, "the other zone is its own");
            board.Tick(ZoneBoard.QuietFor - 1f);
            Assert.AreEqual(-1, back);
            board.Tick(1.1f);
            Assert.AreEqual((1, 3, false), (back, board[1].Standing, board[1].taken));
        }

        [Test]
        public void TheRelayIsAlwaysRight()
        {
            var board = new ZoneBoard(Map());
            board.Hear(0, 255, true, 100f, 7);
            Assert.AreEqual((15, true, 7), (board[0].beaten, board[0].taken, board[0].owner));
            board.Hear(0, 0, false, 0f, 3);
            Assert.AreEqual((4, false, 3, 0f), (board[0].Standing, board[0].taken, board[0].owner, board[0].wait));
        }

        [Test]
        public void CarriedMoneyIsPaidOrLostOnce()
        {
            var risk = new RiskMoney();
            risk.Add(60);
            risk.Add(-20);
            risk.Add(450);
            Assert.AreEqual((510, 510, 0, 0), (risk.Carried, risk.TakeAll(), risk.TakeAll(), risk.Carried));
        }

        [Test]
        public void ShotsBringFewerPoliceThereAndTheStashBringsMore()
        {
            var level = new WantedLevel();
            level.Offend(Offence.RedZoneShots);
            Assert.AreEqual(1, level.Stars);
            level = new WantedLevel();
            level.Offend(Offence.RedZoneStash);
            Assert.AreEqual(2, level.Stars);
        }

        [Test]
        public void ACrewGoesOverTheLineAndNonsenseDoesNot()
        {
            var crew = new List<CrewState>
            {
                new() { number = 0, flags = CrewState.Flag.Armed, at = new Vector3(2081.25f, 14f, 2417.5f), yaw = 270f, aim = 0.5f, aimAt = new Vector3(2090f, 15f, 2420f) },
                new() { number = 3, flags = CrewState.Flag.Fighting | CrewState.Flag.InAir, at = Vector3.one, yaw = 90f, speed = 5.25f },
            };
            string text = CrewState.Encode(12.5, 2, crew).Insert(2, "3|");
            var back = new List<CrewState>();
            Assert.IsTrue(CrewState.TryDecode(text, out int id, out double time, out int zone, back));
            Assert.AreEqual((3, 12.5, 2, 2), (id, time, zone, back.Count));
            Assert.AreEqual((crew[0].flags, crew[0].at, -90f, 0.5f, crew[0].aimAt), (back[0].flags, back[0].at, back[0].yaw, back[0].aim, back[0].aimAt));
            Assert.AreEqual((3, crew[1].flags, 5.25f), (back[1].number, back[1].flags, back[1].speed));
            foreach (string bad in new[] { null, "", "z|", "z|3|1000", "z|x|1000|1", text + "|1", text.Replace("2081.25", "NaN"), text.Replace("2081.25", "1e9") }) Assert.IsFalse(CrewState.TryDecode(bad, out _, out _, out _, back), bad);
        }
    }
}
