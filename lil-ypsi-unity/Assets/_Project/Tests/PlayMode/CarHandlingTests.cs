using System.Collections;
using LilYpsi.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>
    /// How the player's car drives, in numbers: launch, corners, brakes, reverse and the handbrake. All with
    /// real key presses, on a big empty floor above the practice scene.
    /// </summary>
    public class CarHandlingTests : DrivingTest
    {
        const float Mph = 0.44704f, Forty = 40f * Mph;
        protected override string SceneName => "TestDrive";

        [UnitySetUp]
        public IEnumerator OnAnEmptyFloor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, 60f, 0f);
            floor.transform.localScale = new Vector3(1600f, 1f, 1600f);
            Physics.SyncTransforms();
            body.position = new Vector3(0f, 61.2f, 0f);
            body.rotation = Quaternion.identity;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            yield return Hold(0.8f);
            Assert.AreEqual(4, car.WheelsOnGround);
        }

        float Slip()
        {
            Vector3 way = body.linearVelocity;
            way.y = 0f;
            return way.magnitude < 1f ? 0f : Vector3.Angle(way, car.transform.forward);
        }

        void Roll(float speed) => body.linearVelocity = car.transform.forward * speed;

        /// <summary>Steps of the physics until something is true. Seconds, or a failed test.</summary>
        IEnumerator Until(System.Func<bool> done, float most, string what, System.Action<float> time = null, System.Action each = null)
        {
            float t = 0f;
            while (!done())
            {
                Assert.Less(t, most, what);
                yield return new WaitForFixedUpdate();
                t += Time.fixedDeltaTime;
                each?.Invoke();
            }
            time?.Invoke(t);
        }

        [UnityTest]
        public IEnumerator FortyMilesAnHourComesQuicklyAndTopSpeedStaysReal()
        {
            float twenty = 0f, more = 0f;
            Press(Key.W);
            yield return Until(() => car.ForwardSpeed > Forty / 2f, 1.3f, "a slow launch", t => twenty = t);
            yield return Until(() => car.ForwardSpeed > Forty, 2f, "slow to 40 mph", t => more = t);
            Debug.Log($"[Handling] 0-20 mph in {twenty:F2} s, 0-40 mph in {twenty + more:F2} s");
            Assert.That(twenty + more, Is.InRange(1.4f, 2.7f));
            yield return new WaitForSeconds(9f);
            Debug.Log($"[Handling] top speed {car.ForwardSpeed / Mph:F0} mph");
            Assert.That(car.ForwardSpeed / Mph, Is.InRange(58f, 70f));
        }

        [UnityTest]
        public IEnumerator TurnsAroundOnMichiganAvenue()
        {
            Press(Key.W, Key.D);
            float left = 0f, right = 0f, turned = 0f, last = 0f, time = 0f;
            yield return Until(() => turned > 180f, 4f, "a slow U-turn", t => time = t, () =>
            {
                turned += Mathf.DeltaAngle(last, body.rotation.eulerAngles.y);
                last = body.rotation.eulerAngles.y;
                (left, right) = (Mathf.Min(left, body.position.x), Mathf.Max(right, body.position.x));
            });
            Debug.Log($"[Handling] U-turn from standing: {right - left:F1} m wide in {time:F1} s");
            Assert.Less(right - left, 12f, "too wide for a city street");
        }

        [UnityTest]
        public IEnumerator CornersSharplyAtCitySpeed([Values(9f, 14f)] float speed)
        {
            Roll(speed);
            Press(Key.W, Key.A);
            float time = 0f, worst = 0f;
            yield return Until(() => Mathf.DeltaAngle(0f, body.rotation.eulerAngles.y) < -90f, 2.2f, "a wide corner", t => time = t, () => worst = Mathf.Max(worst, Slip()));
            Debug.Log($"[Handling] 90 degrees from {speed} m/s: {time:F2} s, {-body.position.x:F1} m aside, slips {worst:F0} degrees");
            Assert.Less(-body.position.x, speed < 10f ? 11f : 19f);
            Assert.Less(worst, 20f, "slides without the handbrake");
        }

        [UnityTest]
        public IEnumerator StaysPlantedAtHighSpeed()
        {
            Roll(28f);
            Press(Key.W, Key.D);
            float worst = 0f, up = 1f;
            for (float t = 0f; t < 2.5f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                (worst, up) = (Mathf.Max(worst, Slip()), Mathf.Min(up, car.transform.up.y));
            }
            Debug.Log($"[Handling] full steering at 63 mph: slips {worst:F0} degrees, turned {body.rotation.eulerAngles.y:F0}");
            Assert.Less(worst, 15f, "spins out");
            Assert.Greater(up, 0.95f, "tips over");
            Assert.That(body.rotation.eulerAngles.y, Is.InRange(20f, 100f));
            yield return Hold(0.8f, Key.W);
            Assert.AreEqual(0f, body.angularVelocity.y, 0.08f, "does not go straight again");
        }

        [UnityTest]
        public IEnumerator BrakesHard()
        {
            Roll(Forty);
            Vector3 from = body.position;
            Press(Key.S);
            float time = 0f;
            yield return Until(() => car.ForwardSpeed < 0.5f, 2f, "coasts for ever", t => time = t);
            float far = Vector3.Distance(from, body.position);
            Debug.Log($"[Handling] 40 mph to nothing: {far:F1} m in {time:F2} s");
            Assert.Less(far, 14f);
            Assert.Less(Slip(), 5f);
        }

        [UnityTest]
        public IEnumerator BrakeTurnsIntoReverseAndBackWithoutAPause()
        {
            Roll(12f);
            Press(Key.S);
            yield return Until(() => car.ForwardSpeed < 2f * Mph, 1.5f, "weak brakes");
            float back = 0f, forth = 0f;
            yield return Until(() => car.ForwardSpeed < -2f, 0.6f, "a pause before reverse", t => back = t);
            yield return new WaitForSeconds(1f);
            Assert.Less(car.ForwardSpeed, -8f, "a slow reverse");
            Press(Key.W);
            yield return Until(() => car.ForwardSpeed > -2f * Mph, 1.5f, "gas does not brake the reverse");
            yield return Until(() => car.ForwardSpeed > 2f, 0.6f, "a pause before going forward", t => forth = t);
            Debug.Log($"[Handling] 2 mph forward to 2 m/s back in {back:F2} s, the other way in {forth:F2} s");
            Assert.Less(back, 0.45f);
            Assert.Less(forth, 0.45f);
        }

        [UnityTest]
        public IEnumerator ReverseIsQuickAndTurnsTight()
        {
            yield return Hold(1.2f, Key.S);
            Debug.Log($"[Handling] reverse after 1.2 s: {-car.ForwardSpeed:F1} m/s");
            Assert.Less(car.ForwardSpeed, -7f);
            Roll(-5f);
            float yaw = body.rotation.eulerAngles.y;
            yield return Hold(1f, Key.S, Key.D);
            float turned = Mathf.DeltaAngle(yaw, body.rotation.eulerAngles.y);
            Debug.Log($"[Handling] reversing with full steering for 1 s: {turned:F0} degrees");
            Assert.Less(turned, -55f);
        }

        [UnityTest]
        public IEnumerator TheHandbrakeTakesACornerAndGivesTheGripBack([Values(Key.A, Key.D)] Key key)
        {
            float side = key == Key.D ? 1f : -1f, time = 0f, calm = 0f;
            float yaw() => side * Mathf.DeltaAngle(0f, body.rotation.eulerAngles.y);
            Roll(16f);
            Press(key, Key.Space);
            yield return Until(() => yaw() > 80f, 1.4f, "the tail does not come out", t => time = t);
            Assert.IsTrue(car.Sliding);
            Assert.Greater(Slip(), 25f, "it only turned, it did not slide");
            Press(Key.W);
            yield return Until(() => !car.Sliding, 0.1f, "slides on after letting go");
            yield return Until(() => Slip() < 10f && Mathf.Abs(body.angularVelocity.y) < 0.3f, 1.3f, "no grip after letting go", t => calm = t);
            Debug.Log($"[Handling] handbrake corner {key}: 80 degrees in {time:F2} s, straight again {calm:F2} s later at {yaw():F0} degrees and {car.ForwardSpeed:F1} m/s");
            Assert.That(yaw(), Is.InRange(75f, 125f), "it spun on");
            float speed = car.ForwardSpeed;
            Assert.Greater(speed, 5f, "all speed is gone after the corner");
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(car.ForwardSpeed, speed + 1.5f, "the engine is dead after the slide");
        }

        [UnityTest]
        public IEnumerator AJTurnPointsTheOtherWay()
        {
            Roll(-12f);
            Press(Key.D, Key.Space);
            float time = 0f;
            yield return Until(() => Mathf.Abs(Mathf.DeltaAngle(180f, body.rotation.eulerAngles.y)) < 15f, 2f, "no half turn", t => time = t);
            Press(Key.W);
            yield return new WaitForSeconds(0.9f);
            Debug.Log($"[Handling] J-turn: {time:F2} s, then {car.ForwardSpeed:F1} m/s forward, at {body.rotation.eulerAngles.y:F0} degrees");
            Assert.Greater(car.ForwardSpeed, 5f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(180f, body.rotation.eulerAngles.y)), 45f, "spun too far");
            Assert.Greater(car.transform.up.y, 0.95f);
        }

        [UnityTest]
        public IEnumerator SteeringBackCatchesTheSlide()
        {
            Roll(18f);
            yield return Hold(0.35f, Key.D, Key.Space);
            float most = body.angularVelocity.y;
            Assert.Greater(most, 1.2f, "no yaw from a short pull");
            yield return Hold(0.12f, Key.A, Key.Space);
            Assert.Less(body.angularVelocity.y, most * 0.5f);
            yield return Hold(1f, Key.W);
            Assert.Less(Slip(), 10f);
        }
    }
}
