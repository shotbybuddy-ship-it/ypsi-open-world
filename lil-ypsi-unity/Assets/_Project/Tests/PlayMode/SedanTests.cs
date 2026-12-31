using System.Collections;
using System.Linq;
using LilYpsi.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks the sedan's lights and wheels, and that its new look changed nothing you can bump into.</summary>
    public class SedanTests : DrivingTest
    {
        protected override string SceneName => "TestDrive";

        [UnityTest]
        public IEnumerator BrakeLightsGlowOnlyWhileBraking()
        {
            var lights = car.GetComponent<CarLights>();
            Transform glow = car.transform.Find("Sedan/Brake glow");
            Assert.IsFalse(lights.BrakeLightsOn);
            yield return Hold(2f, Key.W);
            Assert.IsFalse(lights.BrakeLightsOn);
            TakePicture("sedan_driving", new Vector3(3.2f, 1.6f, -4.6f));
            yield return Hold(0.3f, Key.Space);
            Assert.IsTrue(lights.BrakeLightsOn);
            Assert.IsTrue(glow.gameObject.activeSelf);
            TakePicture("sedan_braking", new Vector3(-2.6f, 1.3f, -4.8f));
            yield return Hold(0.3f);
            Assert.IsFalse(lights.BrakeLightsOn);
            Assert.IsFalse(glow.gameObject.activeSelf);
            yield return Hold(0.3f, Key.S); // S brakes while still rolling forward
            Assert.IsTrue(lights.BrakeLightsOn);
            car.Park();
        }

        [UnityTest]
        public IEnumerator FourWheelsSpinAndFrontWheelsSteer()
        {
            Transform[] wheels = new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" }.Select(n => car.transform.Find(n)).ToArray();
            Quaternion[] before = wheels.Select(w => w.localRotation).ToArray();
            yield return Hold(0.4f, Key.W);
            for (int i = 0; i < 4; i++)
            {
                Assert.Greater(Quaternion.Angle(before[i], wheels[i].localRotation), 5f, wheels[i].name);
                Assert.AreEqual(2, wheels[i].GetComponentsInChildren<MeshRenderer>().Length);
            }
            yield return Hold(0.6f, Key.W, Key.D);
            Assert.Greater(Vector3.Angle(wheels[0].right, car.transform.right), 8f);
            Assert.Less(Vector3.Angle(wheels[2].right, car.transform.right), 1f);
            TakePicture("sedan_front", new Vector3(2.8f, 1.2f, 4.4f));
            TakePicture("sedan_side", new Vector3(5f, 0.8f, 0f));
            TakePicture("practice_scene", new Vector3(-3f, 2.6f, -9f), 60f);
        }

        [UnityTest]
        public IEnumerator CollisionBoxIsUnchanged()
        {
            Collider[] all = car.GetComponentsInChildren<Collider>();
            Assert.AreEqual(1, all.Length);
            var box = (BoxCollider)all[0];
            Assert.Less(Vector3.Distance(new Vector3(1.8f, 0.6f, 4.2f), box.size), 0.001f);
            Assert.Less(Vector3.Distance(new Vector3(0f, 0.15f, 0f), box.center), 0.001f);
            Assert.AreEqual(1200f, body.mass);
            yield return null;
        }

        void TakePicture(string name, Vector3 from, float wide = 40f)
        {
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = wide;
            eye.transform.position = car.transform.TransformPoint(from);
            eye.transform.LookAt(car.transform.position + Vector3.up * 0.1f);
            Photo(name, eye);
            Object.Destroy(eye.gameObject);
        }
    }
}
