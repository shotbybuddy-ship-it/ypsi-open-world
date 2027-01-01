using System.Collections;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Travel;
using LilYpsi.UI;
using LilYpsi.Wayfinding;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Common to the tests of crime in the real map.</summary>
    public abstract class CrimeTest : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override IWalletStore Savings => new MemoryWalletStore(1000);
        protected static T The<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        protected static CrimeManager Crime => The<CrimeManager>();
        protected static WantedManager Wanted => The<WantedManager>();
        protected static PoliceDispatch Radio => The<PoliceDispatch>();
        protected static JailManager Jail => The<JailManager>();
        protected static CrimeHud Hud => The<CrimeHud>();
        protected static GetInAndOut Player => The<GetInAndOut>();
        protected static Wallet Wallet => The<Wallet>();

        protected IEnumerator Tap(Key key)
        {
            yield return Hold(0.1f, key);
            yield return Hold(0.15f);
        }

        protected IEnumerator Until(System.Func<bool> done, float most, string what)
        {
            float end = Time.time + most;
            while (!done() && Time.time < end) yield return null;
            Assert.IsTrue(done(), what);
        }

        /// <summary>On foot somewhere, with the car on the closest road.</summary>
        protected IEnumerator StandAt(Vector3 feet, float facing = 0f)
        {
            RoadGraph roads = The<Gps>().Roads;
            RoadGraph.OnRoad on = roads.Snap(Gps.Flat(feet));
            Vector2 way = roads.WayOf(on);
            Player.WalkFrom(feet + Vector3.up * 0.05f, facing);
            streamer.JumpOnFoot(new MapManifest.Spot { x = on.spot.x, y = feet.y + 1f, z = on.spot.y, facing = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg }, feet + Vector3.up * 0.05f, facing);
            yield return MapToLoad();
            yield return new WaitForSeconds(0.4f);
        }

        protected static HouseVisits Visits => Crime.Visits;

        /// <summary>From the porch through the front door, with the real key.</summary>
        protected IEnumerator GoIn(int house)
        {
            yield return StandAt(Crime.City.houses[house].door);
            yield return Tap(Key.E);
            yield return Until(() => Visits.Inside && !Visits.Fading, 3f, "never got in");
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>In front of something in the room.</summary>
        protected IEnumerator StandBy(int loot, float yaw = 0f)
        {
            Player.WalkFrom(Visits.Room.transform.TransformPoint(Visits.Room.loot[loot].at) + Vector3.up * 0.05f, yaw);
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(loot, Visits.AtLoot, "cannot reach it");
        }

        protected IEnumerator Grab(int loot)
        {
            yield return StandBy(loot);
            yield return Tap(Key.E);
            Assert.IsTrue(Crime.Heist[loot].taken, "did not take it");
        }

        protected IEnumerator GoOut()
        {
            Player.WalkFrom(Visits.Room.transform.TransformPoint(new Vector3(0f, 0.05f, 0.7f)), 180f);
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(("Exit", "E  Exit house"), (Player.UseWord, Player.Nearby.words));
            yield return Tap(Key.E);
            yield return Until(() => !Visits.Inside, 3f, "never got out");
        }

        /// <summary>In the car, standing on a road.</summary>
        protected IEnumerator ParkAt(Vector3 road, Vector2 way)
        {
            streamer.Jump(new MapManifest.Spot { x = road.x, y = road.y, z = road.z, facing = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg });
            yield return MapToLoad();
            yield return new WaitForSeconds(0.6f);
        }

        protected IEnumerator GoToJail(int stars)
        {
            Jail.Arrest(stars);
            yield return Until(() => !Jail.Arriving, 6f, "never got to jail");
            yield return MapToLoad();
            yield return new WaitForSeconds(0.4f);
        }
    }

    /// <summary>Robbing, selling, jail, bail and the monitor, without police cars in the way.</summary>
    public class YpsiCrimeTests : CrimeTest
    {
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheSpotsMakeSense()
        {
            CrimeSpots city = Crime.City;
            Assert.GreaterOrEqual(city.houses.Length, 30);
            Assert.AreEqual((2, 2), (city.fences.Length, city.cutOffs.Length));
            Assert.GreaterOrEqual(city.houses.Select(h => h.area).Distinct().Count(), 10);
            CollectionAssert.AreEquivalent(new[] { Toughness.Easy, Toughness.Medium, Toughness.Tough }, city.houses.Select(h => h.toughness).Distinct());
            for (int i = 0; i < city.houses.Length; i++)
                for (int j = 0; j < i; j++) Assert.Greater(Vector3.Distance(city.houses[i].door, city.houses[j].door), 100f);
            RoadGraph roads = The<Gps>().Roads;
            foreach (Vector3 at in city.houses.Select(h => h.door).Concat(city.fences.Concat(city.cutOffs).Select(s => s.road)).Append(city.jail.car))
            {
                Assert.Less(roads.Snap(Gps.Flat(at)).away, 40f, "no road close to " + at);
                Assert.IsNotNull(roads.Find(Gps.Flat(city.jail.car), Gps.Flat(at)), "no way to " + at);
            }
            RoadGraph.OnRoad huron = roads.Snap(Gps.Flat(city.jail.car));
            Assert.AreEqual("Huron St", roads.Map.streets[roads.Map.roads[huron.road].street]);
            Assert.Less(city.jail.middle.z, -560f, "south of Michigan Ave");
            CityMap.Place police = roads.Map.places.Single(p => p.kind == CityMap.PlaceKind.Police);
            Assert.Less(Vector2.Distance(police.at, Gps.Flat(city.jail.middle)), 1f, "the shield is on the yard");
            // Standing room at a few doors.
            foreach (int i in new[] { 0, 13, 25 })
            {
                yield return StandAt(city.houses[i].door);
                Assert.AreEqual(i, Crime.AtDoor, $"cannot stand at house {i} in {city.houses[i].area}, {Player.Current.position} wanted {city.houses[i].door}");
                Photo("crime_house" + i);
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator GoInTakeThingsGoOutAndSell()
        {
            DispatchCall? call = null;
            Radio.Called += c => call = c;
            YberJobs yber = The<YberJobs>();
            yield return Tap(Key.Y);
            Assert.IsTrue(yber.Shift.OnDuty);
            Crime.Heist.Dice = () => 0.99f;
            Vector3 door = Crime.City.houses[0].door;
            yield return StandAt(door);
            StringAssert.Contains("E  Enter house", Player.Nearby.words);
            Assert.AreEqual("Enter", Player.UseWord);
            yield return GoIn(0);
            Assert.IsFalse(yber.Shift.OnDuty, "a burglar is off duty");
            Assert.Less(Player.Current.position.y, door.y - HouseVisits.Depth + 1f, "down in the room");
            Assert.Less(Vector3.Distance(Player.Outside, door), 0.01f, "for the city it is the porch");
            StringAssert.Contains("Alarm in", Hud.House);
            yield return StandBy(0);
            Assert.AreEqual(("Grab", "E  Grab cash"), (Player.UseWord, Player.Nearby.words));
            PhotoOfScreen("crime_grab");
            foreach ((int w, int h) in new[] { (1024, 768), (1280, 720), (1280, 800), (1920, 1080) })
                InWindow(w, h, () =>
                {
                    Rect Place(string name)
                    {
                        var corners = new Vector3[4];
                        Object.FindObjectsByType<RectTransform>().First(r => r.name == name && r.gameObject.activeInHierarchy).GetWorldCorners(corners);
                        Vector2 low = Camera.main.WorldToViewportPoint(corners[0]), high = Camera.main.WorldToViewportPoint(corners[2]);
                        return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                    }
                    foreach (string other in new[] { "Gear", "Yber duty", "Cash", "Clock", "Health", "Minimap" })
                        Assert.IsFalse(Place("House clock").Overlaps(Place(other)), $"{other} covers the house clock at {w} x {h}");
                    Photo($"house_clock_{w}", null, w, h);
                });
            yield return Grab(0);
            Assert.IsFalse(Visits.Room.loot[0].thing.activeSelf, "the cash is gone from the table");
            Assert.AreEqual(1036, Wallet.Cash);
            yield return Grab(1);
            yield return Grab(2);
            Assert.AreEqual(180, Crime.HotGoods);
            Assert.AreEqual(0, Wanted.Stars, "nobody heard a thing yet");
            yield return GoOut();
            Assert.Less(Vector3.Distance(Player.Current.position, door), 0.6f, "back on the same porch");
            Assert.IsFalse(Crime.Heist.Busy);
            Assert.IsNull(Visits.Room);
            // No alarm, and still the police hear of it, with the exact door.
            Assert.AreEqual(1, Wanted.Stars, "a quiet robbery is reported too");
            Assert.AreEqual((CallKind.Burglary, 1), (call.Value.kind, call.Value.stars));
            Assert.Less(Vector3.Distance(call.Value.where, door), 0.1f);
            Assert.Less(Vector3.Distance(Radio.Scene.Value, door), 0.1f);
            yield return new WaitForSeconds(0.6f);
            PhotoOfScreen("crime_porch");
            StringAssert.Contains("YPD IS ON THE WAY", Hud.Banner);
            StringAssert.Contains("180", Hud.Goods);
            StringAssert.Contains("just robbed", Player.Nearby.words);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(Visits.Inside, "the same door again");

            // The button with the goods shows the way to a fence.
            Hud.GoodsButton.onClick.Invoke();
            Gps gps = The<Gps>();
            Assert.IsTrue(Crime.City.fences.Any(f => Vector2.Distance(Gps.Flat(f.road), gps.Waypoint.Value) < 1f));
            CrimeSpots.Stop fence = Crime.City.fences[0];
            Player.GetIn();
            yield return ParkAt(fence.road, new Vector2(Mathf.Sin((fence.facing - 90f) * Mathf.Deg2Rad), Mathf.Cos((fence.facing - 90f) * Mathf.Deg2Rad)));
            Assert.AreEqual(0, Crime.AtFence);
            PhotoOfScreen("crime_fence");
            Assert.AreEqual("Sell", Player.UseWord);
            yield return Tap(Key.E);
            Assert.AreEqual((0, 1216), (Crime.HotGoods, Wallet.Cash));
        }

        /// <summary>All three houses: solid, lit, and everything in them can be walked to.</summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheRoomsAreSolidAndEverythingCanBeReached([Values(0, 1, 2)] int house)
        {
            Crime.Heist.Dice = () => 0.5f;
            yield return GoIn(house);
            HouseInside room = Visits.Room;
            Assert.That(room.loot.Length, Is.InRange(3, Burglaries.MostLoot));
            Assert.AreEqual(1, room.loot.Count(l => l.kind == LootKind.Safe));
            // Spread over the floor from the front door in small steps, as wide as a person.
            const float step = 0.15f;
            bool Free(Vector2Int c)
            {
                Vector3 at = room.transform.TransformPoint(new Vector3(c.x * step, 0f, c.y * step));
                return !Physics.CheckCapsule(at + Vector3.up * 0.45f, at + Vector3.up * 1.5f, 0.3f, 1 << ChunkStreamer.Layer, QueryTriggerInteraction.Ignore);
            }
            var start = new Vector2Int(0, Mathf.RoundToInt(room.start.z / step));
            var seen = new System.Collections.Generic.HashSet<Vector2Int> { start };
            var next = new System.Collections.Generic.Queue<Vector2Int>(seen);
            while (next.Count > 0)
            {
                Vector2Int c = next.Dequeue();
                Assert.IsTrue(room.Holds(room.transform.TransformPoint(new Vector3(c.x * step, 0f, c.y * step))), "a hole in the wall at " + (Vector2)c * step);
                foreach (Vector2Int d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    if (!seen.Contains(c + d) && Free(c + d)) { seen.Add(c + d); next.Enqueue(c + d); }
            }
            float Closest(Vector3 to) => seen.Min(c => Vector2.Distance((Vector2)c * step, new Vector2(to.x, to.z)));
            Assert.Less(Closest(new Vector3(0f, 0f, 0.6f)), 0.25f, "the way out");
            foreach (HouseInside.Spot l in room.loot) Assert.Less(Closest(l.at), 0.25f, l.thing.name + " cannot be reached");
            PhotoOfScreen($"house{house}_in");
            for (int i = 0; i < room.loot.Length; i++)
            {
                Vector3 to = room.loot[i].thing.transform.localPosition - room.loot[i].at;
                yield return StandBy(i, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                yield return new WaitForSeconds(0.4f);
                PhotoOfScreen($"house{house}_loot{i}");
            }
            // Real steps against the back wall and the front wall.
            foreach (float yaw in new[] { 180f, 0f, 90f })
            {
                Player.WalkFrom(room.transform.TransformPoint(room.start), yaw);
                The<FollowCamera>().SnapBehind();
                yield return Hold(2.5f, Key.W);
                Press();
                Assert.IsTrue(room.Holds(Player.Current.position) && Visits.Inside, "walked through a wall");
                Assert.That(room.transform.InverseTransformPoint(Player.Current.position).y, Is.InRange(-0.1f, 0.2f), "feet on the floor");
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AnAlarmCallsThePoliceToThePorch()
        {
            DispatchCall? call = null;
            Radio.Called += c => call = c;
            Crime.Heist.Dice = () => 0f;
            int house = System.Array.FindIndex(Crime.City.houses, h => h.toughness == Toughness.Medium);
            Vector3 door = Crime.City.houses[house].door;
            yield return GoIn(house);
            int safe = System.Array.FindIndex(Visits.Room.loot, l => l.kind == LootKind.Safe), jewelry = System.Array.FindIndex(Visits.Room.loot, l => l.kind == LootKind.Jewelry);
            yield return Grab(jewelry);
            Assert.IsNull(call);
            yield return StandBy(safe);
            StringAssert.Contains("safe", Player.Nearby.words);
            yield return Tap(Key.E);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, Wanted.Stars);
            Assert.AreEqual((CallKind.HouseAlarm, 1), (call.Value.kind, call.Value.stars));
            Assert.Less(Vector3.Distance(call.Value.where, door), 0.1f, "the porch, not the room");
            Assert.Less(Vector3.Distance(Radio.Scene.Value, door), 0.1f);
            Assert.Less(Vector3.Distance(Radio.StakeOut.Value, door), 0.1f);
            Assert.Less(Vector3.Distance(Radio.LastKnown.Value, door), 1f);
            Assert.IsTrue(Crime.AlarmRinging);
            StringAssert.Contains("ALARM", Hud.Banner);
            StringAssert.Contains("ALARM", Hud.House);
            Assert.IsTrue(Hud.StarsShown);
            PhotoOfScreen("crime_alarm");
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(1, Wanted.Stars, "nothing cools down in there");
            Assert.IsFalse(Player.MayStartOver);
            yield return GoOut();
            Assert.AreEqual(2, Wanted.Stars, "got away with things and the alarm on");
            Assert.Less(Vector3.Distance(Player.Current.position, door), 0.6f);
            Assert.Greater(Crime.HotGoods, 0);
            yield return Until(() => !Visits.Fading, 2f, "still dark");
            // No way around the police: no bus, no Yber, no starting over.
            Vector3 here = Player.Current.position;
            yield return Tap(Key.R);
            Assert.IsTrue(Player.Walking);
            Assert.Less(Vector3.Distance(here, Player.Current.position), 1f);
            Assert.IsFalse(The<YberJobs>().CanSwitch);
            // Nobody sees the player, so it cools down.
            Wanted.Level.Tick(14f, false, 0f);
            for (int i = 0; i < 40; i++) Wanted.Level.Tick(1f, false, 0f);
            yield return null;
            Assert.AreEqual(0, Wanted.Stars);
            yield return null;
            Assert.IsTrue(Player.MayStartOver);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator BustedThenBail()
        {
            Crime.Heist.Restore(200, null);
            Jail.Arrest(2);
            yield return null;
            StringAssert.Contains("$200", Hud.Busted);
            Assert.AreEqual((0, 975, Custody.Jailed), (Crime.HotGoods, Wallet.Cash, Jail.State));
            yield return new WaitForSeconds(0.5f);
            PhotoOfScreen("crime_busted");
            yield return Until(() => !Jail.Arriving, 6f, "never got to jail");
            yield return MapToLoad();
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(Player.Walking);
            Assert.IsTrue(Jail.InYard(Player.Current.position));
            Assert.That(Jail.Sentence.Left, Is.InRange(80f, 90f));
            yield return new WaitForSeconds(0.3f);
            StringAssert.Contains("YPD Jail", Hud.Card);
            PhotoOfScreen("crime_yard");
            Camera eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.position = Jail.InLot(16f, 12f, 24f);
            eye.transform.LookAt(Jail.InLot(0f, 0f, 0f));
            Photo("crime_yard_front", eye);
            eye.transform.position = Jail.InLot(20f, 11f, -20f);
            eye.transform.LookAt(Jail.InLot(2f, 0f, -3f));
            Photo("crime_yard_back", eye);
            Object.Destroy(eye.gameObject);
            // R does not help.
            yield return Tap(Key.R);
            Assert.IsTrue(Jail.InYard(Player.Current.position));
            Assert.AreEqual("Bail", Player.UseWord);
            yield return Tap(Key.E);
            Assert.AreEqual((850, Custody.Free, 0), (Wallet.Cash, Jail.State, Wanted.Stars));
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(Jail.InYard(Player.Current.position), "out in front");
            Assert.Less(Vector3.Distance(car.transform.position, Jail.City.jail.car), 2f, "the car is at the curb");
            Assert.Less(Vector3.Distance(Player.Current.position, car.transform.position), 12f);
            PhotoOfScreen("crime_free");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator BailNeedsCashAndTimeRunsOut()
        {
            yield return GoToJail(3);
            Assert.IsTrue(Wallet.TryPay(Wallet.Cash - 100));
            yield return null;
            yield return null;
            StringAssert.Contains("Bail is $175", Player.Nearby.words);
            yield return Tap(Key.E);
            Assert.AreEqual((Custody.Jailed, 100), (Jail.State, Wallet.Cash));
            // The clock waits while the game is paused.
            Controls.Paused = true;
            float left = Jail.Sentence.Left;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(left, Jail.Sentence.Left);
            Controls.Paused = false;
            yield return new WaitForSeconds(1f);
            Assert.Less(Jail.Sentence.Left, left);
            Jail.Sentence.Tick(Jail.Sentence.Left - 0.1f);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual((Custody.Free, 100), (Jail.State, Wallet.Cash));
            Assert.IsFalse(Jail.InYard(Player.Current.position));
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator OverTheFenceWithTheMonitor()
        {
            int pings = 0;
            Radio.Called += c => { if (c.kind == CallKind.MonitorPing) pings++; };
            yield return GoToJail(1);
            Vector3 start = Jail.InLot(JailManager.WayOut, 0.05f, -4f);
            float back = Jail.City.jail.facing + 180f;
            // The high part of the fence keeps everybody in.
            Player.WalkFrom(Jail.InLot(-2f, 0.05f, -8f), back);
            for (int i = 0; i < 4; i++) { yield return Hold(0.7f, Key.W, Key.LeftShift); yield return Hold(0.1f, Key.W, Key.LeftShift, Key.Space); }
            Assert.AreEqual(Custody.Jailed, Jail.State);
            Assert.IsTrue(Jail.InYard(Player.Current.position));
            // Over the crates, with the keys a player has.
            Player.WalkFrom(start, back);
            yield return Hold(0.2f);
            for (int i = 0; i < 14 && Jail.State == Custody.Jailed; i++)
            {
                yield return Hold(0.1f, Key.W, Key.Space);
                yield return Hold(0.6f, Key.W);
            }
            Press();
            Assert.AreEqual(Custody.OnTheRun, Jail.State, $"still in jail at {Quaternion.Inverse(Quaternion.Euler(0f, Jail.City.jail.facing, 0f)) * (Player.Current.position - Jail.City.jail.middle)}");
            yield return new WaitForSeconds(0.3f);
            // A head start: no stars, no call, and the card counts down.
            Assert.AreEqual((0, 0, ""), (Wanted.Stars, pings, Hud.Banner));
            StringAssert.Contains("Head start", Hud.Card);
            Assert.IsNull(Radio.LastKnown);
            PhotoOfScreen("crime_headstart");
            Assert.That(Jail.Sentence.NextPing, Is.InRange(15f, 18f));
            Jail.Sentence.Tick(Jail.Sentence.NextPing - 0.5f);
            Assert.AreEqual(0, pings);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual((2, 1), (Wanted.Stars, pings));
            StringAssert.Contains("ANKLE MONITOR TRIPPED", Hud.Banner);
            yield return new WaitForSeconds(0.4f);
            PhotoOfScreen("crime_breakout");
            Assert.That(Jail.Sentence.NextPing, Is.InRange(20.5f, 22f));
            Jail.Sentence.Tick(Jail.Sentence.NextPing - 1f);
            Assert.AreEqual(1, pings, "too early");
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(2, pings);
            Assert.Less(Vector3.Distance(Jail.PingSpot, Player.Current.position), 1f);
            for (int i = 0; i < 100; i++) Wanted.Level.Tick(1f, false, 0f);
            Assert.AreEqual(2, Wanted.Stars, "the monitor keeps them");

            // The card shows the way to a place that cuts it off.
            Hud.CardButton.onClick.Invoke();
            CrimeSpots.Stop spot = Jail.City.cutOffs.OrderBy(c => Vector2.Distance(Gps.Flat(c.road), The<Gps>().Waypoint.Value)).First();
            Player.GetIn();
            yield return ParkAt(spot.road, Vector2.up);
            PhotoOfScreen("crime_cut");
            int cash = Wallet.Cash;
            Assert.AreEqual("Cut", Player.UseWord);
            pings = 0;
            yield return Tap(Key.E);
            Assert.AreEqual(cash - 200, Wallet.Cash);
            Assert.AreEqual(1, pings, "the last call");
            Assert.IsTrue(Jail.Sentence.Cut);
            Assert.AreEqual(2, Wanted.Stars);
            yield return new WaitForSeconds(15.2f);
            Assert.AreEqual(Custody.Free, Jail.State);
            Assert.AreEqual(0, Wanted.Level.Lowest);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheBigMapShowsCrimeAndRoutesToIt()
        {
            var full = The<FullMap>();
            full.Show();
            yield return null;
            var marks = The<CrimeMarks>();
            int Shown(string name) => full.GetComponentsInChildren<UnityEngine.UI.Image>().Count(i => i.name.StartsWith(name));
            yield return null;
            Assert.AreEqual((Crime.City.houses.Length, 2, 2), (Shown("House(Clone)"), Shown("Fence(Clone)"), Shown("CutOff(Clone)")));
            PhotoOfScreen("crime_map");
            Vector2 fence = Gps.Flat(Crime.City.fences[1].road);
            full.Tap(fence + new Vector2(30f, 20f));
            Assert.Less(Vector2.Distance(The<Gps>().Waypoint.Value, fence), 0.5f, "a tap beside the icon snaps to it");
            Assert.IsNotNull(The<Gps>().Route);
            marks.Filter.onClick.Invoke();
            yield return null;
            Assert.AreEqual(0, Shown("House(Clone)") + Shown("Fence(Clone)"));
            full.Buttons[4].onClick.Invoke();
        }
    }

    /// <summary>Reloading the page in jail.</summary>
    public class YpsiCrimeReloadTests : CrimeTest
    {
        protected override bool KeepPicker => true;
        static readonly CrimeRecord jailed = new() { custody = (int)Custody.Jailed, left = 77f, bail = 125, stars = 0, hotGoods = 0 };
        protected override ICrimeStore Trouble => new MemoryCrimeStore(jailed);

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ReloadingDoesNotGetYouOut()
        {
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(77f, Jail.Sentence.Left, 0.01f, "the clock waits for the picker");
            The<SpawnPicker>().Buttons[5].onClick.Invoke();
            yield return new WaitForSeconds(0.2f);
            yield return MapToLoad();
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(Player.Walking);
            Assert.IsTrue(Jail.InYard(Player.Current.position));
            Assert.AreEqual(Custody.Jailed, Jail.State);
            Assert.That(Jail.Sentence.Left, Is.InRange(70f, 77f));
            // And what happens now is saved again.
            yield return new WaitForSeconds(3.2f);
            Assert.Less(JailManager.Store.Load().left, 76f);
            Assert.IsTrue(Jail.PayBail());
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual((int)Custody.Free, JailManager.Store.Load().custody);
        }
    }

    /// <summary>The police cars themselves.</summary>
    public class YpsiPoliceTests : CrimeTest
    {
        protected override bool Police => true;

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheyPatrolTheRoads()
        {
            yield return Until(() => Radio.Cars.Count(c => c.OnDuty) == 2, 5f, "no patrols");
            Assert.IsTrue(Radio.Cars.All(c => !c.Responding));
            var roads = Radio.Roads;
            float[] driven = new float[Radio.Cars.Count];
            Vector3[] last = Radio.Cars.Select(c => c.Position).ToArray();
            int off = 0, looks = 0;
            for (float end = Time.time + 25f; Time.time < end;)
            {
                yield return new WaitForSeconds(0.25f);
                for (int i = 0; i < last.Length; i++)
                {
                    PoliceCar c = Radio.Cars[i];
                    float step = Vector3.Distance(c.Position, last[i]);
                    last[i] = c.Position;
                    if (!c.OnDuty || step > 12f) continue;
                    driven[i] += step;
                    looks++;
                    RoadGraph.OnRoad on = roads.Snap(Gps.Flat(c.Position));
                    if (on.away > roads.Map.roads[on.road].width / 2f + 1.5f) off++;
                }
            }
            Debug.Log($"[Police] patrols drove {string.Join(", ", driven.Select(d => d.ToString("F0")))} m, {off} of {looks} looks off the road");
            Assert.Greater(driven.Sum(), 220f);
            Assert.Less(off, looks * 0.08f);
            PoliceCar show = Radio.Cars.First(c => c.OnDuty);
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.position = show.transform.TransformPoint(new Vector3(3.6f, 1.6f, 4.6f));
            eye.transform.LookAt(show.transform.position + Vector3.up * 0.3f);
            Photo("police_car", eye);
            Object.Destroy(eye.gameObject);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheyComeAndCatchACarThatStandsStill([Values(1, 3)] int stars)
        {
            Vector3 here = car.transform.position;
            Crime.Heist.Restore(150, null);
            for (int i = 0; i < stars; i++) Wanted.Level.Offend(i == 0 ? Offence.HouseAlarm : Offence.Jailbreak);
            Assert.AreEqual(stars, Wanted.Stars);
            Radio.Call(CallKind.HouseAlarm, here);
            yield return Until(() => Radio.Cars.Count(c => c.OnDuty && c.Responding) == stars, 4f, "one cruiser for each star");
            Assert.IsTrue(Radio.Cars.Any(c => c.RedLight || c.BlueLight));
            float start = Time.time;
            string track = "";
            for (float next = 0f; !Wanted.Seen && Time.time - start < 45f; next = Time.time + 3f)
            {
                track += $"\n{Time.time - start:F0} s, {Wanted.Stars} stars: " + string.Join(", ", Radio.Cars.Select(c => c.OnDuty ? $"{(c.Responding ? "coming" : "patrol")} {Vector3.Distance(c.Position, here):F0} m, {c.Driver.Left:F0} to go" : "off"));
                while (!Wanted.Seen && Time.time < next) yield return null;
                yield return null;
            }
            Assert.IsTrue(Wanted.Seen, "nobody came" + track);
            Debug.Log($"[Police] {stars} stars: seen after {Time.time - start:F0} s");
            yield return new WaitForSeconds(0.3f);
            Assert.AreNotEqual(new Color(0.98f, 0.79f, 0.25f), Hud.StarColour(0), "the stars flash red and blue");
            yield return Until(() => Wanted.Arresting > 0.3f, 25f, "no cruiser got close, " + string.Join(" ", Radio.Cars.Select(c => Vector3.Distance(c.Position, here).ToString("F0"))));
            PhotoOfScreen("police_boxed" + stars);
            yield return Until(() => Jail.State == Custody.Jailed, 10f, "no arrest");
            Debug.Log($"[Police] {stars} stars: arrest after {Time.time - start:F0} s");
            Assert.AreEqual(0, Crime.HotGoods);
            Assert.AreEqual(0, Wanted.Stars);
            Assert.AreEqual(JailSentence.BailFor(stars), Jail.Sentence.Bail);
            yield return Until(() => !Jail.Arriving, 6f, "never got to jail");
            yield return MapToLoad();
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheyFollowACarThatFlees()
        {
            Wanted.Offend(Offence.RammedCruiser, car.transform.position);
            yield return Until(() => Wanted.Seen, 45f, "nobody came");
            // The player drives away over the real roads, with a computer driver at the wheel.
            car.GetComponent<PlayerCarInput>().enabled = false;
            var driver = new PoliceDriver(car);
            RoadGraph roads = Radio.Roads;
            driver.Take(roads.Find(Gps.Flat(car.transform.position), new Vector2(613f, 853f), Gps.Flat(car.transform.forward).normalized));
            float seen = 0f, closest = 1000f, time = 0f, driven = 0f, apart = 0f;
            Vector3 last = car.transform.position;
            while (time < 35f && driver.Left > 15f && Jail.State == Custody.Free)
            {
                driver.Follow(Time.deltaTime, 17f, 100f);
                yield return null;
                time += Time.deltaTime;
                driven += Vector3.Distance(car.transform.position, last);
                last = car.transform.position;
                float gap = Radio.Cars.Where(c => c.OnDuty && c.Responding).Select(c => Vector3.Distance(c.Position, last)).DefaultIfEmpty(1000f).Min();
                closest = Mathf.Min(closest, gap);
                apart += gap * Time.deltaTime;
                if (Wanted.Seen) seen += Time.deltaTime;
            }
            Debug.Log($"[Police] chase of {driven:F0} m in {time:F0} s: seen {seen:F0} s, closest {closest:F0} m, mostly {apart / time:F0} m behind, {Wanted.Stars} stars");
            PhotoOfScreen("police_chase");
            // Getting caught on the way is a good chase too.
            if (Jail.State == Custody.Free) Assert.Greater(driven, 150f);
            Assert.Greater(seen, time * 0.35f, "they lost a slow car at once");
            Assert.Less(closest, 25f);
        }

        const int Tries = 20;

        // Somebody who knows how to drive, in the player's car: many corners, around the cruisers, and into reverse
        // when boxed in. At 3 stars about one try in five works, so it gets many; the first that works is enough. With 2 and 3 stars the police must have been close.
        [UnityTest]
        [Timeout(1200000)]
        public IEnumerator AGoodDriverHasAChance([Values(1, 2, 3)] int stars)
        {
            var home = new MapManifest.Spot { x = car.transform.position.x, y = car.transform.position.y, z = car.transform.position.z, facing = car.transform.eulerAngles.y };
            car.GetComponent<PlayerCarInput>().enabled = false;
            Vector2[] stops = { new(330f, 420f), new(-420f, 330f), new(-300f, -420f), new(350f, -250f) };
            bool away = false;
            for (int go = 1; go <= Tries && !away; go++)
            {
                if (go > 1)
                {
                    // Caught, or nobody came close: start again at the same spot.
                    if (Jail.State == Custody.Jailed)
                    {
                        yield return Until(() => !Jail.Arriving, 6f, "never got to jail");
                        yield return MapToLoad();
                        Wallet.Earn(1000); // this test is about driving, not about money
                        Assert.IsTrue(Jail.PayBail());
                    }
                    Wanted.Clear();
                    Radio.StandDown();
                    if (Player.Walking) Player.GetIn();
                    streamer.Jump(home);
                    yield return MapToLoad();
                    car.GetComponent<PlayerCarInput>().enabled = false;
                }
                car.Park();
                yield return new WaitForSeconds(0.8f);
                Wanted.Offend(stars == 1 ? Offence.HouseAlarm : Offence.Jailbreak, car.transform.position);
                if (stars == 3) Wanted.Offend(Offence.RammedCruiser, car.transform.position);
                Assert.AreEqual(stars, Wanted.Stars);
                // Leave a few seconds after the crime, or when the first one comes around the corner.
                float Gap() => Radio.Cars.Where(c => c.OnDuty && c.Responding).Select(c => Vector3.Distance(c.Position, car.transform.position)).DefaultIfEmpty(1000f).Min();
                float called = Time.time;
                while (!Wanted.Seen && Gap() > 70f && Time.time - called < 4f) yield return null;

                var driver = new PoliceDriver(car) { Nerve = 1.7f };
                int stop = 0;
                float time = 0f, seen = 0f, hidden = 0f, closest = 1000f, driven = 0f, boxed = 0f, outUntil = 0f, outSteer = 0.6f;
                Vector3 last = car.transform.position;
                while (time < 75f && Jail.State == Custody.Free && Wanted.Stars > 0 && !away)
                {
                    float dt = Time.deltaTime, speed = car.ForwardSpeed;
                    if (driver.Route == null || driver.Left < 25f) driver.Take(Radio.Roads.Find(Gps.Flat(car.transform.position), stops[stop++ % stops.Length], Gps.Flat(car.transform.forward).normalized));
                    boxed = Mathf.Abs(speed) < 2f && time > 1f ? boxed + dt : 0f;
                    if (boxed > 0.4f && time > outUntil) (outUntil, outSteer, boxed) = (time + 1.3f, -outSteer, 0f);
                    driver.Follow(dt, 26f, 100f);
                    if (time < outUntil) car.SetInput(-1f, outSteer, false);
                    else
                        foreach (PoliceCar c in Radio.Cars.Where(c => c.OnDuty))
                        {
                            Vector3 there = car.transform.InverseTransformPoint(c.Position);
                            if (there.z > 0f && there.z < 6f + speed && Mathf.Abs(there.x) < 2.6f) car.SetInput(1f, there.x > 0f ? -0.6f : 0.6f, false); // around it
                        }
                    yield return null;
                    time += dt;
                    driven += Vector3.Distance(car.transform.position, last);
                    last = car.transform.position;
                    closest = Mathf.Min(closest, Gap());
                    if (Wanted.Seen) (seen, hidden) = (seen + dt, 0f); else hidden += dt;
                    away = hidden > 12f && (stars == 1 || closest < 60f && seen > 1f);
                }
                Debug.Log($"[Balance] {stars} stars, try {go}: {driven:F0} m in {time:F0} s, seen {seen:F0} s, closest {closest:F0} m, {(away ? "got away" : Jail.State == Custody.Jailed ? "caught" : "no real chase")}");
            }
            Assert.IsTrue(away, "nobody can get away");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ABreakoutGetsAHeadStart()
        {
            yield return GoToJail(1);
            Vector2 back = Gps.Flat(Jail.WayOutSpot);
            float closest = 1000f;
            bool responding = false;
            IEnumerator Watch(System.Func<bool> until, float most)
            {
                for (float end = Time.time + most; Time.time < end && !until();)
                {
                    yield return null;
                    foreach (PoliceCar c in Radio.Cars.Where(c => c.OnDuty))
                    {
                        closest = Mathf.Min(closest, Vector2.Distance(Gps.Flat(c.Position), back));
                        responding |= c.Responding && Wanted.Stars == 0;
                    }
                }
            }
            yield return Watch(() => false, 8f);
            Assert.IsNotNull(Radio.Standoff, "patrols may camp behind the jail");
            Assert.AreEqual(2, Radio.Cars.Count(c => c.OnDuty), "there are patrols, only not here");

            Player.WalkFrom(Jail.InLot(JailManager.WayOut, 0.05f, -JailManager.HalfDeep - 3f), Jail.City.jail.facing + 180f);
            yield return Until(() => Jail.State == Custody.OnTheRun, 2f, "not out");
            float over = Time.time;
            yield return Watch(() => Wanted.Stars > 0, 25f);
            float took = Time.time - over;
            Debug.Log($"[Balance] breakout: the first alert after {took:F1} s, the closest patrol was {closest:F0} m from the way out");
            Assert.That(took, Is.InRange(15f, 20f));
            Assert.IsFalse(responding, "sent before the alert");
            Assert.Greater(closest, JailManager.Standoff - 10f);
            Assert.AreEqual(2, Wanted.Stars);

            // From now on they know the pinged spot, not where the player walks to in the meantime.
            yield return null;
            Assert.IsNull(Radio.Standoff);
            Vector3 told = Radio.LastKnown.Value;
            Assert.Less(Vector3.Distance(told, Jail.PingSpot), 3f);
            Press(Key.W, Key.LeftShift);
            for (float end = Time.time + 8f; Time.time < end && !Radio.InSight;)
            {
                Assert.Less(Vector3.Distance(told, Radio.LastKnown.Value), 0.01f, "tracked live without seeing anybody");
                yield return null;
            }
            Press();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AStuckCruiserGetsAwayAndWallsHideThePlayer()
        {
            yield return Until(() => Radio.Cars.Count(c => c.OnDuty) == 2, 5f, "no patrols");
            PoliceCar c = Radio.Cars.First(x => x.OnDuty);
            Wanted.Offend(Offence.HouseAlarm, car.transform.position);
            yield return new WaitForSeconds(0.6f);
            c = Radio.Cars.First(x => x.Responding);
            // Box it in with four walls, far from the player.
            Vector3 spot = c.Position;
            var box = new GameObject("Box");
            foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.SetParent(box.transform);
                wall.transform.position = spot + side * 4f;
                wall.transform.localScale = side.x == 0f ? new Vector3(9f, 5f, 0.6f) : new Vector3(0.6f, 5f, 9f);
            }
            yield return Until(() => Vector3.Distance(c.Position, spot) > 12f || !c.OnDuty, 40f, "wedged forever");

            // A wall between a cruiser and the player hides them.
            Object.Destroy(box);
            c = Radio.Cars.First(x => x.OnDuty);
            Assert.IsTrue(Radio.Units.Contains(c));
            var hide = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hide.transform.position = car.transform.position + car.transform.forward * -12f + Vector3.up;
            hide.transform.localScale = new Vector3(20f, 8f, 0.5f);
            hide.transform.rotation = car.transform.rotation;
            Physics.SyncTransforms();
            Vector3 from = car.transform.position - car.transform.forward * 16f + Vector3.up * 1.1f, to = car.transform.position + Vector3.up;
            Assert.IsFalse(Radio.ClearLine(from, to));
            hide.SetActive(false);
            Physics.SyncTransforms();
            Assert.IsTrue(Radio.ClearLine(from, to));
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator APatrolDoesNotWaitForeverBehindAParkedCar()
        {
            yield return Until(() => Radio.Cars.Count(c => c.OnDuty) == 2, 5f, "no patrols");
            PoliceCar c = Radio.Cars.First(x => x.OnDuty);
            // Something like a parked car goes along right in front of it, wherever it turns.
            var parked = GameObject.CreatePrimitive(PrimitiveType.Cube);
            parked.transform.localScale = new Vector3(2.4f, 1.6f, 1.5f);
            parked.AddComponent<Rigidbody>().isKinematic = true;
            parked.transform.SetPositionAndRotation(c.transform.position + c.transform.forward * 4.6f, c.transform.rotation);
            yield return new WaitForSeconds(1.5f);
            Vector3 spot = c.Position;
            yield return Until(() => Vector3.Distance(c.Position, spot) > 15f || !c.OnDuty, 30f, "it still waits");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator MoreStarsMeanAHarderChase()
        {
            yield return Until(() => Radio.Cars.Count(c => c.OnDuty) == 2, 5f, "no patrols");
            Assert.AreEqual(33f, Radio.Cars[0].Car.TopSpeed, "a quiet patrol");
            (float speed, float pull, float grip) before = (car.TopSpeed, car.Acceleration, car.Grip); // the player's own car
            Assert.Greater(before.speed, 29f);
            Offence[] steps = { Offence.HouseAlarm, Offence.AlarmedBurglary, Offence.Jailbreak };
            for (int stars = 1; stars <= 3; stars++)
            {
                Wanted.Offend(steps[stars - 1], car.transform.position);
                yield return Until(() => Wanted.Stars == stars && Radio.Cars.Any(c => c.Responding && c.Car.TopSpeed > before.speed), 3f, stars + " stars");
                CarControllerOf(out (float speed, float pull, float grip) now);
                Assert.That(now.speed > before.speed && now.pull > before.pull && now.grip > before.grip, $"{stars} stars: {now} after {before}");
                before = now;
            }

            void CarControllerOf(out (float, float, float) now)
            {
                var chasing = Radio.Cars.First(c => c.Responding).Car;
                now = (chasing.TopSpeed, chasing.Acceleration, chasing.Grip);
            }
        }

        /// <summary>A real player in a police car, as multiplayer will have them.</summary>
        class Officer : IPoliceUnit
        {
            public DispatchCall? heard;
            public Vector3 at;
            public string Name => "Officer Buddy";
            public bool IsPlayer => true;
            public bool OnDuty => true;
            public Vector3 Position => at;
            public Vector3 Forward => Vector3.forward;
            public bool SeesSuspect { get; set; }
            public bool Responding => true;
            public void Hear(DispatchCall call) => heard = call;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator APlayerOfficerHearsTheRadioAndTakesTheCall()
        {
            var officer = new Officer { at = car.transform.position + Vector3.forward * 60f };
            Radio.Join(officer);
            Wanted.Offend(Offence.AlarmedBurglary, car.transform.position);
            Assert.AreEqual((CallKind.HouseAlarm, 2), (officer.heard.Value.kind, officer.heard.Value.stars));
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(1, Radio.Cars.Count(c => c.OnDuty && c.Responding), "two stars, and one of the two is a player");
            officer.SeesSuspect = true;
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(Wanted.Seen, "what a player officer sees counts");
            officer.at = car.transform.position + Vector3.forward * 5f;
            yield return Until(() => Jail.State == Custody.Jailed, 5f, "the officer cannot arrest");
            Radio.Leave(officer);
        }
    }
}
