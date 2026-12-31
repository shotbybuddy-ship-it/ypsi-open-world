using System.Collections;
using System.Linq;
using LilYpsi.Streaming;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks that both diners are in place, solid, and can be driven up to from the street.</summary>
    public class YpsiDinersTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override float MapNeeded => 1100f;

        [UnityTest]
        public IEnumerator DrivesIntoRoysLotAndTheWallStopsTheCar()
        {
            Transform diner = GameObject.Find("Roys Squeeze Inn").transform;
            yield return GoTo(diner);
            Vector2 toDiner = Flat(diner.forward);
            Place(Flat(diner.TransformPoint(-10f, 0f, -29f)), toDiner);
            yield return Hold(2.6f, Key.W);
            Assert.Greater(diner.InverseTransformPoint(body.position).z, -19.5f, "did not get over the curb");
            Assert.Greater(body.transform.up.y, 0.95f);
            Place(Flat(diner.TransformPoint(0f, 0f, -16f)), toDiner);
            yield return Hold(3f, Key.W);
            Assert.Less(diner.InverseTransformPoint(body.position).z, -5f);
        }

        static Vector2 Flat(Vector3 v) => new(v.x, v.z);

        IEnumerator GoTo(Transform diner)
        {
            Vector3 street = diner.TransformPoint(0f, 1f, -29f);
            streamer.Jump(new MapManifest.Spot { name = diner.name, x = street.x, y = street.y, z = street.z, facing = 72f });
            yield return MapToLoad();
        }

        [UnityTest]
        public IEnumerator DrivesFromProspectStreetToTheChickInn()
        {
            Place(new Vector2(578f, 805f), Vector2.up);
            yield return Hold(3.2f, Key.W);
            Assert.Greater(body.position.z, 826f);
            Assert.Greater(body.transform.up.y, 0.95f);
            Vector3 diner = GameObject.Find("Chick Inn").transform.position;
            Place(new Vector2(diner.x + 6f, diner.z - 21f), Vector2.up);
            yield return Hold(4f, Key.W);
            Assert.Less(body.position.z, diner.z - 3f);
        }

        [UnityTest]
        public IEnumerator StandOnFreeLandAndLookRight()
        {
            foreach (string name in new[] { "Roys Squeeze Inn", "Chick Inn" })
            {
                Transform place = GameObject.Find(name).transform;
                yield return GoTo(place);
                Collider[] inside = Physics.OverlapBox(place.TransformPoint(0f, 3f, -4f), new Vector3(17f, 5f, 14f), place.rotation);
                Assert.IsEmpty(inside.Where(c => c.name.StartsWith("Buildings") || c.name.StartsWith("Road")).Select(c => c.name));
            }
            // Sign poles, posts and walls: nothing of either diner reaches down onto a street.
            foreach (string name in new[] { "Roys Squeeze Inn", "Chick Inn" })
            {
                Transform place = GameObject.Find(name).transform;
                yield return GoTo(place);
                foreach (MeshFilter part in place.GetComponentsInChildren<MeshFilter>())
                    foreach (Vector3 v in part.sharedMesh.vertices.Select(part.transform.TransformPoint).Distinct())
                    {
                        RaycastHit road = Physics.RaycastAll(new Vector3(v.x, 200f, v.z), Vector3.down, 300f).FirstOrDefault(h => h.collider.name == "Roads");
                        if (road.collider != null) Assert.IsFalse(v.y - road.point.y is > 0.3f and < 3f, $"{part.name} stands on a street at {v}");
                    }
            }

            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = 50f;
            eye.farClipPlane = 2000f;
            yield return GoTo(GameObject.Find("Roys Squeeze Inn").transform);
            Look("diner_roys", "Roys Squeeze Inn", new Vector3(-9f, 1.8f, -17f), new Vector3(1f, 2.8f, 0f));
            Look("diner_roys_side", "Roys Squeeze Inn", new Vector3(16f, 3f, -7f), new Vector3(0f, 2.2f, 0f));
            Look("diner_roys_street", "Roys Squeeze Inn", new Vector3(-28f, 5f, -31f), new Vector3(6f, 1.5f, -6f));
            yield return GoTo(GameObject.Find("Chick Inn").transform);
            Look("diner_chick", "Chick Inn", new Vector3(-13f, 1.8f, -17f), new Vector3(0f, 3f, 0f));
            Look("diner_chick_side", "Chick Inn", new Vector3(17f, 2.6f, -14f), new Vector3(0f, 2.6f, -2f));
            Look("diner_chick_street", "Chick Inn", new Vector3(-25f, 4f, -37f), new Vector3(-4f, 2.6f, -8f));
            yield return null;

            void Look(string picture, string name, Vector3 from, Vector3 at)
            {
                Transform diner = GameObject.Find(name).transform;
                eye.transform.position = diner.TransformPoint(from);
                eye.transform.LookAt(diner.TransformPoint(at));
                Photo(picture, eye);
            }
        }
    }
}
