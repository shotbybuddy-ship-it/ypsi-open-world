using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Opens the TestDrive scene and drives it with pretend key presses.</summary>
    public class TestDriveTests : DrivingTest
    {
        protected override string SceneName => "TestDrive";

        [UnityTest]
        public IEnumerator CarSitsStillOnItsWheels()
        {
            Vector3 before = body.position;
            yield return Hold(1.5f);
            Assert.AreEqual(4, car.WheelsOnGround);
            Assert.Less(Vector3.Distance(before, body.position), 0.05f);
        }

        [UnityTest]
        public IEnumerator DrivesForwardThenSpaceStopsIt()
        {
            float startZ = body.position.z;
            yield return Hold(3f, Key.W);
            Debug.Log($"[TestDrive] after 3 s of W: {car.ForwardSpeed:F1} m/s, {body.position.z - startZ:F1} m");
            Assert.Greater(car.ForwardSpeed, 8f);
            Assert.Greater(body.position.z - startZ, 12f);
            Photo("driving");
            yield return Hold(2.5f, Key.Space);
            Assert.Less(Mathf.Abs(car.ForwardSpeed), 0.2f);
        }

        [UnityTest]
        public IEnumerator Reverses()
        {
            float startZ = body.position.z;
            yield return Hold(2f, Key.S);
            Assert.Less(body.position.z - startZ, -3f);
        }

        [UnityTest]
        public IEnumerator SteersBothWaysWithoutTipping([Values(Key.A, Key.D)] Key key)
        {
            yield return Hold(1.5f, Key.W);
            yield return Hold(1f, Key.W, key);
            float yaw = Mathf.DeltaAngle(0f, body.rotation.eulerAngles.y);
            Debug.Log($"[TestDrive] yaw after 1 s of {key}: {yaw:F0}");
            Assert.Greater(key == Key.D ? yaw : -yaw, 10f);
            yield return Hold(3f, Key.W, key);
            Assert.Greater(body.transform.up.y, 0.9f);
        }

        [UnityTest]
        public IEnumerator BlocksAreSolid()
        {
            Transform block = GameObject.Find("Block_Crash").transform;
            body.position = new Vector3(block.position.x, body.position.y, block.position.z - 25f);
            yield return Hold(4f, Key.W);
            Assert.Less(body.position.z, block.position.z);
            Assert.Greater(body.position.z, block.position.z - 10f);
        }

        [UnityTest]
        public IEnumerator CameraStaysBehindTheCar()
        {
            yield return Hold(3f, Key.W);
            Transform cam = Camera.main.transform;
            Assert.Less(Vector3.Distance(cam.position, body.position), 10f);
            Assert.Greater(Vector3.Dot(cam.forward, body.transform.forward), 0.8f);
        }

    }
}
