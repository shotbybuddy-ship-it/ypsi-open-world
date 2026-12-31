using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.MapData;
using LilYpsi.Vehicles;
using LilYpsi.Wayfinding;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>Checks the pathfinder on a small made-up town, and the numbers of touch steering. No game needed.</summary>
    public class NavigationTests
    {
        // Five by five streets, 100 m apart. Avenues go north: "Ave 0" is x = 0. Streets go east: "St 0" is y = 0.
        static CityMap Town(System.Action<CityMap.Road> change = null, System.Func<CityMap.Road, bool> keep = null)
        {
            const int n = 5;
            var roads = new List<CityMap.Road>();
            var spots = Enumerable.Range(0, n * n).Select(i => new Vector2(i % n, i / n) * 100f).ToArray();
            for (int i = 0; i < n * n; i++)
            {
                if (i % n < n - 1) Add(i, i + 1, n + i / n);
                if (i / n < n - 1) Add(i, i + n, i % n);
            }
            var map = new CityMap { streets = Enumerable.Range(0, n).Select(i => "Ave " + i).Concat(Enumerable.Range(0, n).Select(i => "St " + i)).ToArray(), junctions = spots, roads = roads.ToArray(), bounds = new Rect(0f, 0f, 400f, 400f), water = new byte[0] };
            return CityMap.Read(map.ToBytes()); // the same way the game gets it

            void Add(int a, int b, int street)
            {
                var road = new CityMap.Road { from = a, to = b, street = street, width = 8f, points = new[] { spots[a], (spots[a] + spots[b]) / 2f, spots[b] } };
                change?.Invoke(road);
                if (keep == null || keep(road)) roads.Add(road);
            }
        }

        [Test]
        public void TheShortestWayWithTheRightTurns()
        {
            var graph = new RoadGraph(Town());
            Route way = graph.Find(new Vector2(3f, 50f), new Vector2(250f, 297f));
            Assert.AreEqual(500f, way.Length, 0.5f);
            Assert.AreEqual(new Vector2(0f, 50f), way.points[0]);
            Assert.AreEqual(new Vector2(250f, 300f), way.points[^1]);
            Turn[] turns = way.turns.ToArray();
            Assert.AreEqual(2, turns.Length, "it should turn only once");
            Assert.AreEqual((TurnKind.Right, "St 3"), (turns[0].kind, turns[0].onto));
            Assert.AreEqual(250f, turns[0].at, 0.5f);
            Assert.AreEqual(TurnKind.Arrive, turns[1].kind);
            Assert.AreEqual(TurnKind.Left, graph.Find(new Vector2(400f, 50f), new Vector2(150f, 300f)).turns[0].kind);

            // A closed road: around it.
            var closed = new RoadGraph(Town(null, r => !(r.street == 0 && r.from == 5)));
            Route around = closed.Find(new Vector2(0f, 50f), new Vector2(0f, 250f));
            Assert.AreEqual(400f, around.Length, 0.5f);
        }

        [Test]
        public void StaysOnTheRoadItIsOn()
        {
            Route way = new RoadGraph(Town()).Find(new Vector2(120f, 200f), new Vector2(180f, 200f));
            Assert.AreEqual(60f, way.Length, 0.5f);
            Assert.AreEqual(1, way.turns.Count);
        }

        [Test]
        public void OneWayRoadsAndTurningAround()
        {
            // St 0 only goes west.
            var graph = new RoadGraph(Town(r => { if (r.street == 5) { r.oneWay = true; (r.from, r.to) = (r.to, r.from); System.Array.Reverse(r.points); } }));
            Assert.AreEqual(200f, graph.Find(new Vector2(250f, 0f), new Vector2(50f, 0f)).Length, 0.5f);
            // On to Ave 0, up, along St 1, down Ave 3 and back west to the goal.
            Assert.AreEqual(600f, graph.Find(new Vector2(50f, 0f), new Vector2(250f, 0f)).Length, 0.5f, "went the wrong way down a one-way street");
            foreach ((int road, bool forward) in graph.Find(new Vector2(0f, 50f), new Vector2(400f, 50f)).roads) Assert.IsTrue(forward || !graph.Map.roads[road].oneWay);

            // Driving north, the goal is a bit behind: around the block or a U-turn, but it says so.
            var plain = new RoadGraph(Town());
            Route back = plain.Find(new Vector2(200f, 180f), new Vector2(200f, 110f), Vector2.up);
            Route still = plain.Find(new Vector2(200f, 180f), new Vector2(200f, 110f));
            Assert.AreEqual(70f, still.Length, 0.5f);
            Assert.GreaterOrEqual(back.Length, 70f);
            Route far = plain.Find(new Vector2(200f, 150f), new Vector2(100f, 100f), Vector2.up);
            Assert.AreEqual(new Vector2(200f, 200f), far.points[far.points.FindIndex(p => Mathf.Abs(p.y - 150f) > 1f)], "it should go on the way the car points");
        }

        [Test]
        public void FollowsTheDriverAlongTheLine()
        {
            Route way = new RoadGraph(Town()).Find(Vector2.zero, new Vector2(400f, 200f));
            (float at, float away) = way.Closest(way.PointAt(230f) + Vector2.one * 0.5f);
            Assert.AreEqual(230f, at, 1f);
            Assert.Less(away, 1f);
            Assert.AreEqual(way.turns[0].kind, way.NextTurn(0f).kind);
            Assert.AreEqual(TurnKind.Arrive, way.NextTurn(way.Length - 1f).kind);
        }

        [Test]
        public void DistancesAreInFeetAndMiles()
        {
            Assert.AreEqual("300 ft", Gps.Words(91.5f));
            Assert.AreEqual("50 ft", Gps.Words(15f));
            Assert.AreEqual("1.2 mi", Gps.Words(1931f));
            Assert.AreEqual("Turn right in 300 ft", Gps.Words(new Turn { kind = TurnKind.Right }, 91.5f));
            Assert.AreEqual("Turn left now", Gps.Words(new Turn { kind = TurnKind.Left }, 4f));
        }

        // ---- Touch steering ----

        const float Frame = 1f / 60f;
        const float Grip = 1.65f * 9.81f; // like the car
        static float FullAngle(float speed) => Mathf.Min(40f, Mathf.Atan(Grip * Mathf.Lerp(0.94f, 0.62f, Mathf.InverseLerp(16f, 30f, speed)) * 2.7f / Mathf.Max(speed * speed, 0.01f)) * Mathf.Rad2Deg);

        static float Hold(TouchSteering wheel, float want, float speed, float seconds, SteeringStyle style = SteeringStyle.Buttons, float sensitivity = 1f)
        {
            for (float t = 0f; t < seconds - 0.001f; t += Frame) wheel.Step(want, speed, FullAngle(speed), Frame, style, sensitivity);
            return wheel.Value;
        }

        [Test]
        public void APadSteersFurtherTheLongerItIsHeld()
        {
            var wheel = new TouchSteering();
            float first = Hold(wheel, 1f, 0f, Frame), tenth = Hold(wheel, 1f, 0f, 0.1f), later = Hold(wheel, 1f, 0f, 0.15f), full = Hold(wheel, 1f, 0f, 0.5f);
            Assert.Less(first, 0.06f, "full lock at once");
            Assert.That(tenth, Is.InRange(0.15f, 0.4f));
            Assert.Greater(later, tenth);
            Assert.AreEqual(1f, full, 0.001f);
            Assert.AreEqual(0f, Hold(wheel, 0f, 0f, 0.2f), 0.001f, "slow to centre");
            Hold(wheel, 1f, 0f, 1f);
            Assert.Less(Hold(wheel, -1f, 0f, 0.3f), 0f, "slow to change sides");
            Assert.AreEqual(-1f, Hold(wheel, -1f, 0f, 1f), 0.001f);
        }

        [Test]
        public void SteeringIsGentlerAtSpeedAndNeverBeyondTheGrip()
        {
            float before = 41f;
            foreach (float speed in new[] { 0f, 8f, 12f, 16f, 20f, 25f, 30f })
            {
                float most = Hold(new TouchSteering(), 1f, speed, 2f) * FullAngle(speed); // degrees
                Assert.Less(most, before, $"not gentler at {speed}");
                before = most;
                foreach (float sensitivity in new[] { 0.5f, 1f, 1.5f })
                {
                    float angle = TouchSteering.Most(speed, FullAngle(speed), sensitivity) * FullAngle(speed) * Mathf.Deg2Rad;
                    Assert.Less(speed * speed * Mathf.Tan(angle) / 2.7f, Grip * 0.9f, $"too sharp for the tyres at {speed}");
                }
            }
            Assert.Greater(before, 0.8f, "no steering left at full speed");
            Assert.Greater(TouchSteering.Most(15f, FullAngle(15f), 1.5f), TouchSteering.Most(15f, FullAngle(15f), 0.5f) * 2f);
        }

        [Test]
        public void TheHandbrakeGivesAThumbAllTheSteering()
        {
            var wheel = new TouchSteering();
            float gentle = Hold(wheel, 1f, 20f, 1f);
            Assert.Less(gentle, 0.95f);
            Assert.AreEqual(1f, wheel.Step(1f, 20f, FullAngle(20f), Frame, SteeringStyle.Buttons, 0.5f, true), 0.001f);
            Assert.AreEqual(gentle, wheel.Step(1f, 20f, FullAngle(20f), Frame, SteeringStyle.Buttons, 1f), 0.001f);
        }

        [Test]
        public void SmallPushesOfTheStickSteerALittle()
        {
            Assert.That(Hold(new TouchSteering(), 0.3f, 0f, 1f, SteeringStyle.Thumbstick), Is.InRange(0.08f, 0.2f));
            Assert.AreEqual(1f, Hold(new TouchSteering(), 1f, 0f, 1f, SteeringStyle.Thumbstick), 0.001f);
            Assert.AreEqual(-Hold(new TouchSteering(), 0.5f, 5f, 1f, SteeringStyle.Thumbstick), Hold(new TouchSteering(), -0.5f, 5f, 1f, SteeringStyle.Thumbstick), 0.001f);
        }
    }
}
