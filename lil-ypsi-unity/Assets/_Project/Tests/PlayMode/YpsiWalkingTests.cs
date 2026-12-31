using System.Collections;
using LilYpsi.People;
using LilYpsi.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LilYpsi.Tests
{
    /// <summary>Checks getting out, walking around, and getting back in.</summary>
    public class YpsiWalkingTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        protected override float MapNeeded => 1300f;

        WalkingPerson person;
        static string Hint => GameObject.Find("Hint").GetComponent<Text>().text;
        static GetInAndOut Player => Object.FindAnyObjectByType<GetInAndOut>();
        Vector2 Feet => new(person.transform.position.x, person.transform.position.z);

        IEnumerator Tap(Key key)
        {
            yield return Hold(0.1f, key);
            yield return Hold(0.2f);
        }

        IEnumerator GetOut()
        {
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking, "did not get out");
            person = Object.FindAnyObjectByType<WalkingPerson>();
            yield return new WaitForSeconds(0.4f);
        }

        [UnityTest]
        public IEnumerator GetsOutWalksAndGetsBackIn()
        {
            Assert.AreEqual("E  Get out", Hint);
            Vector3 parked = body.position;
            yield return GetOut();
            Assert.AreEqual("E  Get in", Hint);
            Assert.Less(Vector3.Distance(person.transform.position, parked), 4f);
            Photo("walk_beside_car");

            Vector3 from = person.transform.position, ahead = person.transform.forward;
            yield return Hold(3f, Key.W);
            float walked = Vector3.Dot(person.transform.position - from, ahead);
            Assert.That(walked, Is.InRange(4.5f, 7.5f));
            Assert.AreEqual(SurfaceAt(Feet).point.y, person.transform.position.y, 0.15f);
            Assert.Less(Vector3.Distance(parked, body.position), 0.2f, "the parked car moved");
            Photo("walk_down_street");

            yield return Hold(3f, Key.W);
            Assert.AreEqual("", Hint);
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking, "got in from too far away");

            person.MoveTo(from, 90f);
            yield return Hold(0.3f);
            yield return Tap(Key.E);
            Assert.IsFalse(Player.Walking);
            Assert.IsFalse(person.gameObject.activeSelf);
            yield return Hold(3f, Key.W);
            Assert.Greater(car.ForwardSpeed, 5f);
        }

        [UnityTest]
        public IEnumerator RunsTurnsAndJumps()
        {
            yield return GetOut();
            yield return Hold(1f, Key.W, Key.LeftShift);
            Assert.Greater(person.Speed, 5f);
            yield return Hold(0.6f);

            float yaw = person.transform.eulerAngles.y;
            yield return Hold(0.5f, Key.D);
            Assert.That(Mathf.DeltaAngle(yaw, person.transform.eulerAngles.y), Is.InRange(45f, 110f));

            yield return Hold(0.3f);
            float floor = person.transform.position.y, top = floor, until = Time.time + 1.5f;
            Press(Key.Space);
            while (Time.time < until)
            {
                top = Mathf.Max(top, person.transform.position.y);
                yield return null;
            }
            Assert.That(top - floor, Is.InRange(0.7f, 1.2f));
            Assert.IsTrue(person.OnGround);
        }

        [UnityTest]
        public IEnumerator CannotGetOutWhileMoving()
        {
            yield return Hold(2f, Key.W);
            yield return Hold(0.1f, Key.W, Key.E);
            yield return Hold(0.2f, Key.W);
            Assert.IsFalse(Player.Walking);
            Assert.AreEqual("", Hint);
        }

        [UnityTest]
        public IEnumerator GetsOutOnTheOtherSideOfAWall()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            wall.localScale = new Vector3(0.2f, 4f, 8f);
            wall.SetPositionAndRotation(car.transform.TransformPoint(-1.3f, 0f, 0f), car.transform.rotation);
            yield return new WaitForFixedUpdate();
            yield return GetOut();
            Assert.Greater(car.transform.InverseTransformPoint(person.transform.position).x, 0.9f);
        }

        [UnityTest]
        public IEnumerator CannotWalkThroughTheWaterTower()
        {
            yield return GetOut();
            Vector3 tower = GameObject.Find("Water Tower").transform.position;
            var start = new Vector2(tower.x, tower.z + 14f);
            person.MoveTo(SurfaceAt(start).point + Vector3.up * 0.1f, 180f);
            yield return Hold(3f, Key.W, Key.LeftShift);
            Assert.That(Vector2.Distance(Feet, new Vector2(tower.x, tower.z)), Is.InRange(8.5f, 11f));
            Photo("walk_water_tower");
        }

        [UnityTest]
        public IEnumerator FallingInTheRiverPutsYouBackOnLand()
        {
            yield return GetOut();
            // Walk off the east bank, north of the Cross St bridge, heading west.
            Vector2 bank = new(-100f, 40f);
            while (SurfaceAt(bank).point.y > -4.5f) bank += Vector2.left;
            person.MoveTo(SurfaceAt(bank + Vector2.right * 2f).point + Vector3.up * 0.1f, 270f);
            float lowest = 0f, until = Time.time + 8f;
            Press(Key.W);
            while (Time.time < until)
            {
                lowest = Mathf.Min(lowest, person.transform.position.y);
                yield return null;
            }
            yield return Hold(1f);
            Assert.Less(lowest, -5.5f, "never reached the water");
            Assert.Greater(lowest, -7f, "walked along the river bed");
            Assert.Greater(person.transform.position.y, -6.2f);
        }

        [UnityTest]
        public IEnumerator StartingOverPutsYouBackInTheCar()
        {
            Vector3 start = body.position;
            yield return Hold(2.5f, Key.W);
            yield return Hold(3f, Key.Space);
            yield return GetOut();
            yield return Tap(Key.R);
            Assert.IsFalse(Player.Walking);
            Assert.Less(Vector3.Distance(start, body.position), 1f);
        }
    }
}
