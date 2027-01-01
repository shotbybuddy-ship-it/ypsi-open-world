using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.Travel;
using LilYpsi.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LilYpsi.Tests
{
    /// <summary>Checks the neighborhoods, Ypsi Bus, cash, the minimap and the admin lock on the T menu.</summary>
    public class YpsiHubsTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";

        static BusStops Bus => Object.FindAnyObjectByType<BusStops>();
        static BusMenu Menu => Object.FindAnyObjectByType<BusMenu>();
        static Wallet Wallet => Object.FindAnyObjectByType<Wallet>();
        static GetInAndOut Player => Object.FindAnyObjectByType<GetInAndOut>();
        static CityHubs.Hub Hub(string name) => Bus.Hubs.First(h => h.name == name);
        static string Hint => GameObject.Find("Hint").GetComponent<Text>().text;
        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        IEnumerator Tap(Key key)
        {
            yield return Hold(0.1f, key);
            yield return Hold(0.2f);
        }

        IEnumerator GoTo(CityHubs.Hub hub, bool onFoot = false)
        {
            Bus.Go(hub, onFoot);
            yield return MapToLoad();
            yield return Hold(0.6f);
        }

        IEnumerator PullUp(CityHubs.Hub hub)
        {
            body.position = hub.bay + Vector3.up * 0.7f;
            body.linearVelocity = Vector3.zero;
            yield return Hold(0.6f);
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator EveryNeighborhoodHasAClearStartAndStop()
        {
            Assert.AreEqual(9, Bus.Hubs.Length);
            foreach (CityHubs.Hub hub in Bus.Hubs)
            {
                yield return GoTo(hub);
                Assert.Less(Flat(body.position, hub.car), 0.6f, hub.name);
                Assert.AreEqual(4, car.WheelsOnGround, hub.name);
                Assert.AreEqual("Roads", SurfaceAt(new Vector2(hub.car.x, hub.car.z)).collider.name, hub.name);
                Assert.AreEqual("Roads", SurfaceAt(new Vector2(hub.bay.x, hub.bay.z)).collider.name, hub.name);
                Assert.AreEqual("E  Get out", Hint, hub.name);
                PhotoOfScreen("hub_" + hub.name.Replace(" / ", "_").Replace(" ", "_").ToLower());

                // Room to stand at the stop, on its floor, and no road under any part of it.
                Assert.IsFalse(Physics.CheckCapsule(hub.stop + Vector3.up * 0.45f, hub.stop + Vector3.up * 1.4f, 0.3f), hub.name + ": no room to stand");
                Assert.IsTrue(Physics.Raycast(hub.stop + Vector3.up, Vector3.down, out RaycastHit floor, 2f));
                Assert.AreEqual("Shelter", floor.collider.name, hub.name);
                Quaternion turn = Quaternion.Euler(0f, hub.StopFacing, 0f);
                foreach ((float x, float z) in new[] { (-2.1f, -1f), (2.1f, -1f), (-2.1f, 1f), (2.1f, 1f) })
                {
                    Vector3 corner = hub.stop + turn * new Vector3(x, 0f, z);
                    Assert.IsFalse(Physics.RaycastAll(corner + Vector3.up * 5f, Vector3.down, 8f).Any(h => h.collider.name == "Roads"), hub.name + ": on the road");
                    float ground = streamer.ChunkAt(corner).Ground(new Vector2(corner.x, corner.z));
                    Assert.That(hub.stop.y - ground, Is.InRange(0.1f, 0.6f), hub.name + ": floats or sinks");
                }

                // Straight ahead: past the stop without touching it.
                yield return Hold(3f, Key.W);
                Assert.Greater(Flat(body.position, hub.car), 15f, hub.name);
                Assert.Greater(body.transform.up.y, 0.95f, hub.name);
                yield return PullUp(hub);
                Assert.AreEqual("E  Lil-YATA   $5", Hint, hub.name);
                Assert.AreEqual(hub, Bus.Here);
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator PullsUpPaysAndRides()
        {
            CityHubs.Hub from = Hub("Depot Town"), to = Hub("South Side");
            yield return GoTo(from);
            yield return PullUp(from);
            Assert.AreEqual("$100", Object.FindAnyObjectByType<CashHud>().Shown);
            yield return Tap(Key.E);
            Assert.IsTrue(Menu.Open);
            Assert.IsFalse(Player.Walking, "got out instead");
            PhotoOfScreen("screen_bus_menu");
            int here = System.Array.IndexOf(Bus.Hubs, from), there = System.Array.IndexOf(Bus.Hubs, to);
            Assert.IsFalse(Menu.Buttons[here].interactable);
            Assert.AreEqual(8, Menu.Buttons.Count(b => b.interactable));

            // The menu holds the car.
            Vector3 parked = body.position;
            yield return Hold(1f, Key.W);
            Assert.Less(Flat(parked, body.position), 0.2f);

            // The stop you are at does nothing. E closes the menu for free.
            yield return Tap(Key.Digit1 + here);
            Assert.IsTrue(Menu.Open);
            yield return Tap(Key.E);
            Assert.IsFalse(Menu.Open);
            Assert.AreEqual(100, Wallet.Cash);

            yield return Tap(Key.E);
            yield return Hold(0.1f, Key.Digit1 + there);
            Press();
            yield return MapToLoad();
            yield return Hold(0.5f);
            Assert.IsFalse(Menu.Open);
            Assert.AreEqual(95, Wallet.Cash);
            Assert.AreEqual("$95", Object.FindAnyObjectByType<CashHud>().Shown);
            Assert.Less(Flat(body.position, to.car), 0.6f);
            yield return Hold(1.5f, Key.W);
            Assert.Greater(car.ForwardSpeed, 3f, "cannot drive after the ride");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator RidesOnFootAndTheCarComesAlong()
        {
            CityHubs.Hub from = Hub("Depot Town"), to = Hub("West Willow");
            yield return GoTo(from);
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking);
            var person = Object.FindAnyObjectByType<WalkingPerson>();
            person.MoveTo(from.stop + Vector3.up * 0.05f, from.StopFacing);
            yield return Hold(0.4f);
            Assert.AreEqual("E  Lil-YATA   $5", Hint);
            yield return Tap(Key.E);
            Assert.IsTrue(Menu.Open);
            Menu.Buttons[System.Array.IndexOf(Bus.Hubs, to)].onClick.Invoke();
            yield return MapToLoad();
            yield return Hold(0.8f);
            Assert.IsTrue(Player.Walking);
            Assert.AreEqual(95, Wallet.Cash);
            Assert.Less(Vector3.Distance(person.transform.position, to.stop), 0.3f);
            Assert.Less(Flat(body.position, to.car), 0.6f);
            Assert.AreEqual(to, Bus.Here);
            Assert.Less(Vector3.Distance(Camera.main.transform.position, person.transform.position), 8f);
            PhotoOfScreen("screen_on_foot");
            yield return Hold(1f, Key.W);
            Assert.Greater(Flat(person.transform.position, to.stop), 1f, "cannot walk after the ride");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator TheCameraHasRoomAtEveryStop()
        {
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking);
            var person = Object.FindAnyObjectByType<WalkingPerson>();
            foreach (CityHubs.Hub hub in Bus.Hubs)
            {
                yield return GoTo(hub, true);
                PhotoOfScreen("foot_" + hub.name.Replace(" / ", "_").Replace(" ", "_").ToLower());
                Assert.Less(Vector3.Distance(person.transform.position, hub.stop), 0.3f, hub.name);
                Assert.Greater(Flat(Camera.main.transform.position, hub.stop), 2f, hub.name + ": the camera is too close");
            }
        }

        [UnityTest]
        public IEnumerator NoCashNoRide()
        {
            CityHubs.Hub hub = Hub("Depot Town");
            yield return GoTo(hub);
            yield return PullUp(hub);
            Assert.IsTrue(Wallet.TryPay(96));
            Assert.IsFalse(Wallet.TryPay(5));
            Assert.IsFalse(Wallet.TryPay(-5));
            Assert.AreEqual(4, Wallet.Cash);
            yield return Tap(Key.E);
            Assert.IsTrue(Menu.Open);
            Assert.IsFalse(Menu.Buttons.Any(b => b.interactable));
            Assert.IsFalse(Bus.Ride(Hub("Downtown")));
            Assert.AreEqual(4, Wallet.Cash);
            Assert.Less(Flat(body.position, hub.bay), 1f);
            yield return Tap(Key.Escape);
            Assert.IsFalse(Menu.Open);
        }

        [UnityTest]
        public IEnumerator NoRideAwayFromAStop()
        {
            Assert.IsNull(Bus.Here);
            Assert.IsFalse(Bus.Ride(Hub("Downtown")));
            Assert.AreEqual(100, Wallet.Cash);
            Menu.Show(Bus);
            Assert.IsFalse(Menu.Open);
            yield return null;
        }

        [UnityTest]
        public IEnumerator OnlyAdminsGetTheJumpMenu()
        {
            var menu = Object.FindAnyObjectByType<JumpMenu>();
            Transform reminder = menu.transform.Find("Jump hint");
            Vector3 from = body.position;
            yield return Tap(Key.F8);
            Assert.IsFalse(menu.Open);
            Assert.IsFalse(reminder.gameObject.activeSelf);
            menu.Show(true);
            Assert.IsFalse(menu.Open);
            menu.Buttons[2].onClick.Invoke(); // even a click that should not be possible
            yield return Hold(0.3f);
            Assert.Less(Flat(from, body.position), 1f);

            foreach (Role low in new[] { Role.Helper, Role.Mod })
            {
                Permissions.Grant(low);
                yield return Tap(Key.F8);
                Assert.IsFalse(menu.Open, low.ToString());
            }
            Permissions.Grant(Role.Admin);
            Assert.IsTrue(reminder.gameObject.activeSelf);
            yield return Tap(Key.F8);
            Assert.IsTrue(menu.Open);
            Permissions.Grant(Role.Player);
            Assert.IsFalse(menu.Open, "stayed open after the role was taken away");
            Assert.IsFalse(reminder.gameObject.activeSelf);
        }

        [Test]
        public void TheAdminAddressOnlyWorksOnThisComputer()
        {
            Assert.IsTrue(Permissions.AsksForAdmin("http://localhost:8124/?admin"));
            Assert.IsTrue(Permissions.AsksForAdmin("http://127.0.0.1:8124/index.html?x=1&admin"));
            foreach (string no in new[] { "http://localhost:8124/", "http://localhost:8124/?administrator", "https://example.github.io/game/?admin", "https://localhost.example.com/?admin", "https://example.com/localhost?admin", "", null })
                Assert.IsFalse(Permissions.AsksForAdmin(no), no);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator MinimapShowsRoadsHeadingAndStops()
        {
            var mini = Object.FindAnyObjectByType<Minimap>();
            CityHubs.Hub hub = Hub("Depot Town");
            yield return GoTo(hub);
            yield return Hold(1f);
            Assert.Greater(mini.Map.Pieces, 30);
            RectTransform sign = mini.Stops[System.Array.IndexOf(Bus.Hubs, hub)];
            Assert.IsTrue(sign.gameObject.activeSelf);
            Vector2 ahead = sign.anchoredPosition - mini.Arrow.anchoredPosition;
            Assert.That(ahead.y, Is.InRange(10f, 20f), "the stop is 26 m straight ahead");
            Assert.That(ahead.x, Is.InRange(0f, 6f), "the stop is on the right");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, mini.Arrow.localEulerAngles.z), 3f);
            Assert.AreEqual(1, mini.Stops.Count(s => s.gameObject.activeSelf));

            // Looking around turns the map and the arrow, not the player.
            Camera.main.GetComponent<FollowCamera>().Look(90f, 0f);
            yield return null;
            yield return null;
            Assert.AreEqual(90f, Mathf.DeltaAngle(0f, mini.Arrow.localEulerAngles.z), 4f);

            // A long drive only draws the map a few times.
            int before = mini.Map.Drawings;
            float slowest = 0f;
            for (int i = 0; i < 60; i++)
            {
                body.position += new Vector3(5f, 0f, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Canvas.ForceUpdateCanvases();
                slowest = Mathf.Max(slowest, (float)clock.Elapsed.TotalMilliseconds);
            }
            Debug.Log($"[Mini] {mini.Map.Pieces} road pieces, {mini.Map.Drawings - before} drawings in 300 m, slowest screen update {slowest:F1} ms");
            Assert.LessOrEqual(mini.Map.Drawings - before, 12);

            // Far from every stop, the closest one waits at the edge.
            streamer.Jump(streamer.Manifest.spots.First(s => s.name == "South Huron St"));
            yield return MapToLoad();
            yield return Hold(0.3f);
            Assert.AreEqual(1, mini.Stops.Count(s => s.gameObject.activeSelf));
            Assert.AreEqual(System.Array.IndexOf(Bus.Hubs, Hub("South Side")), System.Array.FindIndex(mini.Stops, s => s.gameObject.activeSelf));
        }

        [UnityTest]
        public IEnumerator AControllerDrivesAndGetsOut()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                Vector3 from = body.position;
                yield return Send(new GamepadState { rightTrigger = 1f }, 2f);
                Assert.Greater(Flat(from, body.position), 6f);
                yield return Send(new GamepadState { leftStick = new Vector2(1f, 0f), rightTrigger = 0.5f }, 0.6f);
                Assert.Greater(Vector3.Angle(car.transform.Find("Wheel_FL").right, car.transform.right), 5f);
                yield return Send(new GamepadState(GamepadButton.South), 3f);
                Assert.Less(Mathf.Abs(car.ForwardSpeed), 0.3f);
                yield return Send(new GamepadState(GamepadButton.North), 0.1f);
                yield return Send(new GamepadState(), 0.3f);
                Assert.IsTrue(Player.Walking);
                var person = Object.FindAnyObjectByType<WalkingPerson>();
                from = person.transform.position;
                yield return Send(new GamepadState { leftStick = new Vector2(0f, 1f) }, 1.5f);
                Assert.Greater(Flat(from, person.transform.position), 1.5f);
            }
            finally { InputSystem.RemoveDevice(pad); }

            IEnumerator Send(GamepadState state, float seconds)
            {
                InputSystem.QueueStateEvent(pad, state);
                yield return new WaitForSeconds(seconds);
            }
        }
    }

    /// <summary>Checks the first screen: nothing moves until a neighborhood is picked.</summary>
    public class YpsiPickerTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override bool KeepPicker => true;

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator PicksANeighborhoodBeforeDriving()
        {
            var picker = Object.FindAnyObjectByType<SpawnPicker>();
            var bus = Object.FindAnyObjectByType<BusStops>();
            CanvasGroup hud = GameObject.Find("HUD").GetComponent<CanvasGroup>();
            Assert.IsTrue(picker.Open);
            Assert.AreEqual(9, picker.Buttons.Count);
            Assert.AreEqual(0f, hud.alpha);
            for (int i = 0; i < 9; i++) Assert.AreEqual(bus.Hubs[i].name, picker.Buttons[i].GetComponentInChildren<Text>().text);
            PhotoOfScreen("screen_picker");

            Vector3 from = body.position;
            yield return Hold(1.5f, Key.W);
            yield return Hold(0.1f, Key.E);
            yield return Hold(0.1f, Key.F8);
            yield return Hold(0.1f, Key.Escape);
            yield return Hold(0.1f);
            Assert.Less(Vector3.Distance(from, body.position), 0.2f);
            Assert.IsTrue(picker.Open);
            Assert.IsFalse(Object.FindAnyObjectByType<GetInAndOut>().Walking);

            // To the third card with the arrows and Enter, as a controller would.
            int columns = Object.FindAnyObjectByType<PickerLayout>().Columns;
            for (int i = 0; i < (columns == 2 ? 1 : 2); i++)
            {
                yield return Hold(0.1f, columns == 3 ? Key.RightArrow : Key.DownArrow);
                yield return Hold(0.1f);
            }
            yield return Hold(0.1f, Key.Enter);
            Press();
            yield return MapToLoad();
            yield return Hold(1f);
            Assert.IsFalse(picker.Open);
            Assert.AreEqual("Water Tower / EMU", bus.Hubs[2].name);
            Assert.Less(Vector3.Distance(body.position, bus.Hubs[2].car), 1f);
            Assert.AreEqual(1f, hud.alpha);
            Assert.AreEqual(100, Object.FindAnyObjectByType<Wallet>().Cash);
            PhotoOfScreen("screen_playing");
            yield return Hold(2f, Key.W);
            Assert.Greater(car.ForwardSpeed, 4f);
        }
    }
}
