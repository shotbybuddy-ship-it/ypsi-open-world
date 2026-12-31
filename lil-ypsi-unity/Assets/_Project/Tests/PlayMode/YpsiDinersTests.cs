using System.Collections;
using System.Linq;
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
            Vector3 diner = GameObject.Find("Roys Squeeze Inn").transform.position;
            Place(new Vector2(430f, -545f), Vector2.up);
            yield return Hold(2.6f, Key.W);
            Assert.Greater(body.position.z, -536f, "did not get over the curb");
            Assert.Greater(body.transform.up.y, 0.95f);
            Place(new Vector2(diner.x, diner.z - 16f), Vector2.up);
            yield return Hold(3f, Key.W);
            Assert.Less(body.position.z, diner.z - 5f);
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
                Bounds lot = GameObject.Find(name + " Lot").GetComponent<Collider>().bounds;
                Collider[] inside = Physics.OverlapBox(lot.center + Vector3.up * 3f, new Vector3(lot.extents.x - 0.5f, 5f, lot.extents.z - 6f));
                Assert.IsEmpty(inside.Where(c => c.name.StartsWith("Buildings") || c.name.StartsWith("Road")).Select(c => c.name));
            }
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = 50f;
            eye.farClipPlane = 2000f;
            Look("diner_roys", "Roys Squeeze Inn", new Vector3(-9f, 1.8f, -17f), new Vector3(1f, 2.8f, 0f));
            Look("diner_roys_side", "Roys Squeeze Inn", new Vector3(16f, 3f, -7f), new Vector3(0f, 2.2f, 0f));
            Look("diner_roys_street", "Roys Squeeze Inn", new Vector3(-28f, 5f, -31f), new Vector3(6f, 1.5f, -6f));
            Look("diner_chick", "Chick Inn", new Vector3(-13f, 1.8f, -17f), new Vector3(0f, 3f, 0f));
            Look("diner_chick_side", "Chick Inn", new Vector3(17f, 2.6f, -14f), new Vector3(0f, 2.6f, -2f));
            Look("diner_chick_street", "Chick Inn", new Vector3(-25f, 4f, -37f), new Vector3(-4f, 2.6f, -8f));
            yield return null;

            void Look(string picture, string name, Vector3 from, Vector3 at)
            {
                Vector3 diner = GameObject.Find(name).transform.position;
                eye.transform.position = diner + from;
                eye.transform.LookAt(diner + at);
                Photo(picture, eye);
            }
        }
    }
}
