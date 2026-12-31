using System.Collections;
using LilYpsi.People;
using LilYpsi.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Checks looking around with the mouse, in the car and on foot.</summary>
    public class YpsiMouseLookTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";

        Mouse mouse;
        static Transform Eye => Camera.main.transform;

        [UnitySetUp]
        public IEnumerator AddMouse()
        {
            mouse = InputSystem.AddDevice<Mouse>();
            yield return null;
        }

        [TearDown]
        public void RemoveMouse()
        {
            InputSystem.RemoveDevice(mouse);
            Cursor.lockState = CursorLockMode.None;
        }

        // The test window has no real mouse to catch, so this stands in for the click.
        static void Click() => Object.FindAnyObjectByType<MouseLook>().NeedsClick = false;

        IEnumerator Move(Vector2 pixels, int steps = 10)
        {
            for (int i = 0; i < steps; i++)
            {
                mouse.MakeCurrent();
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = pixels / steps });
                yield return null;
            }
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return null;
        }

        static float Yaw => Eye.eulerAngles.y;
        static float Pitch => Mathf.DeltaAngle(0f, Eye.eulerAngles.x);

        [UnityTest]
        public IEnumerator NothingMovesBeforeClicking()
        {
            float yaw = Yaw;
            yield return Move(new Vector2(500f, 0f));
            Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, Yaw), 1f);
        }

        [UnityTest]
        public IEnumerator LooksAroundTheCarThenDriftsBack()
        {
            Click();
            float yaw = Yaw, pitch = Pitch, carYaw = body.rotation.eulerAngles.y;
            yield return Move(new Vector2(750f, -100f));
            Assert.AreEqual(90f, Mathf.DeltaAngle(yaw, Yaw), 3f);
            Assert.Greater(Pitch, pitch + 8f, "moving the mouse down should look down");
            Assert.AreEqual(0f, Mathf.DeltaAngle(carYaw, body.rotation.eulerAngles.y), 1f, "the mouse turned the car");
            Photo("mouse_car_side");

            yield return Hold(2f);
            Assert.AreEqual(90f, Mathf.DeltaAngle(yaw, Yaw), 3f, "drifted back while parked");
            yield return Hold(4f, Key.W);
            Assert.AreEqual(0f, Mathf.DeltaAngle(body.rotation.eulerAngles.y, Yaw), 8f, "did not drift back while driving");
        }

        [UnityTest]
        public IEnumerator TurnsThePersonOnFoot()
        {
            yield return Hold(0.1f, Key.E);
            yield return Hold(0.5f);
            Click();
            var person = Object.FindAnyObjectByType<WalkingPerson>();
            float yaw = person.transform.eulerAngles.y;
            yield return Move(new Vector2(-750f, 0f));
            Assert.AreEqual(-90f, Mathf.DeltaAngle(yaw, person.transform.eulerAngles.y), 3f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(person.transform.eulerAngles.y, Yaw), 8f, "the camera is not behind the person");

            Vector3 from = person.transform.position, facing = person.transform.forward;
            yield return Hold(1f, Key.W);
            Assert.Greater(Vector3.Dot(person.transform.position - from, facing), 1.2f);
        }

        [UnityTest]
        public IEnumerator NeverLooksFromUnderTheGround()
        {
            Click();
            yield return Move(new Vector2(0f, 3000f), 30);
            yield return Hold(0.3f);
            Assert.Greater(Eye.position.y, SurfaceAt(new Vector2(Eye.position.x, Eye.position.z)).point.y + 0.2f);
            yield return Move(new Vector2(0f, -6000f), 40);
            Assert.That(Pitch, Is.InRange(60f, 70f));
        }
    }
}
