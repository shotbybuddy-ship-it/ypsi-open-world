using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.MapData;
using LilYpsi.Sound;
using LilYpsi.Town;
using LilYpsi.Travel;
using LilYpsi.UI;
using LilYpsi.Wayfinding;
using LilYpsi.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LilYpsi.Tests
{
    /// <summary>Common to the tests of gas stations, diners and the transit center in the real map.</summary>
    public abstract class TownTest : CrimeTest
    {
        protected static FuelManager Fuel => The<FuelManager>();
        protected static DinerManager Diners => The<DinerManager>();
        protected static DinerMenu Menu => The<DinerMenu>();
        protected static GaugeHud Gauge => The<GaugeHud>();
        protected static Supplies Trunks => The<Supplies>();
        protected static string Hint => GameObject.Find("Hint").GetComponent<Text>().text;
        protected static string News => The<YberHud>().Toast;
        protected static Vector3 DepotTown => The<BusStops>().Hubs.First(h => h.name == "Depot Town").car;
        protected const float Opening = 16.5f; // when the game starts
        protected static CityPlaces City => Fuel.City;
        protected static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(Gps.Flat(a), Gps.Flat(b));

        /// <summary>Uses gas until this much is left, as if somebody drove for a long time.</summary>
        protected static void LeaveInTank(float percent)
        {
            float seconds = (Fuel.Tank.Level - percent) / FuelTank.BurnRate(1f, 45f, 45f);
            Fuel.Tank.Burn(percent > 0f ? seconds : seconds + 1f, 1f, 45f, 45f); // really the last drop
        }

        /// <summary>A spot beside the pumps. Out is towards the street.</summary>
        protected static Vector3 Beside(CityPlaces.Station s, float along, float outward) => s.middle + Quaternion.Euler(0f, s.facing, 0f) * new Vector3(along, 0f, outward);

        /// <summary>In the car, standing in the yellow box on the street side.</summary>
        protected IEnumerator PullUpAt(CityPlaces.Station s, float side = 1f)
        {
            Vector3 at = Beside(s, 0f, side * 2.85f), way = Quaternion.Euler(0f, s.facing, 0f) * Vector3.right;
            yield return ParkAt(at + Vector3.up * 0.2f, Gps.Flat(way));
        }

        protected void Look(string picture, Vector3 from, Vector3 at, float view = 55f)
        {
            var eye = new GameObject("Eye").AddComponent<Camera>();
            (eye.fieldOfView, eye.farClipPlane) = (view, 1500f);
            eye.transform.position = from;
            eye.transform.LookAt(at);
            Photo(picture, eye);
            Object.DestroyImmediate(eye.gameObject);
        }
    }

    /// <summary>The five Lil-Fill stations.</summary>
    public class YpsiGasTests : TownTest
    {
        [TearDown]
        public void Afternoon() => CityClock.Set(Opening);

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EveryStationIsClearAndSellsGas()
        {
            Assert.AreEqual(5, City.stations.Length);
            RoadGraph roads = The<Gps>().Roads;
            (string area, Vector2 near, string[] streets)[] wanted =
            {
                ("Washtenaw Corridor", new(-3063f, 290f), new[] { "Washtenaw Ave" }), ("Clark Rd", new(599f, 1622f), new[] { "Clark Rd" }), ("Ecorse & E Michigan", new(2204f, -1240f), new[] { "Ecorse Rd" }),
                ("S Grove Rd", new(3872f, -3409f), new[] { "Grove St", "Grove Rd" }), ("Downtown", new(-240f, -588f), new[] { "Huron St", "Michigan Ave", "Pearl St" }),
            };
            for (int i = 0; i < wanted.Length; i++)
            {
                CityPlaces.Station s = City.stations[i];
                Assert.AreEqual(wanted[i].area, s.area);
                Assert.Less(Vector2.Distance(Gps.Flat(s.middle), wanted[i].near), 230f, s.area + " is where it should be");
                CollectionAssert.Contains(wanted[i].streets, s.street);
                Assert.That(s.fullPrice, Is.InRange(15, 40));
                Assert.IsNotNull(roads.Find(Gps.Flat(DepotTown), Gps.Flat(s.road)), "no way to " + s.area);

                LeaveInTank(40f);
                foreach (float side in new[] { -1f, 1f })
                {
                    yield return PullUpAt(s, side);
                    Assert.AreEqual(4, car.WheelsOnGround, s.area);
                    Assert.Greater(body.transform.up.y, 0.97f, s.area + " is level");
                    Assert.AreEqual(s, Fuel.AtPump, s.area);
                    StringAssert.StartsWith("Hold E  Fill up   $", Hint);
                }
                // Nothing in the boxes or on the way in, and nothing of the station reaches a street.
                Vector3 up = Vector3.up * 1.1f;
                foreach (float side in new[] { -1f, 1f })
                    Assert.IsEmpty(Physics.OverlapBox(Beside(s, 0f, side * 2.85f) + up * 1.1f, new(4.7f, 0.6f, 1.2f), Quaternion.Euler(0f, s.facing, 0f)).Where(c => c.attachedRigidbody == null && c is not CharacterController).Select(c => c.name), s.area);
                foreach (float along in new[] { -5.5f, 5.5f })
                {
                    Vector3 from = Beside(s, along, 2.85f), to = s.road + Quaternion.Euler(0f, s.facing, 0f) * Vector3.right * along;
                    Assert.IsEmpty(Physics.CapsuleCastAll(from + up, from + up * 1.3f, 0.8f, (to - from).normalized, Vector3.Distance(from, to)).Where(h => h.rigidbody == null && h.collider is not CharacterController && h.collider.name is not ("Ground" or "Roads" or "Sidewalks") && h.normal.y < 0.7f).Select(h => h.collider.name), s.area + " way in");
                }
                GameObject station = GameObject.Find("Lil-Fill " + s.area);
                foreach (BoxCollider box in station.GetComponentsInChildren<BoxCollider>())
                    foreach ((float x, float z) in new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (-0.5f, 0.5f), (0.5f, 0.5f) })
                        Assert.AreNotEqual("Roads", SurfaceUnder(box.transform.TransformPoint(box.center + Vector3.Scale(box.size, new(x, 0f, z)))), s.area);

                yield return Hold(2.2f, Key.W);
                Assert.Greater(Flat(body.position, Beside(s, 0f, 2.85f)), 7f, s.area + " drives out again");
                Press();
                Photos(s, "day");
                CityClock.Set(22.5f);
                yield return new WaitForSeconds(0.3f);
                Assert.GreaterOrEqual(Object.FindObjectsByType<NightLamp>().Count(l => Vector3.Distance(l.transform.position, s.middle) < 9f), 2, "lit at night");
                Photos(s, "night");
                CityClock.Set(Opening);
            }

            static string SurfaceUnder(Vector3 p) => Physics.RaycastAll(new Vector3(p.x, 200f, p.z), Vector3.down, 300f).Select(h => h.collider.name).FirstOrDefault(n => n == "Roads") ?? "";
            void Photos(CityPlaces.Station s, string when) => Look($"gas_{s.area.Replace(" ", "")}_{when}", Beside(s, -13f, 13f) + Vector3.up * 3.6f, s.middle + Vector3.up * 2.3f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator HoldingEPumpsAndPays()
        {
            CityPlaces.Station s = City.stations[4];
            LeaveInTank(50f);
            yield return PullUpAt(s);
            Assert.IsTrue(Gauge.ShowsGas);
            StringAssert.StartsWith("Gas  ", Gauge.Words);
            float before = Fuel.Tank.Level;
            yield return Hold(1.5f, Key.E);
            Assert.IsTrue(Fuel.Pumping);
            Assert.IsFalse(Player.Walking, "E does not get out at a pump");
            StringAssert.StartsWith("Lil-Fill   $", Gauge.PumpWords);
            PhotoOfScreen("screen_pump");
            int halfway = Wallet.Cash;
            Assert.That(1000 - halfway, Is.InRange(4, 14));
            Press();
            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(Fuel.Pumping);
            Assert.Greater(Fuel.Tank.Level, before + 10f);
            int stopped = Wallet.Cash;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(stopped, Wallet.Cash);
            yield return Hold(5f, Key.E);
            Press();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(100f, Fuel.Tank.Level);
            Assert.That(1000 - Wallet.Cash, Is.InRange(s.fullPrice / 2, s.fullPrice / 2 + 2));
            Assert.AreEqual(100f, Supplies.Store.Load().fuel, "and it is saved");
            Assert.IsFalse(Player.Walking);
            // With a full tank E is for getting out again.
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking);
            Assert.IsFalse(Gauge.ShowsGas);
            StringAssert.StartsWith("Energy  ", Gauge.Words);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator DrivingBurnsStandingDoesNotAndItIsSaved()
        {
            Assert.AreEqual(100f, Fuel.Tank.Level);
            yield return Hold(1f);
            Assert.AreEqual(100f, Fuel.Tank.Level, "parked");
            yield return Hold(3f, Key.W);
            float driven = Fuel.Tank.Level;
            Assert.Less(driven, 99.95f);
            Press();
            yield return Hold(2.5f, Key.S);
            Press();
            LeaveInTank(20.02f);
            yield return Hold(1.5f, Key.W);
            StringAssert.Contains("Low on gas", News);
            PhotoOfScreen("screen_low_fuel");
            yield return Hold(1f, Key.Space);
            Press();
            yield return new WaitForSeconds(5.2f);
            Assert.AreEqual(Fuel.Tank.Level, Supplies.Store.Load().fuel, 0.05f);
            float left = Fuel.Tank.Level;
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking);
            yield return Hold(1.5f, Key.W);
            Assert.AreEqual(left, Fuel.Tank.Level, 0.001f, "walking is free");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator RollsOutWhenDryAndRoadsideComes()
        {
            yield return Hold(3f, Key.W);
            float fast = car.ForwardSpeed;
            Assert.Greater(fast, 8f);
            LeaveInTank(0f);
            yield return Hold(3f, Key.W);
            Assert.AreEqual(0f, car.EnginePower);
            Assert.That(car.ForwardSpeed, Is.InRange(0.5f, fast), "rolls, no sudden stop");
            Assert.Greater(body.transform.up.y, 0.95f);
            yield return Until(() => Mathf.Abs(car.ForwardSpeed) < 1f, 15f, "did not roll out");
            yield return Hold(1f, Key.W);
            Assert.Less(Mathf.Abs(car.ForwardSpeed), 1f, "no gas, no go");
            Press();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual("E  Call Roadside Fuel   $30", Hint);
            PhotoOfScreen("screen_dry");
            yield return Tap(Key.E);
            Assert.IsTrue(Fuel.HelpComing);
            Assert.AreEqual(1000, Wallet.Cash, "pays when it is there");
            yield return Until(() => !Fuel.Tank.Dry, 6f, "nobody came");
            Assert.AreEqual(970, Wallet.Cash);
            Assert.AreEqual(FuelManager.RoadsideFuel, Fuel.Tank.Level, 0.1f);
            yield return ParkAt(DepotTown, Vector2.right); // away from whatever it rolled up to
            yield return Hold(2f, Key.W);
            Assert.Greater(car.ForwardSpeed, 4f, "drives again");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AGasCanIsBoughtCarriedAndPoured()
        {
            yield return PullUpAt(City.stations[1]);
            Assert.AreEqual(FuelManager.CanUse.Buy, Fuel.Can);
            StringAssert.Contains("Gas can $25", Gauge.More);
            yield return Tap(Key.G);
            Assert.AreEqual((1, 975), (Fuel.Cans, Wallet.Cash));
            Assert.AreEqual(1, Supplies.Store.Load().cans);
            yield return Tap(Key.G);
            yield return Tap(Key.G);
            yield return Tap(Key.G);
            Assert.AreEqual((3, 925), (Fuel.Cans, Wallet.Cash), "three fit");
            yield return ParkAt(DepotTown, Vector2.right);
            Assert.AreEqual(FuelManager.CanUse.Nothing, Fuel.Can, "not into a full tank");
            LeaveInTank(0f);
            yield return Hold(3f);
            Assert.AreEqual("E  Pour in your gas can", Hint);
            yield return Tap(Key.E);
            Assert.AreEqual((2, 925), (Fuel.Cans, Wallet.Cash));
            Assert.AreEqual(FuelManager.CanFuel, Fuel.Tank.Level, 0.1f);
            Assert.AreEqual(1f, car.EnginePower);
            yield return Tap(Key.G); // any time
            Assert.AreEqual(1, Fuel.Cans);
            Assert.AreEqual(2 * FuelManager.CanFuel, Fuel.Tank.Level, 0.1f);

            // Also on foot, at the kiosk.
            CityPlaces.Station s = City.stations[1];
            yield return StandAt(Beside(s, 2f, -4.6f));
            Assert.AreEqual("E  Buy a gas can   $25", Hint);
            yield return Tap(Key.E);
            Assert.AreEqual((2, 900), (Fuel.Cans, Wallet.Cash));
        }
    }

    /// <summary>No gas, no can and almost no cash.</summary>
    public class YpsiStrandedTests : TownTest
    {
        protected override IWalletStore Savings => new MemoryWalletStore(7);
        protected override ISuppliesStore Trunk => new MemorySuppliesStore(new SuppliesRecord { fuel = 0f, energy = 37f });

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator NobodyIsEverStranded()
        {
            Assert.AreEqual(0f, Fuel.Tank.Level, "came back with an empty tank");
            Assert.That(Diners.Energy.Level, Is.InRange(37f, 60f));
            for (int i = 0; i < 2; i++) // as often as it takes
            {
                Assert.AreEqual("E  Call Roadside Fuel   (free 15% splash)", Hint);
                yield return Tap(Key.E);
                yield return Until(() => !Fuel.Tank.Dry, 6f, "nobody came");
                Assert.AreEqual(7, Wallet.Cash, "free");
                Assert.AreEqual(FuelManager.FreeSplash, Fuel.Tank.Level, 0.1f);
                yield return Hold(1.5f, Key.W);
                Assert.Greater(car.ForwardSpeed, 3f);
                yield return Hold(1.5f, Key.Space);
                Press();
                LeaveInTank(0f);
                yield return new WaitForSeconds(0.5f);
            }
            // You can also just walk away, and come back to the offer.
            yield return Tap(Key.E);
            Assert.IsTrue(Fuel.HelpComing);
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking, "E gets out while waiting");

            // The last dollars still buy gas at a pump, and a can is too much.
            yield return PullUpAt(City.stations[2]);
            LeaveInTank(0f);
            yield return new WaitForSeconds(0.2f);
            yield return Tap(Key.G);
            Assert.AreEqual((0, 7), (Fuel.Cans, Wallet.Cash));
            StringAssert.StartsWith("Hold E  Fill up", Hint);
            yield return Hold(4f, Key.E);
            Assert.AreEqual(0, Wallet.Cash);
            Assert.AreEqual(35f, Fuel.Tank.Level, 0.6f);
            Press();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual("E  Get out", Hint);
        }
    }

    /// <summary>The three diners, and what their food does.</summary>
    public class YpsiFoodTests : TownTest
    {
        [TearDown]
        public void Afternoon() => CityClock.Set(Opening);

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EveryDinerServesOnFootAndInTheCar()
        {
            CollectionAssert.AreEqual(new[] { "Lil-Bill's", "Lil-Squeeze", "Lil-Bomber" }, City.diners.Select(d => d.name));
            Vector2[] near = { new(1978f, -170f), new(2034f, -85f), new(394f, -582f) };
            RoadGraph roads = The<Gps>().Roads;
            for (int i = 0; i < 3; i++)
            {
                CityPlaces.Diner d = City.diners[i];
                Assert.Less(Vector2.Distance(Gps.Flat(d.middle), near[i]), 60f, d.name);
                RoadGraph.OnRoad on = roads.Snap(Gps.Flat(d.road));
                Assert.AreEqual("Michigan Ave", roads.Map.streets[roads.Map.roads[on.road].street], d.name);
                foreach (Vector3 window in d.windows)
                {
                    yield return StandAt(window, d.facing + 180f);
                    Assert.AreEqual(d, Diners.Here, d.name);
                    Assert.Less(Flat(Player.Current.position, window), 0.7f, d.name + " has room to stand");
                    Assert.AreEqual("E  Eat at Diner", Hint);
                }
                Quaternion turn = Quaternion.Euler(0f, d.facing, 0f);
                yield return ParkAt(d.bay + Vector3.up * 0.2f, Gps.Flat(turn * Vector3.right));
                Assert.AreEqual(4, car.WheelsOnGround, d.name);
                Assert.Less(Flat(body.position, d.bay), 1.2f, d.name + " has room for a car");
                Assert.AreEqual("E  Eat at Diner", Hint);
                int cash = Wallet.Cash;
                yield return Tap(Key.E);
                Assert.IsTrue(Menu.Open);
                Assert.IsFalse(Player.Walking);
                Assert.AreEqual(d.name, Menu.Title);
                Assert.AreEqual(d.kind == DinerKind.Bills, Menu.About.Contains("CASH ONLY"));
                PhotoOfScreen("screen_menu_" + d.kind);
                // The menu holds the car.
                Vector3 parked = body.position;
                yield return Hold(0.8f, Key.W);
                Assert.Less(Flat(parked, body.position), 0.2f);
                Press();
                Dish dish = Dish.MenuOf(d.kind)[1];
                Menu.Buttons[1].onClick.Invoke(); // a click or a finger
                yield return null;
                Assert.IsFalse(Menu.Open);
                Assert.AreEqual(cash - dish.price, Wallet.Cash);
                StringAssert.StartsWith(dish.name, News);
                yield return Tap(Key.E);
                Assert.IsTrue(Menu.Open);
                yield return Tap(Key.Digit1);
                Assert.IsFalse(Menu.Open);
                Assert.AreEqual(cash - dish.price - Dish.MenuOf(d.kind)[0].price, Wallet.Cash);
                Assert.AreEqual(SoundBank.Meal, The<GameSounds>().Last);
                yield return Tap(Key.E);
                yield return Tap(Key.E);
                Assert.IsFalse(Menu.Open, "E closes it too");
                Assert.IsFalse(Player.Walking, "without getting out");

                yield return StandAt(d.windows[0] + turn * Vector3.forward * 0.5f, d.facing + 180f);
                foreach ((string when, float hour) in new[] { ("day", Opening), ("night", 22.5f) })
                {
                    CityClock.Set(hour);
                    yield return new WaitForSeconds(0.3f);
                    Look($"diner_{d.kind}_{when}", d.middle + turn * new Vector3(-9f, 0f, 15f) + Vector3.up * 2.6f, d.middle + Vector3.up * 2.4f);
                }
                CityClock.Set(Opening);
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ABigBreakfastRunsFaster()
        {
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking);
            Energy energy = Diners.Energy;
            Player.Current.rotation = Quaternion.LookRotation(Vector3.right);
            yield return Hold(1f, Key.W, Key.LeftShift);
            float normal = Speed();
            Assert.Less(energy.Level, 99.5f, "sprinting uses energy");
            energy.Eat(Dish.MenuOf(DinerKind.Bomber)[3]);
            yield return Hold(1f, Key.W, Key.LeftShift);
            Assert.AreEqual(normal * 1.25f, Speed(), 0.4f);
            StringAssert.Contains("Sprint +25%", Gauge.More);
            PhotoOfScreen("screen_energy");
            energy.Tick(energy.BoostLeft + 1f, false);
            while (!energy.Winded) energy.Tick(1f, true);
            yield return Hold(1f, Key.W, Key.LeftShift);
            Assert.That(Speed(), Is.InRange(2f, normal * 0.75f), "out of breath, and still on the way");
            Press();
            float level = energy.Level;
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(energy.Level, level);

            static float Speed() => The<People.WalkingPerson>().Speed;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator NoCashNoBurger()
        {
            CityPlaces.Diner d = City.diners[2];
            yield return StandAt(d.windows[0], d.facing + 180f);
            Assert.IsTrue(Wallet.TryPay(990));
            yield return Tap(Key.E);
            Assert.IsTrue(Menu.Open);
            CollectionAssert.AreEqual(new[] { true, true, false, false }, Menu.Buttons.Select(b => b.interactable));
            yield return Tap(Key.Digit3);
            Assert.AreEqual(10, Wallet.Cash);
            Assert.IsTrue(Menu.Open);
            yield return Tap(Key.Digit2);
            Assert.AreEqual(0, Wallet.Cash);
        }
    }

    /// <summary>The Lil- names everywhere, the transit center and the map.</summary>
    public class YpsiBrandTests : TownTest
    {
        [UnityTest]
        public IEnumerator OnlyLilNamesOnTheScreen()
        {
            yield return null;
            string[] words = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Select(t => t.text).ToArray();
            foreach (string w in words)
            {
                StringAssert.DoesNotContain("Ypsi Bus", w);
                StringAssert.DoesNotContain("Roy's", w);
                Assert.IsFalse(w.Replace("Lil-Yber", "").Contains("Yber"), w);
            }
            foreach (string name in new[] { "Lil-Yber", "Lil-YATA", "Transit Center", "Lil-Fill gas", "Diner", "Clothing Shop", "Lil-YATA Bus Routes" }) CollectionAssert.Contains(words, name);
            StringAssert.Contains("Lil-Yber", YberHud.GetBack);
            CollectionAssert.Contains(words, "Y  Lil-Yber: Off Duty");
            yield return Tap(Key.Y);
            CollectionAssert.Contains(Object.FindObjectsByType<Text>().Select(t => t.text), "Y  Lil-Yber: On Duty");
            // What is saved keeps its old names, so nobody loses anything.
            Assert.AreEqual(1000, Wallet.Cash);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheTransitCenterTakesYouAnywhere()
        {
            var bus = The<BusStops>();
            CityHubs.Hub center = bus.Center;
            Assert.AreEqual("Lil-YATA Transit Center", center.name);
            Assert.Less(Vector2.Distance(Gps.Flat(center.stop), new(-482f, -408f)), 90f, "220 Pearl St");
            CollectionAssert.DoesNotContain(bus.Hubs, center);
            yield return StandAt(center.stop, center.StopFacing);
            Assert.AreEqual(center, bus.Here);
            Assert.AreEqual("E  Lil-YATA   $5", Hint);
            Quaternion turn = Quaternion.Euler(0f, center.StopFacing, 0f);
            Look("transit_front", center.stop + turn * new Vector3(0f, 1.8f, 8f), center.stop + Vector3.up * 1.6f);
            Look("transit_side", center.stop + turn * new Vector3(-9f, 2.6f, 12f), center.stop + Vector3.up * 2f);
            yield return Tap(Key.E);
            var menu = The<BusMenu>();
            Assert.IsTrue(menu.Open);
            Assert.AreEqual(bus.Hubs.Length, menu.Buttons.Count(b => b.interactable), "every neighborhood");
            int to = System.Array.FindIndex(bus.Hubs, h => h.name == "Ford Lake");
            menu.Buttons[to].onClick.Invoke();
            yield return MapToLoad();
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(995, Wallet.Cash);
            Assert.Less(Flat(Player.Current.position, bus.Hubs[to].stop), 60f);

            yield return ParkAt(center.car + Vector3.up * 0.2f, new(Mathf.Sin(center.carFacing * Mathf.Deg2Rad), Mathf.Cos(center.carFacing * Mathf.Deg2Rad)));
            Assert.AreEqual("E  Lil-YATA   $5", Hint, "also from the car");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheMapShowsThemAndRoutesToThem()
        {
            var gps = The<Gps>();
            CityMap.Place[] places = gps.Map.places;
            CityMap.Place[] gas = places.Where(p => p.kind == CityMap.PlaceKind.Gas).ToArray(), food = places.Where(p => p.kind == CityMap.PlaceKind.Diner).ToArray(), transit = places.Where(p => p.kind == CityMap.PlaceKind.Transit).ToArray(), clothes = places.Where(p => p.kind == CityMap.PlaceKind.Clothing).ToArray();
            Assert.AreEqual((5, 3, 1, 2), (gas.Length, food.Length, transit.Length, clothes.Length));
            CollectionAssert.AreEquivalent(new[] { "Lil-Drip", "Lil-Threads" }, clothes.Select(p => p.name));
            Assert.IsTrue(gas.All(p => p.name == "Lil-Fill"));
            CollectionAssert.AreEquivalent(new[] { "Lil-Bill's", "Lil-Squeeze", "Lil-Bomber" }, food.Select(p => p.name));
            var full = The<FullMap>();
            yield return Tap(Key.M);
            Assert.IsTrue(full.Open);
            PhotoOfScreen("screen_map_town");
            foreach (CityMap.Place p in gas.Concat(food).Concat(transit).Concat(clothes))
            {
                full.Tap(p.at + new Vector2(25f, -20f)); // almost
                Assert.AreEqual(p.at, gps.Waypoint, p.name);
                yield return null;
                Assert.IsNotNull(gps.Route, p.name);
            }
            yield return Tap(Key.M);

            var marks = The<PlaceMarks>();
            Assert.AreEqual(11, marks.Marks.Count());
            yield return PullUpAt(City.stations[4]);
            yield return null;
            Assert.IsTrue(marks.Marks.Any(m => m.place.kind == CityMap.PlaceKind.Gas && m.icon.gameObject.activeSelf), "on the minimap");
            yield return ParkAt(DepotTown, Vector2.right);
            Assert.AreEqual(0, marks.Marks.Count(m => m.place.kind == CityMap.PlaceKind.Gas && m.icon.gameObject.activeSelf));
            LeaveInTank(15f);
            yield return null;
            yield return null;
            Assert.AreEqual(1, marks.Marks.Count(m => m.place.kind == CityMap.PlaceKind.Gas && m.icon.gameObject.activeSelf), "low on gas the closest one shows at the edge");
        }
    }
}
