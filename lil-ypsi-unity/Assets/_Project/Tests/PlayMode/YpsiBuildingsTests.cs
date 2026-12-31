using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks that the real buildings are all there, solid, and not in the way of the roads.</summary>
    public class YpsiBuildingsTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override float MapNeeded => 2300f;

        static CityBuildings City => AssetDatabase.LoadAssetAtPath<CityBuildings>("Assets/_Project/Data/Ypsi/YpsiBuildings.asset");
        static CityRoads Roads => AssetDatabase.LoadAssetAtPath<CityRoads>("Assets/_Project/Data/Ypsi/YpsiRoads.asset");

        [UnityTest]
        public IEnumerator EveryBuildingHasASolidRoofAndWalls()
        {
            Assert.AreEqual(1556, City.buildings.Length);
            var badRoofs = new List<string>();
            int badWalls = 0;
            foreach (CityBuildings.Building b in City.buildings)
            {
                foreach (Vector2 p in SpotsInside(b))
                {
                    // Another building may stand taller on the same spot, but never lower.
                    bool hit = Physics.Raycast(new Vector3(p.x, 100f, p.y), Vector3.down, out RaycastHit roof, 200f);
                    if (!hit || roof.point.y < b.groundHeight + new RoofPlan(b).wallTop - 0.1f) { badRoofs.Add($"{b.address} at {p}"); break; }
                }
                for (int i = 0; i < b.outline.Length; i++)
                {
                    Vector2 from = b.outline[i], to = b.outline[(i + 1) % b.outline.Length];
                    if (Vector2.Distance(from, to) < 1f) continue;
                    Vector2 along = (to - from).normalized, middle = (from + to) / 2f, start = middle + new Vector2(-along.y, along.x) * 0.3f;
                    if (!Physics.Raycast(new Vector3(start.x, b.groundHeight + new RoofPlan(b).wallTop - 0.5f, start.y), new Vector3(along.y, 0f, -along.x), 0.4f)) badWalls++;
                }
            }
            Assert.IsEmpty(badRoofs);
            Assert.AreEqual(0, badWalls);
            yield return null;
        }

        // In the public map data these small streets run under a building in places. Known and left as is.
        static readonly string[] KnownOverlaps =
            { "Babbitt St", "Driscoll Ct", "Ferrier St", "Maple St", "Ninde St", "Prospect Ct" };

        [UnityTest]
        public IEnumerator NoOtherRoadsAreBlocked()
        {
            var blocked = new HashSet<string>();
            foreach (CityRoads.Road road in Roads.roads)
                for (int i = 1; i < road.points.Length; i++)
                    for (float s = 0f, length = Vector2.Distance(road.points[i - 1], road.points[i]); s < length; s += 2f)
                    {
                        Vector2 p = Vector2.Lerp(road.points[i - 1], road.points[i], s / length);
                        if (Physics.Raycast(new Vector3(p.x, 100f, p.y), Vector3.down, out RaycastHit hit, 200f) && hit.collider.name.StartsWith("Buildings"))
                            blocked.Add(road.name);
                    }
            Assert.IsEmpty(blocked.Except(KnownOverlaps));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CarCannotDriveThroughAWall()
        {
            (Vector2 wall, Vector2 outward, CityBuildings.Building b) = OpenWall(22f);
            Place(wall + outward * 20f, -outward);
            yield return Hold(4f, Key.W);
            var at = new Vector2(body.position.x, body.position.z);
            Assert.IsFalse(b.Contains(at), "car ended up inside the building");
            Assert.Less(Vector2.Distance(at, wall), 12f, "car never reached the wall");
            Assert.Greater(body.transform.up.y, 0.9f);
        }

        [UnityTest]
        public IEnumerator CameraStaysOutOfWalls()
        {
            (Vector2 wall, Vector2 outward, CityBuildings.Building b) = OpenWall(12f);
            Place(wall + outward * 4f, outward);
            yield return Hold(1.5f);
            Vector3 cam = Camera.main.transform.position;
            Photo("buildings_camera");
            Assert.IsFalse(b.Contains(new Vector2(cam.x, cam.z)), "camera is inside the building");
            Assert.Greater(Vector3.Distance(cam, body.position), 1.5f);
        }

        [UnityTest]
        public IEnumerator FrontsFaceTheStreet()
        {
            int homes = 0, pitched = 0, facing = 0;
            foreach (CityBuildings.Building b in City.buildings)
            {
                Assert.That(b.frontWall, Is.InRange(0, b.outline.Length - 1));
                if (b.isHome) homes++;
                if (new RoofPlan(b).pitched) pitched++;
                Vector2 from = b.outline[b.frontWall], to = b.outline[(b.frontWall + 1) % b.outline.Length], along = (to - from).normalized, middle = (from + to) / 2f;
                Roads.TryFindNearest(middle, null, out _, out Vector2 spot, out _);
                if (Vector2.Dot((spot - middle).normalized, new Vector2(-along.y, along.x)) > 0.5f) facing++;
            }
            Assert.Greater(pitched, homes * 0.6f);
            Assert.Greater(facing, City.buildings.Length * 0.8f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TakePictures()
        {
            Photo("buildings_start");
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = 55f;
            eye.farClipPlane = 3000f;
            RenderSettings.fog = false;
            eye.transform.position = new Vector3(-330f, 170f, -900f);
            eye.transform.LookAt(new Vector3(-330f, 0f, -500f));
            Photo("buildings_downtown", eye);
            eye.transform.position = new Vector3(-400f, 900f, -1100f);
            eye.transform.LookAt(new Vector3(-400f, 0f, -150f));
            Photo("buildings_city", eye);
            Look("fronts_michigan_ave", new Vector2(-330f, -551f), 1.7f, new Vector2(-400f, -545f), 5f);
            Look("fronts_depot_town", new Vector2(8f, -14f), 1.7f, new Vector2(45f, -1f), 4f);
            Look("fronts_homes", new Vector2(-700f, -160f), 14f, new Vector2(-760f, -110f), 2f);
            Look("fronts_roofs", new Vector2(-640f, -330f), 45f, new Vector2(-760f, -220f), 0f);

            void Look(string name, Vector2 from, float up, Vector2 at, float atUp)
            {
                eye.transform.position = SurfaceAt(from).point + Vector3.up * up;
                eye.transform.LookAt(SurfaceAt(at).point + Vector3.up * atUp);
                Photo(name, eye);
            }
            yield return null;
        }

        // The first long wall with open ground in front of it.
        static (Vector2, Vector2, CityBuildings.Building) OpenWall(float room)
        {
            foreach (CityBuildings.Building b in City.buildings)
                for (int i = 0; i < b.outline.Length; i++)
                {
                    Vector2 from = b.outline[i], to = b.outline[(i + 1) % b.outline.Length];
                    if (Vector2.Distance(from, to) < 12f) continue;
                    Vector2 along = (to - from).normalized, outward = new Vector2(-along.y, along.x), wall = (from + to) / 2f;
                    Vector2 centre = wall + outward * (room / 2f + 0.5f);
                    float ground = SurfaceAt(wall + outward).point.y;
                    if (Mathf.Abs(SurfaceAt(wall + outward * room).point.y - ground) > 0.4f) continue; // keep it level
                    if (!Physics.CheckBox(new Vector3(centre.x, ground + 2.2f, centre.y), new Vector3(3f, 1.5f, room / 2f),
                            Quaternion.LookRotation(new Vector3(outward.x, 0f, outward.y))))
                        return (wall, outward, b);
                }
            throw new AssertionException("No open wall found");
        }

        // A few spots well inside the outline.
        static IEnumerable<Vector2> SpotsInside(CityBuildings.Building b)
        {
            Vector2 min = b.outline.Aggregate(Vector2.Min), max = b.outline.Aggregate(Vector2.Max);
            int found = 0;
            for (int i = 1; i < 12 && found < 12; i++)
                for (int j = 1; j < 12 && found < 12; j++)
                {
                    var p = new Vector2(Mathf.Lerp(min.x, max.x, i / 12f), Mathf.Lerp(min.y, max.y, j / 12f));
                    if (!b.Contains(p)) continue;
                    found++;
                    yield return p;
                }
        }
    }
}
