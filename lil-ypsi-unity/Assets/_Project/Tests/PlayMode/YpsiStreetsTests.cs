using System.Collections;
using System.Linq;
using LilYpsi.MapData;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks the real Ypsilanti roads and drives down Cross Street.</summary>
    public class YpsiStreetsTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";

        static CityRoads City => AssetDatabase.LoadAssetAtPath<CityRoads>("Assets/_Project/Data/Ypsi/YpsiRoads.asset");

        // Starts low, so it finds the road even where the map puts a building on top of it.
        static string SurfaceUnder(Vector3 p) =>
            Physics.RaycastAll(new Vector3(p.x, 1f, p.z), Vector3.down, 10f)
                .Where(h => h.rigidbody == null).OrderBy(h => h.distance).Select(h => h.collider.name).FirstOrDefault();

        [UnityTest]
        public IEnumerator StartsOnCrossStreet()
        {
            City.TryFindNearest(new Vector2(body.position.x, body.position.z), null, out CityRoads.Road road, out _, out _);
            Assert.AreEqual("Cross St E", road.name);
            Assert.AreEqual("Roads", SurfaceUnder(body.position));
            Assert.AreEqual(4, car.WheelsOnGround);
            Photo("streets_start");
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryRoadIsSolidAndNorthIsUp()
        {
            Assert.AreEqual(329, City.roads.Length);
            var gaps = City.roads.Where(r => r.points.Any(p => SurfaceUnder(new Vector3(p.x, 0f, p.y)) != "Roads"));
            Assert.IsEmpty(gaps.Select(r => r.name));

            // Michigan Ave is south of Cross St in real life.
            float North(string name) => City.roads.Where(r => r.name.StartsWith(name)).SelectMany(r => r.points)
                .Where(p => Mathf.Abs(p.x) < 400f).Average(p => p.y);
            Assert.Less(North("Michigan Ave"), North("Cross St") - 200f);

            var map = new GameObject("Map camera").AddComponent<Camera>();
            map.orthographic = true;
            map.orthographicSize = 760f;
            map.transform.SetPositionAndRotation(new Vector3(-400f, 500f, -90f), Quaternion.Euler(90f, 0f, 0f));
            RenderSettings.fog = false;
            Photo("streets_map", map);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DrivesDownCrossStreet()
        {
            Vector3 start = body.position;
            float until = Time.time + 12f;
            int offRoad = 0;
            while (Time.time < until)
            {
                // Steer toward a spot 15 m ahead in the right-hand lane.
                Vector3 look = body.position + Vector3.right * 15f;
                City.TryFindNearest(new Vector2(look.x, look.z), r => r.name.StartsWith("Cross St"), out CityRoads.Road road, out Vector2 spot, out _);
                Vector3 aim = new Vector3(spot.x, body.position.y, spot.y - road.width / 4f) - body.position;
                float turn = Vector3.SignedAngle(body.transform.forward, aim, Vector3.up);
                if (turn > 2f) Press(Key.W, Key.D);
                else if (turn < -2f) Press(Key.W, Key.A);
                else Press(Key.W);
                if (SurfaceUnder(body.position) != "Roads") offRoad++;
                yield return null;
            }
            Debug.Log($"[Streets] drove {body.position.x - start.x:F0} m east, now {car.ForwardSpeed:F1} m/s");
            Assert.AreEqual(0, offRoad);
            Assert.Greater(body.position.x - start.x, 180f);
            Assert.Greater(body.transform.up.y, 0.95f);
            Photo("streets_driving");
        }
    }
}
