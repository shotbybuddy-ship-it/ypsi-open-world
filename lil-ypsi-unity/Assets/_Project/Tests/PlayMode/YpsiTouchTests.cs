using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.People;
using LilYpsi.Player;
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

        [UnityTest]
        public IEnumerator PedalsOnlyWhileDriving()
        {
            Assert.AreEqual(QualityPreset.Performance, GameSettings.Quality);
            Assert.IsTrue(Touch.Visible);
            Assert.IsTrue(Touch.PedalsVisible);
            Assert.AreEqual("Exit", Touch.UseWord);
            yield return Tap(Touch.Use);
            Assert.IsTrue(Player.Walking);
            Assert.IsTrue(Touch.Visible);
            Assert.IsFalse(Touch.PedalsVisible);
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
            Push(Vector2.right); // both thumbs at once
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(Vector3.Distance(from, body.position), 6f);
            Assert.Greater(Vector3.SignedAngle(car.transform.right, car.transform.Find("Wheel_FL").right, Vector3.up), 3f, "did not steer right");
            Up(Touch.Stick);
            Up(Touch.Gas);
            Down(Touch.Brake);
            yield return new WaitForSeconds(4f);
            Assert.Less(car.ForwardSpeed, -1f, "did not brake and then reverse");
            Up(Touch.Brake);
        }

        [UnityTest]
        public IEnumerator LetsGoOfEverythingWhenAMenuOpens()
        {
            Down(Touch.Gas);
            Push(Vector2.right);
            yield return new WaitForSeconds(0.5f);
            Settings.Gear.onClick.Invoke();
            yield return new WaitForSeconds(0.2f);
            Settings.CloseButton.onClick.Invoke();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0f, Controls.Gas.ReadValue<float>());
            Assert.AreEqual(0f, Controls.Steer.ReadValue<float>());
            Assert.AreEqual(Vector2.zero, ((RectTransform)Touch.Stick.transform).anchoredPosition);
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
            for (float end = Time.time + 12f; jobs.Shift.Stage != YberStage.Offer && Time.time < end;) yield return null;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(YberStage.Offer, jobs.Shift.Stage);
            string[] parts = { "Gas", "Brake", "E", "Y", "Stick", "Minimap", "Row", "Cash", "Yber duty", "Gear", "Yber card" };
            foreach ((int w, int h) in Phones)
                InWindow(w, h, () =>
                {
                    Apart(parts, $"at {w} x {h}");
                    Inside(Find("Accept"), Find("Yber card"));
                    Inside(Find("Refuse"), Find("Yber card"));
                    Photo($"touch_{w}x{h}", null, w, h);
                });
            Object.FindAnyObjectByType<YberHud>().AcceptButton.onClick.Invoke();
            Assert.AreEqual(YberStage.ToPickup, jobs.Shift.Stage);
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
