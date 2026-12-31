using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Travel;
using LilYpsi.UI;
using LilYpsi.Wayfinding;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LilYpsi.Tests
{
    /// <summary>Checks the big city map, the waypoint, the GPS on real roads, and the turn banner.</summary>
    public class YpsiMapTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";

        static FullMap Map => Object.FindAnyObjectByType<FullMap>();
        static Gps Gps => Object.FindAnyObjectByType<Gps>();
        static Minimap Mini => Object.FindAnyObjectByType<Minimap>();
        static TurnBanner Banner => Object.FindAnyObjectByType<TurnBanner>();
        static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        IEnumerator Tap(Key key)
        {
            yield return Hold(0.1f, key);
            yield return Hold(0.2f);
        }

        // Pixels from the middle of the screen.
        static PointerEventData Finger(Vector2 at, int id = 1) => new(EventSystem.current) { position = (Vector2)Map.Touch.transform.position + at, pointerId = id, button = PointerEventData.InputButton.Left };
        static void Send<T>(PointerEventData finger, ExecuteEvents.EventFunction<T> what) where T : IEventSystemHandler => ExecuteEvents.Execute(Map.Touch.gameObject, finger, what);

        static void TapMap(Vector2 at)
        {
            Send(Finger(at), ExecuteEvents.pointerDownHandler);
            Send(Finger(at + Vector2.one), ExecuteEvents.dragHandler); // a finger is never still
            Send(Finger(at + Vector2.one), ExecuteEvents.pointerUpHandler);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator OpensPausesAndGoesOn()
        {
            yield return Hold(2.5f, Key.W);
            float speed = car.ForwardSpeed;
            Assert.Greater(speed, 7f);
            yield return Hold(0.1f, Key.W, Key.M);
            yield return Hold(0.3f, Key.W);
            Assert.IsTrue(Map.Open && Controls.Paused && Controls.InMenu);
            Vector3 held = body.position;
            yield return Hold(1f, Key.W);
            Assert.Less(Vector3.Distance(held, body.position), 0.01f, "drove on under the map");
            PhotoOfScreen("map_open");
            yield return Hold(0.1f, Key.W, Key.M);
            yield return null;
            Assert.IsFalse(Map.Open || Controls.Paused || Controls.InMenu);
            Assert.Greater(car.ForwardSpeed, speed - 1.5f, "the pause stopped the car");

            foreach (System.Action close in new System.Action[] { null, () => Map.Buttons[4].onClick.Invoke() })
            {
                Mini.GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(Map.Open);
                yield return null;
                if (close == null) yield return Tap(Key.Escape); else close();
                yield return null;
                Assert.IsFalse(Map.Open);
                Assert.IsFalse(Object.FindAnyObjectByType<SettingsMenu>().Open, "Esc also opened Settings");
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TappingPutsAndTakesTheWaypoint()
        {
            yield return Tap(Key.M);
            Assert.IsNull(Gps.Goal);
            Assert.IsFalse(Map.Buttons[3].gameObject.activeSelf);
            Vector2 at = new(120f, 90f);
            TapMap(at);
            yield return null;
            Assert.IsNotNull(Gps.Waypoint);
            Assert.IsNotNull(Gps.Route);
            Assert.IsTrue(Map.WaypointPin.gameObject.activeSelf && Map.Buttons[3].gameObject.activeSelf);
            Assert.Less(Vector2.Distance((Vector2)Map.WaypointPin.transform.position - (Vector2)Map.Touch.transform.position, at), 3f, "the pin is not under the finger");
            StringAssert.Contains("Waypoint", Map.Status);
            yield return null;
            Assert.Greater(Map.Route.Pieces, 2);
            PhotoOfScreen("map_waypoint");
            yield return null;
            TapMap(at);
            yield return null;
            Assert.IsNull(Gps.Waypoint, "a second tap did not take it away");
            Assert.IsNull(Gps.Route);
            TapMap(at);
            TapMap(-at); // somewhere else moves it
            Assert.IsNotNull(Gps.Waypoint);
            yield return null;
            Map.Buttons[3].onClick.Invoke();
            Assert.IsNull(Gps.Waypoint);

            // Sliding is not tapping.
            Vector2 middle = Map.Middle;
            Send(Finger(Vector2.zero), ExecuteEvents.pointerDownHandler);
            for (int i = 1; i <= 10; i++) Send(Finger(Vector2.right * i * 12f), ExecuteEvents.dragHandler);
            Send(Finger(Vector2.right * 120f), ExecuteEvents.pointerUpHandler);
            yield return null;
            Assert.IsNull(Gps.Waypoint);
            Assert.Less(Map.Middle.x, middle.x - 100f);

            // The wheel, two fingers and the buttons.
            float zoom = Map.Zoom;
            PointerEventData wheel = Finger(Vector2.zero);
            wheel.scrollDelta = Vector2.up * 6f;
            Send(wheel, ExecuteEvents.scrollHandler);
            Assert.Greater(Map.Zoom, zoom * 1.1f);
            zoom = Map.Zoom;
            Send(Finger(Vector2.left * 50f, 1), ExecuteEvents.pointerDownHandler);
            Send(Finger(Vector2.right * 50f, 2), ExecuteEvents.pointerDownHandler);
            Send(Finger(Vector2.right * 100f, 2), ExecuteEvents.dragHandler);
            Send(Finger(Vector2.right * 100f, 2), ExecuteEvents.pointerUpHandler);
            Send(Finger(Vector2.left * 50f, 1), ExecuteEvents.pointerUpHandler);
            Assert.AreEqual(zoom * 1.5f, Map.Zoom, 0.03f);
            Assert.IsNull(Gps.Waypoint, "a pinch counted as a tap");
            Map.Buttons[0].onClick.Invoke();
            yield return Hold(0.6f);
            Assert.Greater(Map.Zoom, zoom * 1.6f);
            PhotoOfScreen("map_close");
            for (int i = 0; i < 12; i++) Map.Buttons[1].onClick.Invoke();
            yield return Hold(0.8f);
            CollectionAssert.IsNotEmpty(Map.AreaNames);
            PhotoOfScreen("map_far");
            Map.Buttons[2].onClick.Invoke();
            yield return null;
            Assert.Less(Vector2.Distance(Map.Middle, Flat(body.position)), 5f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator EverythingImportantIsOnTheMap()
        {
            Text[] Labels() => Map.GetComponentsInChildren<Text>();
            CityMap map = Gps.Map;
            foreach (string name in new[] { "Water Tower", "Roy's Squeeze Inn", "Willow Run Airport", "Ypsilanti Police" }) Assert.IsTrue(map.places.Any(p => p.name == name), name);
            yield return Tap(Key.E);
            Assert.IsTrue(Object.FindAnyObjectByType<GetInAndOut>().Walking);
            yield return Tap(Key.M);
            Map.Buttons[0].onClick.Invoke();
            yield return Hold(0.6f);
            foreach (string name in new[] { "Water Tower", "Ypsilanti Police" }) Assert.IsTrue(Labels().Any(t => t.text == name), name + " has no label");
            foreach (string name in new[] { "Depot Town", "Downtown" }) CollectionAssert.Contains(Map.AreaNames.ToArray(), name);
            CollectionAssert.IsNotEmpty(Map.StreetNamesShown);
            RectTransform parked = Map.GetComponentsInChildren<RectTransform>().First(r => r.name == "Your car");
            Assert.IsTrue(parked.gameObject.activeSelf);
            Assert.AreEqual(1 + Object.FindAnyObjectByType<BusStops>().Hubs.Length, Map.GetComponentsInChildren<Image>(true).Count(i => i.name.StartsWith("Bus stop")));
            PhotoOfScreen("map_on_foot");
            foreach ((int w, int h) in new[] { (667, 375), (844, 390), (390, 844) }) InWindow(w, h, () => { Map.SendMessage("LateUpdate"); Canvas.ForceUpdateCanvases(); Photo($"map_{w}x{h}", null, w, h); });
        }

        // Every pair of neighborhoods: the line stays on roads, joins up, and respects one-way highways.
        [Test]
        public void RoutesFollowRealRoadsEverywhere()
        {
            RoadGraph graph = Gps.Roads;
            CityMap map = graph.Map;
            CityHubs.Hub[] hubs = Object.FindAnyObjectByType<BusStops>().Hubs.ToArray();
            graph.Find(Flat(hubs[0].car), Flat(hubs[1].car));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int count = 0, most = 0;
            var wrong = new List<string>();
            foreach (CityHubs.Hub a in hubs)
                foreach (CityHubs.Hub b in hubs)
                {
                    if (a == b) continue;
                    Route way = graph.Find(Flat(a.car), Flat(b.car));
                    most = Mathf.Max(most, graph.Looked);
                    count++;
                    string trip = $"{a.name} to {b.name}";
                    Assert.IsNotNull(way, trip);
                    float straight = Vector2.Distance(Flat(a.car), Flat(b.car));
                    if (way.Length > straight * 2.2f + 500f) wrong.Add($"{trip}: {way.Length:F0} m for {straight:F0} m");
                    Assert.Less(Vector2.Distance(way.points[^1], Flat(b.car)), 15f, trip);
                    Assert.AreEqual(TurnKind.Arrive, way.turns[^1].kind);
                    for (int i = 1; i < way.roads.Count; i++)
                    {
                        (CityMap.Road from, CityMap.Road to) = (map.roads[way.roads[i - 1].road], map.roads[way.roads[i].road]);
                        Assert.AreEqual(way.roads[i - 1].forward ? from.to : from.from, way.roads[i].forward ? to.from : to.to, trip + ": a gap in the route");
                    }
                    // Ramps can be driven both ways in the data. The highway itself never the wrong way.
                    if (way.roads.Any(r => !r.forward && map.roads[r.road].kind == CityMap.Kind.Highway)) wrong.Add(trip + ": the wrong way on a highway");
                }
            double each = clock.Elapsed.TotalMilliseconds / count;
            Debug.Log($"[Gps] {count} routes, {each:F2} ms each, at most {most} pieces looked at");
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            Assert.Less(each, 25.0);

            // The line lies on roads the player really sees.
            Route shown = graph.Find(Flat(hubs[0].car), Flat(hubs[2].car));
            for (float at = 0f; at < shown.Length; at += 25f) Assert.Less(graph.Snap(shown.PointAt(at)).away, 0.1f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator FollowsTheCarAndFindsANewWayAfterAWrongTurn()
        {
            Assert.IsFalse(Banner.Showing);
            CityHubs.Hub goal = Object.FindAnyObjectByType<BusStops>().Hubs.First(h => h.name == "Downtown");
            Gps.SetWaypoint(Flat(goal.car));
            yield return Hold(0.5f);
            Route first = Gps.Route;
            Assert.IsTrue(Banner.Showing);
            Assert.IsNotEmpty(Banner.TurnWords);
            Assert.AreEqual(Gps.Words(Gps.Left), Banner.DistanceWords);
            Assert.Greater(Mini.Route.Pieces, 0);
            Assert.AreEqual(Gps.WaypointColour, Mini.Route.color);
            Assert.IsTrue(Mini.WaypointPin.gameObject.activeSelf);
            PhotoOfScreen("gps_driving");

            // Along the route nothing is worked out again, and the distance goes down.
            int searches = Gps.Searches;
            float left = Gps.Left;
            for (float at = 0f; at < 200f; at += 4f)
            {
                Vector2 p = first.PointAt(at), ahead = first.PointAt(at + 3f);
                car.transform.position = body.position = new Vector3(p.x, body.position.y, p.y);
                if (SurfaceAt(p).collider != null) Place(p, ahead - p);
                yield return new WaitForSeconds(0.06f);
            }
            yield return Hold(0.3f);
            Assert.AreSame(first, Gps.Route, "it did not know the car was on the route");
            Assert.AreEqual(searches, Gps.Searches);
            Assert.AreEqual(left - 200f, Gps.Left, 25f);

            // A wrong turn.
            RoadGraph graph = Gps.Roads;
            Vector2 off = first.PointAt(200f);
            var other = graph.Map.roads.Where(r => !r.island && r.kind == CityMap.Kind.Street).SelectMany(r => r.points).Where(p => Vector2.Distance(p, off) < 180f && first.Closest(p).away > 60f).OrderBy(p => Vector2.Distance(p, off)).First();
            Place(other, Vector2.up);
            yield return Hold(1.6f);
            Assert.AreNotSame(first, Gps.Route, "no new route after a wrong turn");
            Assert.Less(Gps.Route.Closest(Flat(body.position)).away, 20f);
            Assert.Less(Gps.Searches - searches, 4, "too many searches");
            Assert.Less(Vector2.Distance(Gps.Route.points[^1], Flat(goal.car)), 15f);

            // There: the pin is gone.
            Object.FindAnyObjectByType<BusStops>().Go(goal, false);
            yield return MapToLoad();
            yield return Hold(0.4f);
            Assert.IsNull(Gps.Waypoint);
            Assert.IsFalse(Banner.Showing);
        }

        [UnityTest]
        public IEnumerator TheMinimapShowsMoreAtSpeed()
        {
            yield return Hold(0.5f);
            float still = Mini.Scale;
            yield return Hold(5f, Key.W);
            Assert.Greater(car.ForwardSpeed, 14f);
            Assert.Less(Mini.Scale, still * 0.87f);
        }
    }
}
