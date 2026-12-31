using System.Collections;
using System.Collections.Generic;
using LilYpsi.MapData;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks the hills, the Huron River and the bridges.</summary>
    public class YpsiGroundTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override float MapNeeded => 2300f;

        static CityRoads Roads => AssetDatabase.LoadAssetAtPath<CityRoads>("Assets/_Project/Data/Ypsi/YpsiRoads.asset");

        [UnityTest]
        public IEnumerator HillsRiseToTheWaterTower()
        {
            float depotTown = SurfaceAt(Vector2.zero).point.y;
            float hill = SurfaceAt(new Vector2(-1218.5f, -58.25f) + Vector2.up * 15f).point.y;
            Assert.AreEqual(0f, depotTown, 1f);
            Assert.Greater(hill, 15f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GrassNeverCoversARoad()
        {
            var covered = new HashSet<string>();
            foreach (CityRoads.Road road in Roads.roads)
                for (int i = 1; i < road.points.Length; i++)
                {
                    Vector2 a = road.points[i - 1], along = road.points[i] - a, side = new Vector2(along.y, -along.x).normalized * (road.width * 0.42f);
                    for (float s = 0f, length = along.magnitude; s < length; s += 3f)
                        foreach (int across in new[] { -1, 0, 1 })
                        {
                            Vector2 p = a + along * (s / length) + side * across;
                            RaycastHit hit = SurfaceAt(p);
                            if (hit.collider == null || hit.collider.name != "Roads") covered.Add($"{road.name} at {p}: {(hit.collider == null ? "nothing" : hit.collider.name)}");
                        }
                }
            Assert.IsEmpty(covered);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RoadsHaveNoSteps()
        {
            var steps = new List<string>();
            foreach (CityRoads.Road road in Roads.roads)
                for (int i = 1; i < road.points.Length; i++)
                {
                    Vector2 a = road.points[i - 1], b = road.points[i];
                    float length = Vector2.Distance(a, b), last = SurfaceAt(a).point.y;
                    for (float s = 0.5f; s < length; s += 0.5f)
                    {
                        float y = SurfaceAt(Vector2.Lerp(a, b, s / length)).point.y;
                        if (Mathf.Abs(y - last) > 0.2f) steps.Add($"{road.name} at {Vector2.Lerp(a, b, s / length)}: {y - last:F2} m");
                        last = y;
                    }
                }
            Assert.IsEmpty(steps);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DrivesOverTheCrossStreetBridge()
        {
            // West bank to east bank, along the web game's bridge ends.
            Vector2 from = new(-183.44f, -17.63f), to = new(-113.57f, -13.3f), along = (to - from).normalized;
            Place(from - along * 15f, along);
            yield return Hold(0.5f);
            Press(Key.W);
            float lowest = float.MaxValue, until = Time.time + 9f;
            while (Time.time < until && body.position.x < to.x + 5f)
            {
                lowest = Mathf.Min(lowest, body.position.y);
                yield return null;
            }
            Assert.Greater(body.position.x, to.x);
            Assert.Greater(lowest, -1f, "fell off the bridge");
        }

        [UnityTest]
        public IEnumerator DrivingIntoTheRiverStartsOver()
        {
            Vector3 start = body.position;
            // The middle of the river, a little north of the Cross St bridge.
            body.position = new Vector3(-150f, -5f, 40f);
            body.linearVelocity = Vector3.zero;
            yield return Hold(3f);
            Assert.Less(Vector3.Distance(start, body.position), 3f);
        }

        [UnityTest]
        public IEnumerator TakePictures()
        {
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = 55f;
            eye.farClipPlane = 4000f;
            RenderSettings.fog = false;
            eye.transform.position = new Vector3(-215f, 14f, -75f);
            eye.transform.LookAt(new Vector3(-145f, -3f, -10f));
            Photo("ground_cross_bridge", eye);
            eye.transform.position = new Vector3(-60f, 45f, -660f);
            eye.transform.LookAt(new Vector3(-160f, -4f, -500f));
            Photo("ground_michigan_bridge", eye);
            eye.transform.position = new Vector3(250f, 160f, -700f);
            eye.transform.LookAt(new Vector3(-500f, 0f, -50f));
            Photo("ground_city", eye);
            // Luna Lake in Prospect Park used to spill over this corner.
            eye.transform.position = new Vector3(560f, 22f, -40f);
            eye.transform.LookAt(new Vector3(622f, 3f, 6f));
            Photo("ground_prospect_corner", eye);
            yield return null;
        }
    }
}
