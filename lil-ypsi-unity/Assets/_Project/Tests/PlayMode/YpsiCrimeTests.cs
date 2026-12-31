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
        public IEnumerator HoldEToRobThenSell()
        {
            YberJobs yber = The<YberJobs>();
            yield return Tap(Key.Y);
            Assert.IsTrue(yber.Shift.OnDuty);
            Crime.Heist.Dice = () => 0.99f; // no alarm
            yield return StandAt(Crime.City.houses[0].door);
            StringAssert.Contains("Rob this house", Player.Nearby.words);
            Assert.AreEqual("Rob", Player.UseWord);
            Press(Key.E);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(Crime.Heist.Busy);
            Assert.IsFalse(yber.Shift.OnDuty, "a burglar is off duty");
            StringAssert.Contains("Picking", Hud.Bar);
            PhotoOfScreen("crime_pick");
            yield return new WaitForSeconds(3.5f);
            Press();
            yield return null;
            Assert.IsFalse(Crime.Heist.Busy);
            Assert.AreEqual(1036, Wallet.Cash);
            Assert.AreEqual(180, Crime.HotGoods);
            Assert.AreEqual(0, Wanted.Stars);
            yield return new WaitForSeconds(0.3f);
            StringAssert.Contains("180", Hud.Goods);
            StringAssert.Contains("just robbed", Player.Nearby.words);
            yield return Tap(Key.E);
            Assert.IsFalse(Crime.Heist.Busy, "the same door again");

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

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AnAlarmCallsThePolice()
        {
            DispatchCall? call = null;
            Radio.Called += c => call = c;
            Crime.Heist.Dice = () => 0f; // always an alarm, early
            int house = System.Array.FindIndex(Crime.City.houses, h => h.toughness == Toughness.Medium);
            yield return StandAt(Crime.City.houses[house].door);
            Press(Key.E);
            yield return new WaitForSeconds(2.4f);
            Assert.AreEqual(1, Wanted.Stars);
            Assert.AreEqual((CallKind.HouseAlarm, 1), (call.Value.kind, call.Value.stars));
            Assert.Less(Vector3.Distance(call.Value.where, Crime.City.houses[house].door), 1f);
            Assert.IsTrue(Crime.AlarmRinging);
            StringAssert.Contains("ALARM", Hud.Banner);
            Assert.IsTrue(Hud.StarsShown);
            PhotoOfScreen("crime_alarm");
            yield return new WaitForSeconds(3f);
            Press();
            Assert.AreEqual(2, Wanted.Stars, "finished it with the alarm on");
            Assert.Greater(Crime.HotGoods, 0);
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
            yield return null;
            Assert.AreEqual(2, Wanted.Stars);
            StringAssert.Contains("ANKLE MONITOR TRIPPED", Hud.Banner);
            Assert.AreEqual(1, pings);
            yield return new WaitForSeconds(0.4f);
            PhotoOfScreen("crime_breakout");
            yield return new WaitForSeconds(12f);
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
            (float speed, float pull, float grip) before = (30f, 7f, 1.2f); // the player's own car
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
