using System.Collections;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.People;
using LilYpsi.Wayfinding;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>A robbery brings a cruiser to the house, a cruiser gets itself free, and an officer steps out and runs after the player.</summary>
    public class YpsiFootPoliceTests : CrimeTest
    {
        protected override bool Police => true;

        static string Where => string.Join(" | ", Radio.Cars.Select(c => !c.OnDuty ? c.Name + " off" : $"{c.Name} {(c.Responding ? "coming" : "patrol")} {Vector3.Distance(c.Position, Player.Current.position):F0} m away, {c.Recoveries} times stuck, officer {(c.OfficerOut ? $"{c.Officer.Now} {Vector3.Distance(c.Officer.Position, Player.Current.position):F1} m" : "inside")}")) + $", {Wanted.Stars} stars";

        // The whole thing with real keys: rob a quiet house, and the police come, step out and make the arrest.
        [UnityTest]
        [Timeout(240000)]
        public IEnumerator ARobberyBringsACruiserAndAnOfficerWhoMakesTheArrest([Values(0, 13, 25)] int house)
        {
            DispatchCall? call = null;
            Radio.Called += c => call ??= c;
            Crime.Heist.Dice = () => 0.99f;
            Vector3 door = Crime.City.houses[house].door;
            yield return GoIn(house);
            yield return Grab(System.Array.FindIndex(Visits.Room.loot, l => l.kind is LootKind.Jewelry or LootKind.Electronics));
            yield return GoOut();
            Assert.GreaterOrEqual(Wanted.Stars, 1);
            Assert.IsTrue(call.Value.kind is CallKind.Burglary or CallKind.BurglarySeen);
            Assert.Less(Vector3.Distance(call.Value.where, door), 0.1f);
            yield return Until(() => Radio.Cars.Any(c => c.OnDuty && c.Responding), 4f, "nobody was sent");
            float sent = Time.time;
            // They know the house, so waiting at the door is a bad idea.
            for (float end = Time.time + 60f; Time.time < end && !Radio.Cars.Any(c => c.OfficerOut);) yield return null;
            Assert.IsTrue(Radio.Cars.Any(c => c.OfficerOut), "no officer stepped out: " + Where);
            PoliceCar cruiser = Radio.Cars.First(c => c.OfficerOut);
            PoliceOfficer officer = cruiser.Officer;
            Debug.Log($"[Foot] house {house}: officer out after {Time.time - sent:F0} s, {Vector3.Distance(officer.Position, door):F0} m from the door");
            Assert.Less(Vector3.Distance(officer.Position, cruiser.Position), 4f, "beside the car");
            yield return null;
            Assert.IsFalse(cruiser.SirenOn);
            Assert.IsTrue(cruiser.RedLight || cruiser.BlueLight);
            Assert.Less(officer.Body.Uniform, PersonBody.Swat, "a patrol officer");
            Assert.IsNotNull(officer.Body.Rig, "the Mixamo officer is not there");
            bool photo = false, runs = Vector3.Distance(officer.Position, Player.Current.position) > 8f;
            float top = 0f, lift = 0f;
            for (float end = Time.time + 45f; Time.time < end && Jail.State == Custody.Free && !Jail.Arriving;)
            {
                yield return null;
                if (!officer.OnDuty) continue;
                top = Mathf.Max(top, officer.Person.Speed);
                if (officer.Person.OnGround && Physics.Raycast(officer.Position + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    float over = officer.Position.y - ground.point.y;
                    if (over > 0.35f && over > lift) Debug.Log($"[Foot] {over:F2} m over {ground.collider.name}, beside {string.Join(", ", Physics.OverlapSphere(officer.Position, 0.5f).Select(c => c.name))}, {officer.Now}, {Vector3.Distance(officer.Position, cruiser.Position):F1} m from the cruiser, {Vector3.Distance(officer.Position, Player.Current.position):F1} m from the player");
                    lift = Mathf.Max(lift, over);
                }
                if (photo || !officer.Body.Armed || Wanted.Arresting < 0.4f) continue;
                photo = true;
                Shoot("foot_arrest" + house, officer);
            }
            Assert.AreEqual(Custody.Jailed, Jail.State, "no arrest: " + Where);
            if (runs) Assert.Greater(top, 2f);
            Assert.Less(lift, 0.35f, "feet on the ground");
            Assert.AreEqual(0, Crime.HotGoods);
        }

        /// <summary>The alarm goes off while the player is inside: cruisers and officers come to the house, and nobody to the room below.</summary>
        [UnityTest]
        [Timeout(240000)]
        public IEnumerator TheyWaitOutsideForSomebodyInAHouse()
        {
            Crime.Heist.Dice = () => 0.99f;
            Vector3 door = Crime.City.houses[13].door;
            yield return GoIn(13);
            yield return Grab(System.Array.FindIndex(Visits.Room.loot, l => l.kind == LootKind.Safe));
            Assert.AreEqual(1, Wanted.Stars);
            float from = Time.time;
            PoliceOfficer Waiting() => Radio.Cars.Where(c => c.OfficerOut).Select(c => c.Officer).FirstOrDefault(o => Vector3.Distance(o.Position, door) < PoliceOfficer.PostAway + 2.5f && o.Person.Speed < 0.5f);
            while (Time.time - from < 75f && Waiting() == null)
            {
                yield return null;
                foreach (PoliceCar c in Radio.Cars.Where(c => c.OnDuty)) Assert.Greater(c.Position.y, door.y - 30f, "a cruiser went for the room");
            }
            PoliceOfficer officer = Waiting();
            Assert.IsNotNull(officer, "nobody waits outside: " + Where);
            Debug.Log($"[Foot] waiting at the porch after {Time.time - from:F0} s");
            yield return new WaitForSeconds(12f);
            Assert.AreEqual((1, Custody.Free, true), (Wanted.Stars, Jail.State, Visits.Inside), "they wait, and nobody is arrested through a wall");
            Assert.Less(Vector3.Distance(officer.Position, door), PoliceOfficer.PostAway + 3f, "still there");
            Assert.Greater(Vector3.Dot(officer.Person.transform.forward, (door - officer.Position).normalized), 0.6f, "eyes on the door");
            yield return GoOut();
            Assert.Less(Vector3.Distance(Player.Current.position, door), 0.6f);
            yield return Until(() => !Visits.Fading, 2f, "still dark");
            Shoot("foot_waiting", officer);
            yield return Until(() => officer.SeesSuspect || Radio.InSight, 3f, "did not notice: " + Where);
            Assert.AreEqual(Custody.Free, Jail.State, "a fair moment to run");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator AnOfficerRunsAfterAPlayerOnFootAndGoesBackWhenItIsOver()
        {
            yield return PutBehind(16f, 1);
            PoliceCar cruiser = Radio.Cars[0];
            Player.WalkFrom(car.transform.position - car.transform.right * 1.8f, car.transform.eulerAngles.y);
            yield return Until(() => cruiser.OfficerOut, 6f, "did not step out: " + Where);
            PoliceOfficer officer = cruiser.Officer;
            Vector3 door = cruiser.transform.InverseTransformPoint(officer.Position);
            Assert.That(door.x, Is.InRange(-2.6f, -0.9f), "on the driver's side");
            Press(Key.W, Key.LeftShift); // run for it
            Vector3 from = officer.Position;
            float ahead = Vector3.Distance(from, Player.Current.position), run = 0f, seen = 0f, time = 0f;
            bool photo = false;
            for (; time < 7f && Jail.State == Custody.Free; time += Time.deltaTime)
            {
                yield return null;
                if (officer.Body.Pose == LilYpsi.People.Pose.Sprint) run += Time.deltaTime;
                if (officer.SeesSuspect) seen += Time.deltaTime;
                if (!photo && run > 1.5f) { photo = true; Shoot("foot_chase", officer); }
            }
            Press();
            Assert.Greater(run, 2.5f, "does not run: " + Where);
            Assert.Greater(seen, time * 0.6f);
            Assert.Greater(Vector3.Distance(from, officer.Position), 12f);
            Assert.Less(Vector3.Distance(officer.Position, Player.Current.position), ahead + 5f, "keeps up, if not quite as fast");
            Assert.Less(cruiser.Car.GetComponent<Rigidbody>().linearVelocity.magnitude, 0.5f, "the cruiser waits");

            // Forgiven: back to the car, and it drives on.
            Wanted.Clear();
            yield return Until(() => officer.Now != PoliceOfficer.Duty.Chasing && officer.Now != PoliceOfficer.Duty.Searching, 2f, "still after the player");
            yield return Until(() => !cruiser.OfficerOut, 18f, "did not get back in");
            Vector3 parked = cruiser.Position;
            yield return Until(() => !cruiser.OnDuty || Vector3.Distance(parked, cruiser.Position) > 5f, 15f, "the cruiser stays there for ever");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ThreeStarsBringSwat()
        {
            yield return PutBehind(14f, 3);
            Player.WalkFrom(car.transform.position - car.transform.right * 1.8f, car.transform.eulerAngles.y + 180f);
            yield return Until(() => Radio.Cars.Any(c => c.OfficerOut), 8f, "did not step out: " + Where);
            Assert.AreEqual(PersonBody.Swat, Radio.Cars.First(c => c.OfficerOut).Officer.Body.Uniform);
            yield return Until(() => Wanted.Arresting > 0.3f, 12f, "did not get close: " + Where);
            Shoot("foot_swat", Radio.Cars.Where(c => c.OfficerOut).Select(c => c.Officer).OrderBy(o => Vector3.Distance(o.Position, Player.Current.position)).First());
            yield return Until(() => Jail.State == Custody.Jailed, 6f, "no arrest: " + Where);
        }

        // The owner's bug: nose first against a parked car, lights on, for ever.
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ACruiserGetsAwayFromAParkedCar()
        {
            yield return PutBehind(4.9f, 1); // bumper to bumper with the player's parked car
            PoliceCar cruiser = Radio.Cars[0];
            // The player is far away, so it has to drive on.
            Player.WalkFrom(car.transform.position + car.transform.forward * 110f + Vector3.up, 0f);
            Radio.Call(CallKind.HouseAlarm, Player.Current.position);
            Vector3 stuck = cruiser.Position;
            float start = Time.time;
            yield return Until(() => !cruiser.OnDuty || Vector3.Distance(cruiser.Position, stuck) > 14f, 25f, "still stuck: " + Where);
            Assert.IsTrue(cruiser.OnDuty, "taken away in front of the player instead of driving around");
            Debug.Log($"[Foot] free after {Time.time - start:F1} s, {cruiser.Recoveries} recoveries");
            Assert.Less(Vector3.Dot(cruiser.transform.up, Vector3.down), 0f);
        }

        // Against something that no eye sees coming, like a wall: back out within a few seconds.
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ACruiserBacksOutWhenItGetsNowhere()
        {
            yield return PutBehind(40f, 1);
            PoliceCar cruiser = Radio.Cars[0];
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(cruiser.Position + cruiser.transform.forward * 3f, cruiser.transform.rotation);
            wall.transform.localScale = new Vector3(5f, 4f, 0.5f);
            bool back = false;
            Vector3 stuck = cruiser.Position;
            for (float end = Time.time + 6f; Time.time < end && !back;) { yield return null; back = cruiser.Car.ForwardSpeed < -0.8f; }
            Assert.IsTrue(back, "never backed out: " + Where);
            yield return Until(() => !cruiser.OnDuty || Vector3.Distance(cruiser.Position, stuck) > 9f, 25f, "still there: " + Where);
            Object.Destroy(wall);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AStuckCruiserNeverBlocksTheNextCall()
        {
            yield return PutBehind(12f, 1);
            PoliceCar stuck = Radio.Cars[0];
            // On its roof, right in front of the player: it cannot be taken away, and it cannot come.
            stuck.Car.Hold(true);
            for (float end = Time.time + 12f; Time.time < end && !Radio.Cars.Any(c => c != stuck && c.OnDuty && c.Responding);)
            {
                stuck.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
                stuck.transform.position = car.transform.position + Camera.main.transform.forward * 12f + Vector3.up;
                Wanted.Level.Reveal(10f);
                yield return null;
            }
            Assert.IsTrue(Radio.Cars.Any(c => c != stuck && c.OnDuty && c.Responding), "nobody else was sent: " + Where);
        }

        // A cruiser on the road behind the player's car, after them with some stars.
        IEnumerator PutBehind(float metres, int stars)
        {
            yield return Until(() => Radio.Cars.Count(c => c.OnDuty) == 2, 5f, "no patrols");
            Wanted.Offend(stars == 1 ? Offence.HouseAlarm : Offence.Jailbreak, car.transform.position);
            if (stars == 3) Wanted.Offend(Offence.RammedCruiser, car.transform.position);
            Assert.AreEqual(stars, Wanted.Stars);
            Vector3 way = car.transform.forward, spot = car.transform.position - way * metres;
            spot.y = SurfaceAt(Gps.Flat(spot)).point.y;
            Radio.Cars[0].PutAt(spot, Gps.Flat(way).normalized);
            Radio.Cars[0].Send(true, 0);
            Physics.SyncTransforms();
        }

        static void Shoot(string name, PoliceOfficer officer)
        {
            PhotoOfScreen(name);
            var eye = new GameObject("Eye").AddComponent<Camera>();
            eye.fieldOfView = 45f;
            eye.transform.position = officer.transform.TransformPoint(new Vector3(2.2f, 1.6f, 2.6f));
            eye.transform.LookAt(officer.Position + Vector3.up * 1f);
            Photo(name + "_close", eye);
            Object.Destroy(eye.gameObject);
        }
    }
}
