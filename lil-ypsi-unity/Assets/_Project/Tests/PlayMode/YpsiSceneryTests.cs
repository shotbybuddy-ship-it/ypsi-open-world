using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LilYpsi.MapData;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks that trees and streetlights stand in sensible places and cannot be bumped into.</summary>
    public class YpsiSceneryTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override float MapNeeded => 2300f;

        [UnityTest]
        public IEnumerator TreesAndLampsStandOnGrassClearOfEverything()
        {
            var scenery = AssetDatabase.LoadAssetAtPath<CityScenery>("Assets/_Project/Data/Ypsi/YpsiScenery.asset");
            Assert.Greater(scenery.spots.Count(s => s.kind < 5), 1500);
            Assert.Greater(scenery.spots.Count(s => s.kind >= 5), 400);
            var bad = new List<string>();
            foreach (CityScenery.Spot spot in scenery.spots)
            {
                // The first thing from above must be the grass it stands on, not a roof, road or sidewalk.
                Vector3 p = spot.position;
                if (!Physics.Raycast(new Vector3(p.x, 150f, p.z), Vector3.down, out RaycastHit hit, 300f)) bad.Add($"{p}: nothing");
                else if (!hit.collider.name.StartsWith("Grass")) bad.Add($"{p}: {hit.collider.name}");
                else if (Mathf.Abs(hit.point.y - p.y) > 0.35f) bad.Add($"{p}: {hit.point.y - p.y:F2} m off the ground");
            }
            Assert.IsEmpty(bad);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SceneryIsDrawnAndHasNoColliders()
        {
            var drawer = Object.FindAnyObjectByType<SceneryDrawer>();
            Assert.IsEmpty(drawer.GetComponentsInChildren<Collider>());
            yield return null;
            Debug.Log($"[Streets] {drawer.Drawn} trees and lamps drawn at the start");
            Assert.Greater(drawer.Drawn, 100);

            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = 55f;
            eye.farClipPlane = 3000f;
            Look("scenery_depot_town", new Vector2(-40f, -22f), 1.7f, new Vector2(30f, -4f), 3f);
            Look("scenery_homes", new Vector2(-700f, -160f), 14f, new Vector2(-760f, -110f), 2f);
            Look("scenery_street", new Vector2(-640f, -196f), 2f, new Vector2(-760f, -110f), 4f);
            Look("scenery_michigan_ave", new Vector2(-330f, -551f), 1.7f, new Vector2(-400f, -545f), 5f);
            Look("scenery_city", new Vector2(-330f, -900f), 170f, new Vector2(-330f, -500f), 0f);

            void Look(string name, Vector2 from, float up, Vector2 at, float atUp)
            {
                eye.transform.position = SurfaceAt(from).point + Vector3.up * up;
                eye.transform.LookAt(SurfaceAt(at).point + Vector3.up * atUp);
                Photo(name, eye);
            }
        }
    }
}
