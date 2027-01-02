using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Town;
using LilYpsi.Travel;
using LilYpsi.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LilYpsi.Tests
{
    /// <summary>Checks the buttons on the screen, on a pretend phone: when they show, what they do, and that nothing covers anything.</summary>
    public class YpsiTouchTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override bool OnPhone => true;

        // Phones on their side, a small one first, and tablets.
        static readonly (int w, int h)[] Phones = { (568, 320), (640, 360), (667, 375), (780, 360), (844, 390), (932, 430), (1024, 768), (1180, 820) };

        static TouchControls Touch => Object.FindAnyObjectByType<TouchControls>();
        static GetInAndOut Player => Object.FindAnyObjectByType<GetInAndOut>();
        static SettingsMenu Settings => Object.FindAnyObjectByType<SettingsMenu>();

        static PointerEventData Finger(Component on, Vector2 move = default) => new(EventSystem.current) { position = (Vector2)on.transform.position + move, delta = move, pointerId = 1 };
        static void Down(Component on) => ExecuteEvents.Execute(on.gameObject, Finger(on), ExecuteEvents.pointerDownHandler);
        static void Up(Component on) => ExecuteEvents.Execute(on.gameObject, Finger(on), ExecuteEvents.pointerUpHandler);

        static IEnumerator Tap(Component on)
        {
            Down(on);
            yield return new WaitForSeconds(0.1f);
            Up(on);
            yield return new WaitForSeconds(0.3f);
        }

        // Pushes the stick, 1 is all the way.
        static void Push(Vector2 way)
        {
            OnScreenStick stick = Touch.Stick;
            Transform ring = stick.transform.parent;
            Down(stick);
            var finger = new PointerEventData(EventSystem.current) { pointerId = 1, position = ring.TransformPoint(((RectTransform)ring).rect.center + way * stick.movementRange) };
            ExecuteEvents.Execute(stick.gameObject, finger, ExecuteEvents.dragHandler);
        }

        // A finger on the steering pads. x is from -1, the left edge, to 1.
        static PointerEventData Thumb(float x, int id = 2)
        {
            var area = (RectTransform)Touch.Pads.transform;
            return new PointerEventData(EventSystem.current) { pointerId = id, position = area.TransformPoint(area.rect.center + Vector2.right * (x * area.rect.width / 2f)) };
        }

        static void ThumbDown(float x) => ExecuteEvents.Execute(Touch.Pads.gameObject, Thumb(x), ExecuteEvents.pointerDownHandler);
        static void ThumbTo(float x) => ExecuteEvents.Execute(Touch.Pads.gameObject, Thumb(x), ExecuteEvents.dragHandler);
        static void ThumbUp() => ExecuteEvents.Execute(Touch.Pads.gameObject, Thumb(0f), ExecuteEvents.pointerUpHandler);
        // Right is positive, in degrees.
        float Wheel => Vector3.SignedAngle(car.transform.right, car.transform.Find("Wheel_FL").right, car.transform.up);

        [UnityTest]
        public IEnumerator PedalsOnlyWhileDriving()
        {
            Assert.AreEqual(QualityPreset.Performance, GameSettings.Quality);
            Assert.IsTrue(Touch.Visible);
            Assert.IsTrue(Touch.PedalsVisible);
            Assert.AreEqual("Exit", Touch.UseWord);
            Assert.IsTrue(Touch.Pads.isActiveAndEnabled && Touch.Handbrake.isActiveAndEnabled);
            Assert.IsFalse(Touch.StickVisible || Touch.Jump.isActiveAndEnabled);
            yield return Tap(Touch.Use);
            Assert.IsTrue(Player.Walking);
            Assert.IsTrue(Touch.Visible);
            Assert.IsFalse(Touch.PedalsVisible);
            Assert.IsFalse(Touch.Pads.isActiveAndEnabled);
            Assert.IsTrue(Touch.Jump.isActiveAndEnabled);
            Assert.IsTrue(Touch.Stick.isActiveAndEnabled && Touch.Look.isActiveAndEnabled && Touch.Use.isActiveAndEnabled && Touch.Yber.isActiveAndEnabled);
            Assert.AreEqual("Enter", Touch.UseWord);
            yield return Tap(Touch.Use);
            Assert.IsFalse(Player.Walking);
            Assert.IsTrue(Touch.PedalsVisible);
        }

        [UnityTest]
        public IEnumerator HiddenInMenusAndWhenTurnedOff()
        {
            Settings.Gear.onClick.Invoke();
            yield return null;
            Assert.IsTrue(Settings.Open);
            Assert.IsFalse(Touch.Visible);
            Settings.Buttons[3].onClick.Invoke();
            Settings.CloseButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(GameSettings.TouchControls);
            Assert.IsFalse(Touch.Visible);
            GameSettings.TouchControls = true;
            yield return null;
            Assert.IsTrue(Touch.Visible && Touch.PedalsVisible);
        }

        [UnityTest]
        public IEnumerator DrivesBrakesAndReverses()
        {
            Vector3 from = body.position;
            Down(Touch.Gas);
            yield return new WaitForSeconds(1.5f);
            ThumbDown(0.5f); // both thumbs at once
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(Vector3.Distance(from, body.position), 6f);
            Assert.Greater(Wheel, 3f, "did not steer right");
            ThumbUp();
            Up(Touch.Gas);
            Down(Touch.Brake);
            yield return new WaitForSeconds(4f);
            Assert.Less(car.ForwardSpeed, -1f, "did not brake and then reverse");
            Up(Touch.Brake);
        }

        [UnityTest]
        public IEnumerator AThumbSlidesFromLeftToRight()
        {
            ThumbDown(-0.5f);
            yield return new WaitForSeconds(0.08f);
            float early = Wheel;
            yield return new WaitForSeconds(0.8f);
            Assert.Less(Wheel, -15f, "did not steer left");
            Assert.Greater(early, Wheel * 0.6f, "full lock at once");
            Down(Touch.Gas); // another finger changes nothing
            ThumbTo(0.4f);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(1, Touch.Pads.Way);
            Assert.Greater(Wheel, 5f, "lost the thumb while sliding");
            ThumbTo(1.6f); // off the pads, but still down
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(1, Touch.Pads.Way);
            Assert.Greater(Controls.Gas.ReadValue<float>(), 0.9f);
            ThumbUp();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, Wheel, 1.5f, "the wheels did not go back to the middle");
            Up(Touch.Gas);
        }

        // At speed a pad that is held all the way must not spin the car, and afterwards it goes straight on.
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator FullSteeringAtSpeedDoesNotSpinTheCar()
        {
            var bus = Object.FindAnyObjectByType<BusStops>();
            bus.Go(bus.Hubs.First(h => h.name == "Willow Run Airport"), false);
            yield return MapToLoad();
            body.isKinematic = false;
            foreach (float speed in new[] { 12f, 22f })
            {
                // Over the runway, with a floor of our own, so nothing is in the way.
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.position = body.position + Vector3.up * 40f;
                floor.transform.localScale = new Vector3(600f, 1f, 600f);
                Vector3 before = body.position;
                body.position = floor.transform.position + Vector3.up * 1.2f;
                yield return new WaitForSeconds(0.8f);
                body.linearVelocity = car.transform.forward * speed;
                Down(Touch.Gas);
                ThumbDown(0.6f);
                float worst = 0f;
                for (float end = Time.time + 2.5f; Time.time < end;)
                {
                    yield return null;
                    Vector3 way = body.linearVelocity;
                    way.y = 0f;
                    worst = Mathf.Max(worst, Vector3.Angle(way, car.transform.forward));
                }
                Assert.Less(worst, 14f, $"slides at {speed} m/s");
                Assert.Greater(body.angularVelocity.y, 0.08f, "does not turn");
                ThumbUp();
                yield return new WaitForSeconds(0.7f);
                Assert.AreEqual(0f, body.angularVelocity.y, 0.05f, "does not go straight again");
                Up(Touch.Gas);
                Debug.Log($"[Touch] {speed} m/s: slides {worst:F1} degrees at most");
                Object.Destroy(floor);
                body.position = before;
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                yield return new WaitForSeconds(0.5f);
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ThumbsCanSlideTheCarAround()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = body.position + Vector3.up * 60f;
            floor.transform.localScale = new Vector3(400f, 1f, 400f);
            body.position = floor.transform.position + Vector3.up * 1.2f;
            yield return new WaitForSeconds(0.8f);
            body.linearVelocity = car.transform.forward * 16f;
            float yaw = car.transform.eulerAngles.y;
            ThumbDown(0.6f);
            Down(Touch.Handbrake);
            yield return new WaitForSeconds(0.7f);
            Assert.IsTrue(car.Sliding);
            float turned = Mathf.DeltaAngle(yaw, car.transform.eulerAngles.y);
            Debug.Log($"[Touch] handbrake slide: {turned:F0} degrees in 0.7 s");
            Assert.Greater(turned, 55f);
            Up(Touch.Handbrake);
            ThumbUp();
            Down(Touch.Gas);
            yield return new WaitForSeconds(1.2f);
            Assert.IsFalse(car.Sliding);
            Assert.Greater(car.ForwardSpeed, 7f);
            Up(Touch.Gas);
        }

        [UnityTest]
        public IEnumerator TheStickSteersWhenChosenInSettings()
        {
            Settings.Gear.onClick.Invoke();
            Settings.Buttons[5].onClick.Invoke();
            Settings.Sensitivity.value = 130f;
            Settings.CloseButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.AreEqual(SteeringStyle.Thumbstick, GameSettings.Steering);
            Assert.AreEqual(130, GameSettings.SteeringSensitivity);
            Assert.IsTrue(Touch.StickVisible);
            Assert.IsFalse(Touch.Pads.isActiveAndEnabled);
            Push(Vector2.right * 0.4f);
            yield return new WaitForSeconds(0.8f);
            float little = Wheel;
            Push(Vector2.right);
            yield return new WaitForSeconds(0.8f);
            Assert.That(little, Is.InRange(1f, Wheel * 0.6f));
            Up(Touch.Stick);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(0f, Wheel, 1.5f);
        }

        [UnityTest]
        public IEnumerator TheHandbrakeStopsAndTheJumpButtonJumps()
        {
            Down(Touch.Gas);
            yield return new WaitForSeconds(2f);
            Up(Touch.Gas);
            Assert.Greater(car.ForwardSpeed, 5f);
            Down(Touch.Handbrake);
            yield return new WaitForSeconds(2.5f);
            Assert.AreEqual(0f, car.ForwardSpeed, 0.3f);
            Up(Touch.Handbrake);
            yield return new WaitForSeconds(0.3f);
            yield return Tap(Touch.Use);
            Assert.IsTrue(Player.Walking);
            yield return new WaitForSeconds(0.5f);
            Transform person = Player.Current;
            float ground = person.position.y, top = ground;
            Down(Touch.Jump);
            for (float end = Time.time + 0.7f; Time.time < end;) { yield return null; top = Mathf.Max(top, person.position.y); }
            Up(Touch.Jump);
            Assert.Greater(top - ground, 0.5f, "did not jump");
            yield return new WaitForSeconds(0.5f);
            foreach ((int w, int h) in Phones)
                InWindow(w, h, () =>
                {
                    Apart(new[] { "Jump", "E", "Y", "Stick", "Minimap", "Row", "Cash", "Yber duty", "Clock", "Gear", "Gauge", "Health", "Attack", "Swap", "Chat button" }, $"on foot at {w} x {h}");
                    Photo($"touch_walk_{w}x{h}", null, w, h);
                });
        }

        /// <summary>A long street name stays away from the Chat button, and a short message from the clock.</summary>
        [UnityTest]
        public IEnumerator LongNamesAndMessagesCoverNothing([Values(false, true)] bool walking)
        {
            if (walking) yield return Tap(Touch.Use);
            string[] parts = { "Row", "Toast", "Chat button", "Clock", "Cash", "Gear", "Yber duty", "Health", "Minimap" };
            Object.FindAnyObjectByType<YberHud>().Tell("You are not close enough to the door. Walk up to it first", false);
            yield return null;
            Text street = Find("Street").GetComponent<Text>();
            (int, int)[] sizes = Phones.Concat(new[] { (390, 844), (360, 640), (430, 932), (320, 568), (768, 1024) }).ToArray();
            string before = street.text;
            foreach ((int w, int h) in sizes)
                InWindow(w, h, () =>
                {
                    street.text = "North Martin Luther King Junior Boulevard";
                    Canvas.ForceUpdateCanvases();
                    foreach (PlaceNames names in Object.FindObjectsByType<PlaceNames>()) names.SendMessage("LateUpdate");
                    Canvas.ForceUpdateCanvases();
                    Apart(walking ? parts.Concat(new[] { "Jump", "E", "Y", "Stick" }).ToArray() : parts.Append("E").ToArray(), $"at {w} x {h}");
                    Photo($"long_{(walking ? "walk" : "drive")}_{w}x{h}", null, w, h);
                });
            street.text = before;
        }

        /// <summary>Hit, the pistol, Fire and Reload with thumbs, also on a phone that stands upright.</summary>
        [UnityTest]
        public IEnumerator FightsWithThumbs()
        {
            var buttons = Object.FindAnyObjectByType<CombatButtons>();
            var combat = Object.FindAnyObjectByType<Combat.PlayerCombat>();
            Assert.IsFalse(buttons.Attack.gameObject.activeSelf, "not in the car");
            yield return Tap(Touch.Use);
            int swings = 0;
            combat.Swung += _ => swings++;
            Assert.AreEqual("Hit", buttons.AttackWord);
            Assert.IsFalse(buttons.Reload.gameObject.activeSelf);
            yield return Tap(buttons.Attack);
            Assert.AreEqual(1, swings);
            yield return new WaitForSeconds(0.5f);
            yield return Tap(buttons.Swap);
            Assert.IsTrue(combat.Armed);
            yield return Tap(buttons.Attack);
            Assert.AreEqual(11, combat.Pistol.Loaded);
            StringAssert.Contains("11/48", buttons.ReloadWord);
            string[] parts = { "Jump", "E", "Y", "Stick", "Minimap", "Row", "Cash", "Yber duty", "Clock", "Gear", "Gauge", "Health", "Attack", "Swap", "Reload", "Chat button", "Wanted stars" };
            foreach ((int w, int h) in Phones.Concat(new[] { (390, 844), (360, 640), (430, 932) }))
                InWindow(w, h, () =>
                {
                    Apart(parts, $"with the pistol at {w} x {h}");
                    Photo($"fight_phone_{w}x{h}", null, w, h);
                });
            yield return Tap(buttons.Reload);
            Assert.IsTrue(combat.Pistol.Reloading);
            yield return Tap(buttons.Swap);
            Assert.IsFalse(combat.Armed);
            yield return Tap(Touch.Use);
            Assert.IsFalse(buttons.Attack.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator LetsGoOfEverythingWhenAMenuOpens()
        {
            Down(Touch.Gas);
            ThumbDown(0.5f);
            yield return new WaitForSeconds(0.5f);
            Settings.Gear.onClick.Invoke();
            yield return new WaitForSeconds(0.2f);
            Settings.CloseButton.onClick.Invoke();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0f, Controls.Gas.ReadValue<float>());
            Assert.AreEqual(0f, Controls.Steer.ReadValue<float>());
            Assert.AreEqual(0, Touch.Pads.Way);
        }

        [UnityTest]
        public IEnumerator WalksRunsAndLooks()
        {
            yield return Tap(Touch.Use);
            var person = Object.FindAnyObjectByType<WalkingPerson>();
            float yaw = person.transform.eulerAngles.y;
            PointerEventData finger = Finger(Touch.Look, new Vector2(-Screen.height / 2f, 0f));
            ExecuteEvents.Execute(Touch.Look.gameObject, finger, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(Touch.Look.gameObject, finger, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(Touch.Look.gameObject, finger, ExecuteEvents.pointerUpHandler);
            yield return null;
            yield return null;
            Assert.AreEqual(-85f, Mathf.DeltaAngle(yaw, person.transform.eulerAngles.y), 3f);

            Vector3 from = person.transform.position;
            Push(Vector2.up * 0.7f);
            yield return new WaitForSeconds(0.8f);
            Assert.IsFalse(Controls.Running);
            Assert.Greater(Vector3.Dot(person.transform.position - from, person.transform.forward), 0.5f);
            Push(Vector2.up);
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(Controls.Running);
            Up(Touch.Stick);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0f, Controls.Walk.ReadValue<float>());
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator NothingCoversAnythingOnAPhone()
        {
            var jobs = Object.FindAnyObjectByType<YberJobs>();
            yield return Tap(Touch.Yber);
            Assert.IsTrue(jobs.Shift.OnDuty);
            for (float end = Time.time + 12f; jobs.Shift.Stage != YberStage.OfferPending && Time.time < end;) yield return null;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(YberStage.OfferPending, jobs.Shift.Stage);
            string[] parts = { "Gas", "Brake", "Handbrake", "E", "Y", "Steering pads", "Minimap", "Turn banner", "Row", "Cash", "Yber duty", "Clock", "Gear", "Yber card", "Gauge" };
            Object.FindAnyObjectByType<Wayfinding.Gps>().SetWaypoint(new Vector2(-600f, -500f));
            yield return new WaitForSeconds(0.3f);
            foreach ((int w, int h) in Phones)
                InWindow(w, h, () =>
                {
                    Apart(parts, $"at {w} x {h}");
                    Inside(Find("Accept"), Find("Yber card"));
                    Inside(Find("Refuse"), Find("Yber card"));
                    Photo($"touch_{w}x{h}", null, w, h);
                });
            Object.FindAnyObjectByType<YberHud>().AcceptButton.onClick.Invoke();
            Assert.AreEqual(YberStage.EnRouteToPickup, jobs.Shift.Stage);
        }

        /// <summary>A thumb pumps gas, buys a can, pours it and orders food, and nothing of that covers anything.</summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator GasAndFoodWorkWithThumbs()
        {
            var fuel = Object.FindAnyObjectByType<FuelManager>();
            var wallet = Object.FindAnyObjectByType<Wallet>();
            CityPlaces.Station s = fuel.City.stations[1];
            Assert.IsFalse(Touch.GasCan.gameObject.activeSelf, "only when it is of use");
            Vector3 at = s.middle + Quaternion.Euler(0f, s.facing, 0f) * new Vector3(0f, 0.3f, 2.85f);
            streamer.Jump(new MapManifest.Spot { x = at.x, y = at.y, z = at.z, facing = s.facing + 90f });
            yield return MapToLoad();
            fuel.Tank.Burn(240f, 1f, 45f, 45f);
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual("Pump", Touch.UseWord);
            string[] driving = { "Gas", "Brake", "Handbrake", "E", "Y", "G", "Steering pads", "Minimap", "Row", "Cash", "Yber duty", "Clock", "Gear", "Gauge" };
            Down(Touch.Use);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(fuel.Pumping);
            Object.FindAnyObjectByType<Wayfinding.Gps>().SetWaypoint(new Vector2(-600f, -500f));
            yield return new WaitForSeconds(0.2f);
            foreach ((int w, int h) in Phones)
                InWindow(w, h, () => { Apart(driving.Concat(new[] { "Turn banner", "Pump bar" }).ToArray(), $"at the pump at {w} x {h}"); Photo($"pump_phone_{w}x{h}", null, w, h); });
            Up(Touch.Use);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(fuel.Pumping);
            int cash = wallet.Cash;
            Assert.Less(cash, 100);
            yield return Tap(Touch.GasCan);
            Assert.AreEqual((1, cash - FuelManager.CanPrice), (fuel.Cans, wallet.Cash));
            Object.FindAnyObjectByType<GaugeHud>().Button.onClick.Invoke(); // the gauge does the same
            Assert.AreEqual((2, cash - 2 * FuelManager.CanPrice), (fuel.Cans, wallet.Cash));

            var diners = Object.FindAnyObjectByType<DinerManager>();
            CityPlaces.Diner d = diners.Diners[2];
            streamer.Jump(new MapManifest.Spot { x = d.bay.x, y = d.bay.y, z = d.bay.z, facing = d.facing + 90f });
            yield return MapToLoad();
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual("Eat", Touch.UseWord);
            yield return Tap(Touch.Use);
            var menu = Object.FindAnyObjectByType<DinerMenu>();
            Assert.IsTrue(menu.Open);
            Assert.IsFalse(Touch.Visible, "no pedals over a menu");
            foreach ((int w, int h) in Phones.Append((390, 844)))
                InWindow(w, h, () =>
                {
                    string where = $"diner menu at {w} x {h}";
                    var panel = (RectTransform)menu.Buttons[0].transform.parent;
                    OnScreen(panel, where);
                    RectTransform[] rows = menu.Buttons.Select(b => (RectTransform)b.transform).Append((RectTransform)menu.CloseButton.transform).ToArray();
                    foreach (RectTransform row in rows) Inside(row, panel);
                    for (int i = 0; i < rows.Length; i++)
                        for (int j = 0; j < i; j++) Assert.IsFalse(Place(rows[i]).Overlaps(Place(rows[j])), where);
                    Photo($"food_phone_{w}x{h}", null, w, h);
                });
            cash = wallet.Cash;
            menu.Buttons[1].onClick.Invoke();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(cash - 10, wallet.Cash);
            Assert.IsTrue(Touch.Visible && Touch.PedalsVisible);
        }

        /// <summary>A thumb robs a house, and nothing about crime covers a button or the map.</summary>
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator CrimeWorksWithThumbs()
        {
            var crime = Object.FindAnyObjectByType<CrimeManager>();
            var wanted = Object.FindAnyObjectByType<WantedManager>();
            var jail = Object.FindAnyObjectByType<JailManager>();
            crime.Heist.Dice = () => 0.99f;
            HouseVisits visits = crime.Visits;
            string[] always = { "E", "Y", "Jump", "Minimap", "Row", "Cash", "Yber duty", "Clock", "Gear", "Gauge" };
            (int, int)[] both = Phones.Concat(new[] { (390, 844), (360, 640), (430, 932) }).ToArray();
            Vector3 door = crime.City.houses.First(h => h.area == "Historic East Side").door;
            Player.WalkFrom(door, 0f);
            streamer.JumpOnFoot(new MapManifest.Spot { x = door.x + 15f, y = door.y + 1f, z = door.z }, door + Vector3.up * 0.05f, 0f);
            yield return MapToLoad();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual("Enter", Touch.UseWord);
            yield return Thumb();
            for (float end = Time.time + 3f; (!visits.Inside || visits.Fading) && Time.time < end;) yield return null;
            Assert.IsTrue(visits.Inside, "the button opens the door");
            for (int i = visits.Room.loot.Length - 1; i >= 0; i--)
            {
                Player.WalkFrom(visits.Room.transform.TransformPoint(visits.Room.loot[i].at), 0f);
                yield return new WaitForSeconds(0.3f);
                yield return null; // taking the pictures was one very long frame
                yield return null;
                Assert.AreEqual("Grab", Touch.UseWord, $"thing {i}, {visits.AtLoot}, {visits.Inside}, {visits.Room?.transform.InverseTransformPoint(Player.Current.position)} wanted {visits.Room?.loot[i].at}");
                // With the longest words there are, and right after the alarm, when there is the most on the screen.
                if (i == visits.Room.loot.Length - 2 || visits.Room.loot[i].kind == LootKind.Safe)
                    foreach ((int w, int h) in both)
                        InWindow(w, h, () => { Apart(always.Append("House clock").ToArray(), $"in a house at {w} x {h}"); Words($"in a house at {w} x {h}"); Photo($"house_phone{i}_{w}x{h}", null, w, h); });
                yield return Thumb();
                Assert.IsTrue(crime.Heist[i].taken);
                if (visits.Room.loot[i].kind != LootKind.Safe) continue;
                yield return new WaitForSeconds(0.3f);
                foreach ((int w, int h) in Phones)
                    InWindow(w, h, () => { Apart(always.Concat(new[] { "House clock", "Wanted stars", "Crime banner", "Change" }).ToArray(), $"with the alarm at {w} x {h}"); Photo($"alarm_phone_{w}x{h}", null, w, h); });
            }
            Player.WalkFrom(visits.Room.transform.TransformPoint(new Vector3(0f, 0.05f, 0.7f)), 180f);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual("Exit", Touch.UseWord);
            foreach ((int w, int h) in both) InWindow(w, h, () => Words($"at the way out at {w} x {h}"));
            yield return Thumb();
            for (float end = Time.time + 3f; (visits.Inside || visits.Fading) && Time.time < end;) yield return null;
            Assert.IsFalse(visits.Inside);
            Assert.Greater(crime.HotGoods, 0);
            Assert.AreEqual(2, wanted.Stars);
            yield return new WaitForSeconds(0.3f);
            foreach ((int w, int h) in Phones)
                InWindow(w, h, () => { Apart(always.Concat(new[] { "Wanted stars", "Hot goods", "Crime banner", "Change" }).ToArray(), $"at {w} x {h}"); Photo($"crime_phone_{w}x{h}", null, w, h); });

            IEnumerator Thumb()
            {
                Down(Touch.Use);
                yield return new WaitForSeconds(0.1f);
                Up(Touch.Use);
                yield return new WaitForSeconds(0.1f);
            }
            // The words of the prompt, only as big as they are, against everything a thumb needs.
            void Words(string where)
            {
                Text hint = Find("Hint").GetComponent<Text>();
                hint.SendMessage("LateUpdate");
                Rect r = hint.rectTransform.rect, all = Place(hint.rectTransform);
                var size = new Vector2(all.width * Mathf.Min(hint.preferredWidth / r.width, 1f), all.height * Mathf.Min(hint.preferredHeight / r.height, 1f));
                var at = new Rect(all.center - size / 2f, size);
                foreach (string name in new[] { "E", "Jump", "Stick", "Chat button", "Chat log", "House clock", "Minimap", "Attack" })
                    Assert.IsFalse(at.Overlaps(Place(Find(name))), $"{name} covers '{hint.text}' {where}");
            }

            jail.Arrest(3);
            for (float end = Time.time + 6f; jail.Arriving && Time.time < end;) yield return null;
            yield return MapToLoad();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual("Bail", Touch.UseWord);
            foreach ((int w, int h) in Phones)
                InWindow(w, h, () => { Apart(always.Append("Crime card").Append("Stick").ToArray(), $"in jail at {w} x {h}"); Inside(Find("Crime button"), Find("Crime card")); Photo($"jail_phone_{w}x{h}", null, w, h); });
            Player.WalkFrom(jail.InLot(JailManager.WayOut, 0f, -JailManager.HalfDeep - 3f), 0f);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(Custody.OnTheRun, jail.State);
            jail.Sentence.Tick(JailSentence.HeadStart); // now the police know
            yield return null;
            foreach ((int w, int h) in Phones)
                InWindow(w, h, () => { Apart(always.Concat(new[] { "Crime card", "Stick", "Wanted stars", "Crime banner" }).ToArray(), $"on the run at {w} x {h}"); Photo($"run_phone_{w}x{h}", null, w, h); });
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator MenusFitOnAPhone([Values] bool fingers)
        {
            GameSettings.TouchControls = fingers;
            Settings.Show();
            yield return null;
            foreach ((int w, int h) in Phones.Append((390, 844)))
                InWindow(w, h, () =>
                {
                    OnScreen(Find("Box"), $"settings at {w} x {h}");
                    Photo($"settings_{w}x{h}_{fingers}", null, w, h);
                });
            Settings.CloseButton.onClick.Invoke();

            var bus = Object.FindAnyObjectByType<BusStops>();
            CityHubs.Hub hub = bus.Hubs[0];
            bus.Go(hub, false);
            yield return MapToLoad();
            body.position = hub.bay + Vector3.up * 0.7f;
            yield return new WaitForSeconds(0.6f);
            var menu = Object.FindAnyObjectByType<BusMenu>();
            menu.Show(bus);
            Assert.IsTrue(menu.Open);
            yield return null;
            foreach ((int w, int h) in Phones.Append((390, 844)))
                InWindow(w, h, () =>
                {
                    string where = $"bus menu at {w} x {h}";
                    var panel = (RectTransform)menu.GetComponentInChildren<BusLayout>().transform;
                    OnScreen(panel, where);
                    RectTransform[] rows = menu.Buttons.Select(b => (RectTransform)b.transform).Append(panel.Find("Close") as RectTransform).ToArray();
                    foreach (RectTransform row in rows) Inside(row, panel);
                    for (int i = 0; i < rows.Length; i++)
                        for (int j = 0; j < i; j++) Assert.IsFalse(Place(rows[i]).Overlaps(Place(rows[j])), $"{rows[i].name} covers {rows[j].name}, {where}");
                    Photo($"bus_{w}x{h}_{fingers}", null, w, h);
                });
        }

        // The only thing that opens a phone's keyboard is a text box.
        [Test]
        public void NothingAsksForAKeyboard() => Assert.IsEmpty(Object.FindObjectsByType<InputField>(FindObjectsInactive.Include));

        /// <summary>The chat on a phone is never under or over the words of "E   Lil-YATA $5", however long they are.</summary>
        [UnityTest]
        public IEnumerator TheChatNeverCoversAPrompt()
        {
            Text hint = Find("Hint").GetComponent<Text>();
            RectTransform log = Find("Chat log"), chat = Find("Chat button");
            foreach (string words in new[] { "E   Exit", "E   Lil-YATA $5", "E  Grab the safe  (wired to the alarm!)", "This house was just robbed. Try again in 8 min", "Hold E   Pump gas at Lil-Fill Washtenaw Corridor" })
                foreach ((int w, int h) in Phones)
                    InWindow(w, h, () =>
                    {
                        hint.text = words;
                        hint.SendMessage("LateUpdate");
                        // Only as big as the words.
                        Rect r = hint.rectTransform.rect;
                        float wide = Mathf.Min(hint.preferredWidth, r.width) / r.width, high = Mathf.Min(hint.preferredHeight, r.height) / r.height;
                        Rect all = Place(hint.rectTransform);
                        var at = new Rect(all.center.x - all.width * wide / 2f, all.center.y - all.height * high / 2f, all.width * wide, all.height * high);
                        foreach (RectTransform part in new[] { log, chat, Find("Handbrake"), Find("Steering pads") })
                        {
                            Assert.IsFalse(at.Overlaps(Place(part)), $"{part.name} covers '{words}' at {w} x {h}");
                            if (part != log) Assert.IsFalse(Place(part).Overlaps(Place(log)), $"the chat is over {part.name} at {w} x {h}");
                        }
                        OnScreen(log, $"at {w} x {h}");
                    });
            yield return null;
        }

        static RectTransform Find(string name) => Object.FindObjectsByType<RectTransform>().First(r => r.name == name && r.gameObject.activeInHierarchy);

        // Where it is in the picture, in parts of its size. Names of streets are as wide as their words.
        static Rect Place(RectTransform part)
        {
            var spots = new List<Vector2>();
            foreach (RectTransform r in part.name == "Row" ? part.GetComponentsInChildren<Text>().Select(t => t.rectTransform) : new[] { part })
            {
                var corners = new Vector3[4];
                r.GetWorldCorners(corners);
                spots.AddRange(corners.Select(c => (Vector2)Camera.main.WorldToViewportPoint(c)));
            }
            return Rect.MinMaxRect(spots.Min(p => p.x), spots.Min(p => p.y), spots.Max(p => p.x), spots.Max(p => p.y));
        }

        static void OnScreen(RectTransform part, string where) => Within(Place(part), new Rect(0f, 0f, 1f, 1f), $"{part.name} is cut off, {where}");
        static void Inside(RectTransform part, RectTransform whole) => Within(Place(part), Place(whole), $"{part.name} sticks out of {whole.name}");
        static void Within(Rect a, Rect b, string wrong) =>
            Assert.IsTrue(a.xMin >= b.xMin - 0.001f && a.xMax <= b.xMax + 0.001f && a.yMin >= b.yMin - 0.001f && a.yMax <= b.yMax + 0.001f, $"{wrong}: {a} in {b}");

        static void Apart(string[] names, string where)
        {
            (string name, Rect at)[] places = names.Select(n => (n, Place(Find(n)))).ToArray();
            foreach ((string name, Rect at) in places) Within(at, new Rect(0f, 0f, 1f, 1f), $"{name} is cut off {where}");
            for (int i = 0; i < places.Length; i++)
                for (int j = 0; j < i; j++) Assert.IsFalse(places[i].at.Overlaps(places[j].at), $"{places[i].name} covers {places[j].name} {where}");
        }
    }
}
