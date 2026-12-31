using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.People;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks that sidewalks are solid, off the road, and easy to step onto.</summary>
    public class YpsiWalksTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override float MapNeeded => 2300f;

        static CityWalks City => AssetDatabase.LoadAssetAtPath<CityWalks>("Assets/_Project/Data/Ypsi/YpsiWalks.asset");
        static CityRoads Roads => AssetDatabase.LoadAssetAtPath<CityRoads>("Assets/_Project/Data/Ypsi/YpsiRoads.asset");

        [UnityTest]
        public IEnumerator SidewalksAreSolidAndOnTop()
        {
            var bad = new List<string>();
            int checkedSpots = 0;
            foreach (CityWalks.Walk walk in City.sidewalks)
                for (int i = 1; i < walk.points.Length; i++)
                {
                    Vector2 p = (walk.points[i - 1] + walk.points[i]) / 2f;
                    RaycastHit hit = SurfaceAt(p);
                    checkedSpots++;
                    if (hit.collider == null || !hit.collider.name.StartsWith("Sidewalks")) bad.Add($"{p}: {(hit.collider == null ? "nothing" : hit.collider.name)}");
                }
            Assert.Greater(checkedSpots, 5000);
            // A little grass may poke through a path on the steepest riverbanks. Nothing else may.
            Assert.IsEmpty(bad.Where(b => !b.Contains("Grass")));
            Assert.LessOrEqual(bad.Count, 3, string.Join("; ", bad));
            Assert.Greater(City.crosswalks.Length, 150);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PersonStepsUpOntoTheSidewalk()
        {
            // A straight sidewalk beside Cross St, close to the start.
            CityWalks.Walk walk = City.sidewalks.Where(w => w.points.Length > 5).OrderBy(w => (w.points[2] - new Vector2(60f, -15f)).magnitude).First();
            Vector2 spot = walk.points[2];
            Roads.TryFindNearest(spot, null, out CityRoads.Road road, out Vector2 middle, out _);
            Vector2 outward = (spot - middle).normalized, start = middle + outward * (road.width / 2f - 1.5f);

            yield return Hold(0.1f, Key.E);
            yield return Hold(0.4f);
            var person = Object.FindAnyObjectByType<WalkingPerson>();
            person.MoveTo(SurfaceAt(start).point + Vector3.up * 0.1f, Mathf.Atan2(outward.x, outward.y) * Mathf.Rad2Deg);
            Press(Key.W);
            float until = Time.time + 6f;
            bool onWalk = false;
            while (Time.time < until && !onWalk)
            {
                Vector3 at = person.transform.position;
                onWalk = SurfaceAt(new Vector2(at.x, at.z)).collider.name.StartsWith("Sidewalks") && person.OnGround;
                yield return null;
            }
            Assert.IsTrue(onWalk, "never stepped onto the sidewalk");
            Press();
            yield return new WaitForSeconds(0.5f);
            Photo("walks_person");
        }

        [UnityTest]
        public IEnumerator TakePictures()
        {
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = 55f;
            eye.farClipPlane = 2000f;
            RenderSettings.fog = false;
            eye.transform.position = new Vector3(95f, 28f, -60f);
            eye.transform.LookAt(new Vector3(35f, 0f, -5f));
            Photo("walks_depot_town", eye);
            eye.transform.position = new Vector3(-330f, 40f, -620f);
            eye.transform.LookAt(new Vector3(-390f, 0f, -550f));
            Photo("walks_downtown", eye);
            yield return null;
        }
    }
}
