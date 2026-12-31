using System.Collections;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Travel;
using LilYpsi.UI;
using LilYpsi.Wayfinding;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LilYpsi.Tests
{
    /// <summary>Checks the Yber job in the real map: keys, card, beacon, passenger, minimap and pay.</summary>
    public class YpsiYberTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        MemoryWalletStore savings;
        protected override IWalletStore Savings => savings = new MemoryWalletStore(250); // a fresh one for every test

        static YberJobs Jobs => Object.FindAnyObjectByType<YberJobs>();
        static YberHud Hud => Object.FindAnyObjectByType<YberHud>();
        static Wallet Wallet => Object.FindAnyObjectByType<Wallet>();
        static Gps Gps => Object.FindAnyObjectByType<Gps>();
        static Minimap Mini => Object.FindAnyObjectByType<Minimap>();

        /// <summary>Always the same ride, on straight streets.</summary>
        class OneRide : IRideSource
        {
            public RideRequest ride;
            public event System.Action<RideRequest> GaveUp { add { } remove { } }
            public RideRequest Find(Vector3 driver) => ride;
            public bool Claim(RideRequest r) => true;
            public void Ended(RideRequest r, RideEnd how) { }
        }

        static void AlwaysTheSameRide()
        {
            CityRideSpots.Spot Closest(string area, Vector2 at) => Jobs.Spots.Where(s => s.area == area).OrderBy(s => Vector2.Distance(new Vector2(s.road.x, s.road.z), at)).First();
            var ride = new RideRequest { rider = "Maya", pickup = Closest("Depot Town", new(491f, -80f)), dropoff = Closest("Water Tower / EMU", new(-995f, 54f)) };
            ride.fare = RideRates.Fare(ride.Length);
            Jobs.Shift.Source = new OneRide { ride = ride };
        }

        IEnumerator Tap(Key key)
        {
            yield return Hold(0.1f, key);
            yield return Hold(0.2f);
        }

        IEnumerator Until(YberStage stage, float most)
        {
            float end = Time.time + most;
            while (Jobs.Shift.Stage != stage && Time.time < end) yield return null;
            Assert.AreEqual(stage, Jobs.Shift.Stage);
            yield return null;
        }

        // Along the road beside the curb, a bit at a time like a real car, so it does not count as a jump.
        IEnumerator BringCar(CityRideSpots.Spot spot, float before = 0f)
        {
            Vector3 right = spot.curb - spot.road;
            right.y = 0f;
            Quaternion facing = Quaternion.LookRotation(Vector3.Cross(right, Vector3.up));
            Vector3 goal = spot.road - facing * Vector3.forward * before + Vector3.up * 0.7f;
            RigidbodyInterpolation smooth = body.interpolation;
            body.interpolation = RigidbodyInterpolation.None; // it would hold the car back and then let it hop
            body.isKinematic = true;
            const float high = 60f; // over the hills and the river, or the car starts over
            foreach (Vector3 stage in new[] { body.position + Vector3.up * high, goal + Vector3.up * high, goal })
                while (body.position != stage)
                {
                    car.transform.position = body.position = Vector3.MoveTowards(body.position, stage, 15f);
                    yield return null;
                }
            car.transform.rotation = body.rotation = facing;
            yield return MapToLoad();
            body.isKinematic = false;
            body.interpolation = smooth;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            yield return Hold(0.5f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AWholeRideWithKeys()
        {
            YberJobs jobs = Jobs;
            AlwaysTheSameRide();
            Assert.AreEqual(250, Wallet.Cash, "the savings did not come back");
            Assert.IsFalse(Hud.CardOpen);
            yield return Tap(Key.F);
            Assert.AreEqual(YberStage.OffDuty, jobs.Shift.Stage);
            yield return Tap(Key.Y);
            Assert.AreEqual(YberStage.Searching, jobs.Shift.Stage);
            Assert.IsTrue(Hud.CardOpen);
            yield return Until(YberStage.OfferPending, 5f);
            RideRequest ride = jobs.Shift.Ride;
            yield return Hold(0.3f);
            StringAssert.Contains("Pickup: " + ride.pickup.area, Hud.Card);
            StringAssert.Contains("Drop-off: " + ride.dropoff.area, Hud.Card);
            StringAssert.Contains("$" + ride.fare, Hud.Card);
            Assert.AreNotEqual(ride.pickup.area, ride.dropoff.area);
            Assert.IsFalse(jobs.Beacon.gameObject.activeSelf);
            Assert.IsFalse(Mini.Pin.gameObject.activeSelf);
            PhotoOfScreen("yber_offer");
            RectTransform hint = (RectTransform)Object.FindAnyObjectByType<RaiseWhenNarrow>().transform;
            InWindow(412, 780, () => 
            {
                hint.SendMessage("LateUpdate");
                Canvas.ForceUpdateCanvases();
                Assert.Greater(hint.anchoredPosition.y, 210f, "the minimap covers the E hint");
                Photo("yber_offer_phone", null, 412, 780);
            });
            yield return null;

            yield return Tap(Key.F);
            Assert.AreEqual(YberStage.EnRouteToPickup, jobs.Shift.Stage);
            Assert.IsTrue(jobs.Beacon.gameObject.activeSelf);
            Assert.AreEqual(ride.pickup.road, jobs.Beacon.position);
            Assert.IsTrue(Mini.Pin.gameObject.activeSelf);
            Assert.AreEqual(1, GameObject.FindObjectsByType<Passenger>().Length);
            Assert.AreEqual(Wayfinding.Gps.Flat(ride.pickup.road), Gps.Goal);
            Assert.IsNotNull(Gps.Route);
            Assert.Less(Vector2.Distance(Gps.Route.points[^1], Wayfinding.Gps.Flat(ride.pickup.road)), 12f);
            yield return Hold(0.3f);
            Assert.Greater(Mini.Route.Pieces, 0, "no route on the minimap");
            Assert.AreEqual(jobs.WaypointColour, Mini.Route.color);
            StringAssert.Contains("Pick up Maya at Depot Town", Hud.Title);
            Color pickupColour = jobs.WaypointColour;
            PhotoOfScreen("yber_to_pickup");

            // A real approach for the last metres, with the pedals.
            yield return BringCar(ride.pickup, 14f);
            Assert.AreEqual(YberStage.EnRouteToPickup, jobs.Shift.Stage);
            Assert.IsTrue(jobs.Passenger.Visible);
            Assert.Less(Vector3.Distance(jobs.Passenger.transform.position, ride.pickup.curb), 0.6f);
            StringAssert.Contains("Stop inside the light", Hud.Card);
            PhotoOfScreen("yber_pickup");
            Press(Key.W);
            for (float end = Time.time + 5f; jobs.Away(ride.pickup.road) > 5f && Time.time < end;) yield return null;
            yield return Hold(1.5f, Key.Space);
            Press();
            for (float end = Time.time + 2f; !jobs.Shift.Boarding && Time.time < end;) yield return null;
            Assert.IsTrue(jobs.Shift.Boarding);
            yield return Hold(1f);
            PhotoOfScreen("yber_boarding");
            yield return Until(YberStage.PassengerOnBoard, 4f);
            Assert.AreEqual(ride.dropoff.road, jobs.Beacon.position);
            Assert.IsFalse(jobs.Passenger.Visible);
            Assert.AreNotEqual(pickupColour, jobs.WaypointColour);
            Assert.AreEqual(jobs.WaypointColour, Hud.TitleColour);
            Assert.AreEqual(jobs.WaypointColour, Gps.Colour);
            Assert.AreEqual(Wayfinding.Gps.Flat(ride.dropoff.road), Gps.Goal, "the GPS still goes to the pickup");
            StringAssert.Contains("Drop off Maya at " + ride.dropoff.area, Hud.Title);
            StringAssert.Contains("Maya is in the car", Hud.Toast);
            yield return Hold(0.3f);
            PhotoOfScreen("yber_passenger");
            Assert.AreEqual(250, Wallet.Cash);

            yield return BringCar(ride.dropoff);
            yield return Until(YberStage.Completed, 3f);
            yield return Hold(0.5f);
            Assert.IsNull(Gps.Route);
            Assert.That(Wallet.Cash - 250, Is.InRange(ride.fare, Mathf.CeilToInt(ride.fare * 1.3f) + 1));
            Assert.IsTrue(savings.TryLoad(out int saved));
            Assert.AreEqual(Wallet.Cash, saved);
            StringAssert.Contains("Ride done", Hud.Title);
            Assert.IsTrue(jobs.Passenger.Visible);
            Assert.IsFalse(jobs.Beacon.gameObject.activeSelf);
            PhotoOfScreen("yber_paid");
            yield return Until(YberStage.OfferPending, 11f);

            yield return Tap(Key.N);
            Assert.AreEqual(YberStage.Searching, jobs.Shift.Stage);
            yield return Tap(Key.Y);
            Assert.AreEqual(YberStage.OffDuty, jobs.Shift.Stage);
            yield return Hold(0.3f);
            Assert.IsFalse(Hud.CardOpen);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator OnlyDriversGoOnDutyAndTheButtonsWork()
        {
            var player = Object.FindAnyObjectByType<GetInAndOut>();
            yield return Tap(Key.E);
            Assert.IsTrue(player.Walking);
            yield return Tap(Key.Y);
            Assert.IsFalse(Jobs.Shift.OnDuty, "on duty on foot");
            Assert.IsFalse(Hud.Duty.interactable);
            yield return Tap(Key.E);
            yield return Hold(0.3f);
            Assert.IsFalse(player.Walking);
            Hud.Duty.onClick.Invoke();
            yield return Until(YberStage.OfferPending, 5f);
            Hud.AcceptButton.onClick.Invoke();
            Assert.AreEqual(YberStage.EnRouteToPickup, Jobs.Shift.Stage);
            Hud.RefuseButton.onClick.Invoke();
            Assert.AreEqual(YberStage.Searching, Jobs.Shift.Stage);
            Assert.IsFalse(Jobs.Beacon.gameObject.activeSelf);
            Assert.IsFalse(Jobs.Passenger.Visible);
            Assert.AreEqual(250, Wallet.Cash);
            Hud.Duty.onClick.Invoke();
            Assert.IsFalse(Jobs.Shift.OnDuty);
        }

        // Out of the car the ride waits, a crash costs a bit of the tip, and there is never a second request.
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator LeavingTheCarAndCrashingDoNotBreakARide()
        {
            YberJobs jobs = Jobs;
            AlwaysTheSameRide();
            Hud.Duty.onClick.Invoke();
            yield return Until(YberStage.OfferPending, 5f);
            Hud.AcceptButton.onClick.Invoke();
            var stages = new System.Collections.Generic.List<YberStage>();
            jobs.Shift.Changed += () => stages.Add(jobs.Shift.Stage);
            yield return BringCar(jobs.Shift.Ride.pickup);
            yield return Until(YberStage.PassengerOnBoard, 6f);
            RideRequest ride = jobs.Shift.Ride;

            yield return Tap(Key.E);
            Assert.IsTrue(Object.FindAnyObjectByType<GetInAndOut>().Walking);
            yield return Hold(8f);
            StringAssert.Contains(YberHud.GetBack, Hud.Card);
            Assert.AreEqual(YberStage.PassengerOnBoard, jobs.Shift.Stage);
            Assert.IsFalse(Hud.AcceptButton.gameObject.activeSelf);
            StringAssert.DoesNotContain("Looking", Hud.Card);
            PhotoOfScreen("yber_get_back");
            yield return Tap(Key.E);
            yield return Hold(0.3f);
            StringAssert.Contains("Drop off", Hud.Title);
            Assert.AreSame(ride, jobs.Shift.Ride);

            // Into a wall that is suddenly there.
            int tip = jobs.Shift.TipSoFar;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(body.position + car.transform.forward * 9f, car.transform.rotation);
            wall.transform.localScale = new Vector3(8f, 6f, 1f);
            body.linearVelocity = car.transform.forward * 12f;
            yield return Hold(1f);
            Assert.Less(jobs.Shift.Smooth, 1f, "did not feel the crash");
            Assert.Less(jobs.Shift.TipSoFar, tip);
            StringAssert.Contains("Tip down to", Hud.Toast);
            PhotoOfScreen("yber_crash");
            Object.Destroy(wall);

            Assert.IsFalse(stages.Contains(YberStage.OfferPending) || stages.Contains(YberStage.Searching), string.Join(", ", stages));
            yield return Tap(Key.Y); // off duty has to wait
            Assert.AreEqual(YberStage.PassengerOnBoard, jobs.Shift.Stage);
            yield return Tap(Key.N);
            Assert.AreEqual(YberStage.Searching, jobs.Shift.Stage);
            Assert.IsNull(jobs.Shift.Ride);
            Assert.IsNull(Gps.Route);
            Assert.IsFalse(jobs.Beacon.gameObject.activeSelf);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheBusIsNoShortcutForAPassenger()
        {
            AlwaysTheSameRide();
            Hud.Duty.onClick.Invoke();
            yield return Until(YberStage.OfferPending, 5f);
            Hud.AcceptButton.onClick.Invoke();
            yield return BringCar(Jobs.Shift.Ride.pickup);
            yield return Until(YberStage.PassengerOnBoard, 6f);
            var bus = Object.FindAnyObjectByType<BusStops>();
            bus.Go(bus.Hubs.First(h => Vector3.Distance(h.car, car.transform.position) > 400f), false);
            yield return MapToLoad();
            yield return Hold(0.3f);
            Assert.AreEqual(YberStage.Searching, Jobs.Shift.Stage);
            Assert.AreEqual(250, Wallet.Cash);
            StringAssert.Contains("Ride over", Hud.Title);
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator EveryPickupSpotIsAClearCurb()
        {
            var bus = Object.FindAnyObjectByType<BusStops>();
            Assert.AreEqual(45, Jobs.Spots.Length);
            foreach (CityHubs.Hub hub in bus.Hubs)
            {
                bus.Go(hub, false);
                yield return MapToLoad();
                yield return Hold(0.2f);
                CityRideSpots.Spot[] spots = Jobs.Spots.Where(s => s.area == hub.name).ToArray();
                Assert.AreEqual(5, spots.Length, hub.name);
                foreach (CityRideSpots.Spot spot in spots)
                {
                    string where = $"{hub.name} {spot.road}";
                    RaycastHit road = SurfaceAt(new Vector2(spot.road.x, spot.road.z));
                    Assert.AreEqual("Roads", road.collider.name, where);
                    Assert.AreEqual(road.point.y, spot.road.y, 0.3f, where);
                    Assert.IsFalse(Physics.CheckBox(spot.road + Vector3.up * 1.4f, new Vector3(1.2f, 0.7f, 1.2f)), where + ": no room for a car");
                    Assert.IsFalse(Physics.CheckCapsule(spot.curb + Vector3.up * 0.7f, spot.curb + Vector3.up * 1.5f, 0.3f), where + ": no room to stand");
                    Assert.AreNotEqual("Roads", SurfaceAt(new Vector2(spot.curb.x, spot.curb.z)).collider.name, where + ": waits on the road");
                }
            }
        }

        [Test]
        public void AiRidesGoSomewhereElseAndPayByDistance()
        {
            var rides = new AiRides(Jobs.Spots, 7, Gps.RoadDistance);
            var pickups = new System.Collections.Generic.List<float>();
            var fares = new System.Collections.Generic.List<int>();
            Vector3 driver = car.transform.position;
            for (int i = 0; i < 200; i++)
            {
                RideRequest ride = rides.Find(driver);
                float away = Gps.RoadDistance(driver, ride.pickup.road);
                pickups.Add(away);
                Assert.AreEqual(Gps.RoadDistance(ride.pickup.road, ride.dropoff.road), ride.road, 1f);
                Assert.IsNotEmpty(ride.pickup.street);
                Assert.AreNotEqual(ride.pickup.area, ride.dropoff.area);
                Assert.Greater(ride.Length, 500f);
                Assert.AreEqual(RideRates.Fare(ride.Length), ride.fare);
                fares.Add(ride.fare);
                driver = ride.dropoff.road;
            }
            float[] sorted = pickups.OrderBy(p => p).ToArray();
            Debug.Log($"[Yber] pickups {sorted[0]:F0} m, middle {sorted[100]:F0} m, nine of ten below {sorted[180]:F0} m, farthest {sorted[^1]:F0} m");
            Assert.Less(sorted[100], 1000f, "most riders should be close by");
            Assert.Less(sorted[180], 2200f);

            // The first rides of a shift are easy ones, wherever it starts.
            for (int seed = 0; seed < 40; seed++)
            {
                var first = new AiRides(Jobs.Spots, seed, Gps.RoadDistance).Find(car.transform.position);
                Assert.Less(Gps.RoadDistance(car.transform.position, first.pickup.road), 1700f);
            }
            Debug.Log($"[Yber] 200 fares: ${fares.Min()} to ${fares.Max()}, middle ${fares.OrderBy(f => f).ElementAt(100)}");
        }
    }

    /// <summary>Checks that the neighborhood picker fits every window.</summary>
    public class YpsiPickerSizeTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override bool KeepPicker => true;
        protected override IWalletStore Savings => new MemoryWalletStore(1234);

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator NoCardIsCutOffInAnyWindow()
        {
            var picker = Object.FindAnyObjectByType<SpawnPicker>();
            Assert.IsTrue(picker.Open);
            foreach ((int w, int h) in new[] { (1920, 1080), (2560, 1080), (1280, 720), (960, 600), (1024, 768), (800, 900), (600, 800), (412, 780), (346, 892), (320, 568), (780, 360) })
            {
                InWindow(w, h, () =>
                {
                    foreach (RectTransform part in picker.Buttons.Select(b => (RectTransform)b.transform).Append(Part("Title")).Append(Part("Start")).Append(Part("Credits")))
                    {
                        var corners = new Vector3[4];
                        part.GetWorldCorners(corners);
                        foreach (Vector3 corner in corners)
                        {
                            Vector3 p = Camera.main.WorldToViewportPoint(corner);
                            Assert.IsTrue(p.x > 0f && p.x < 1f && p.y > 0f && p.y < 1f, $"{part.name} is cut off at {w} x {h}: {p}");
                        }
                    }
                    Rect[] cards = picker.Buttons.Select(b => { var r = (RectTransform)b.transform; return new Rect(r.anchoredPosition - Vector2.up * r.sizeDelta.y, r.sizeDelta); }).ToArray();
                    for (int i = 0; i < cards.Length; i++)
                        for (int j = 0; j < i; j++) Assert.IsFalse(cards[i].Overlaps(cards[j]), $"cards on top of each other at {w} x {h}");
                    foreach (Text line in picker.GetComponentsInChildren<Text>())
                        if (line.horizontalOverflow == HorizontalWrapMode.Wrap) Assert.LessOrEqual(line.preferredHeight, line.rectTransform.rect.height + 1f, $"{line.name} is too long at {w} x {h}");
                    Photo($"picker_{w}x{h}", null, w, h);
                });
                yield return null;
            }
            StringAssert.Contains("$1,234", Part("Start").GetComponent<Text>().text);

            RectTransform Part(string name) => picker.GetComponentsInChildren<RectTransform>().First(t => t.name == name);
        }
    }
}
