using System.Collections;
using System.Linq;
using LilYpsi.Admin;
using LilYpsi.Combat;
using LilYpsi.Core;
using LilYpsi.Creator;
using LilYpsi.Crime;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Player;
using LilYpsi.UI;
using LilYpsi.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>The tools for filming: the Drone Cam, the clean picture and the light.</summary>
    public abstract class FilmingTest : OnlineTest
    {
        protected static DroneCam Drone => The<DroneCam>();
        protected static CleanFeed Feed => The<CleanFeed>();
        protected static Transform Eye => Camera.main.transform;

        [OneTimeSetUp]
        public void WaitForShaders() => UnityEditor.ShaderUtil.allowAsyncCompilation = false;
        [OneTimeTearDown]
        public void DoNotWaitForShaders() => UnityEditor.ShaderUtil.allowAsyncCompilation = true;
        [TearDown]
        public void Land() => CityClock.StopFilming();
    }

    /// <summary>Alone, with the staff PIN.</summary>
    public class YpsiFilmingTests : FilmingTest
    {
        IEnumerator Staff()
        {
            yield return Unlock();
            Assert.IsTrue(Admin.Unlocked);
        }

        IEnumerator TakeOff()
        {
            Admin.Drone.onClick.Invoke();
            yield return null;
            Assert.IsTrue(Drone.Flying && !Admin.Open);
            Drone.NeedsClick = false;
        }

        [UnityTest]
        public IEnumerator TheDroneFliesAndThePlayerStays()
        {
            yield return Staff();
            yield return Tap(Key.Escape);
            yield return Tap(Key.E);
            Assert.IsTrue(Player.Walking);
            var combat = The<PlayerCombat>();
            var usual = (Camera.main.fieldOfView, Camera.main.nearClipPlane);
            Vector3 home = Player.Current.position, parked = body.position;
            yield return Tap(Key.F9);
            yield return TakeOff();
            Assert.IsTrue(Drone.Panel.activeInHierarchy && Controls.InMenu && !The<FollowCamera>().enabled && !The<MouseLook>().enabled);
            Assert.IsTrue(!The<PlayerHealth>().CanBeHurt && The<WantedManager>().Filming && !combat.Ready);

            // Starts softly, and glides on after the key is up.
            Vector3 from = Eye.position;
            yield return Hold(0.1f, Key.W);
            float early = Drone.Velocity.magnitude;
            yield return Hold(1.4f, Key.W);
            float later = Drone.Velocity.magnitude;
            Assert.Less(early, later * 0.5f, "no jerk");
            Assert.Greater(Vector3.Distance(from, Eye.position), 5f);
            yield return Hold(0.15f);
            Assert.Greater(Drone.Velocity.magnitude, later * 0.4f, "glides on");
            yield return Hold(2f);
            Assert.Less(Drone.Velocity.magnitude, 0.3f, "and stops");

            from = Eye.position;
            yield return Hold(1f, Key.E);
            Assert.Greater(Eye.position.y, from.y + 3f, "E is up");
            float high = Eye.position.y;
            yield return Hold(1f);
            yield return Hold(0.8f, Key.Q);
            yield return Hold(0.6f);
            Assert.Less(Eye.position.y, high + 4f);
            from = Eye.position;
            yield return Hold(1f, Key.E, Key.C);
            Assert.That(Vector3.Distance(from, Eye.position), Is.InRange(0.3f, 3f), "a crawl");
            yield return Hold(1f);
            float speed = Drone.Speed;
            yield return Hold(0.5f, Key.Equals);
            yield return Hold(0.1f);
            Assert.Greater(Drone.Speed, speed);

            Assert.Less(Vector3.Distance(home, Player.Current.position), 0.1f, "the player stays");
            Assert.Less(Vector3.Distance(parked, body.position), 0.1f, "the car too");
            PhotoOfScreen("drone_flying");

            // The staff menu opens over it, and the drone waits.
            yield return Tap(Key.F9);
            Assert.IsTrue(Admin.Open && Drone.Flying);
            yield return Tap(Key.Escape);
            Assert.IsTrue(!Admin.Open && Drone.Flying, "Esc closes only the menu");

            Drone.ExitButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(!Drone.Flying && !Drone.Panel.activeSelf && !Controls.InMenu && The<FollowCamera>().enabled && The<MouseLook>().enabled);
            Assert.IsTrue(The<PlayerHealth>().CanBeHurt && !The<WantedManager>().Filming && streamer.Eye == null);
            Assert.AreEqual(usual.nearClipPlane, Camera.main.nearClipPlane);
            Assert.AreEqual(usual.fieldOfView, Camera.main.fieldOfView, 1f);
            yield return Hold(1f, Key.W);
            yield return Hold(0.1f);
            Assert.Greater(Vector3.Distance(home, Player.Current.position), 1f, "walks again");
            Assert.Less(Vector3.Distance(Eye.position, Player.Current.position), 8f);

            // Esc leads out as well, and so does the end of the staff time.
            yield return Tap(Key.F9);
            yield return TakeOff();
            yield return Tap(Key.Escape);
            Assert.IsTrue(!Drone.Flying && !Controls.InMenu, "Esc lands it");
            yield return Tap(Key.F9);
            yield return TakeOff();
            Drone.gameObject.SetActive(false);
            Assert.IsTrue(!Drone.Flying && !Controls.InMenu && The<FollowCamera>().enabled, "never stuck");
            Drone.gameObject.SetActive(true);
        }

        [UnityTest]
        public IEnumerator HidesEverythingForACleanPicture()
        {
            Canvas[] Screens() => Object.FindObjectsByType<Canvas>().Where(c => c.isRootCanvas && c.enabled && c.name != "Loading screen" && c.name != "House fade").ToArray();
            int before = Screens().Length;
            yield return Tap(Key.H);
            Assert.IsFalse(Feed.On, "only for staff");
            yield return Staff();
            yield return Tap(Key.Escape);
            yield return null;
            yield return Tap(Key.H);
            Assert.IsTrue(Feed.On && Feed.Hiding);
            Assert.IsEmpty(Screens());
            Assert.AreEqual(1f, Shader.GetGlobalFloat("_CityCleanFeed"));
            yield return Tap(Key.F9);
            yield return null;
            Assert.IsTrue(Admin.Open && !Feed.Hiding && Admin.GetComponentInParent<Canvas>().rootCanvas.enabled, "a menu always shows");
            Admin.Tabs[1].onClick.Invoke();
            yield return TakeOff();
            yield return null;
            Assert.IsTrue(Feed.Hiding && Drone.Flying, "also in the air");
            Assert.IsEmpty(Screens());
            yield return Tap(Key.H);
            Assert.IsTrue(!Feed.On && Drone.Panel.GetComponentInParent<Canvas>().rootCanvas.enabled, "H brings it back");
            Drone.Leave();
            yield return null;
            Assert.AreEqual(before, Screens().Length);
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_CityCleanFeed"));
        }

        [UnityTest]
        public IEnumerator HoldsTheLight()
        {
            yield return Staff();
            Admin.Tabs[1].onClick.Invoke();
            CityClock.Set(12f);
            Admin.FilmTime.value = 20.25f;
            Assert.IsTrue(CityClock.Filming);
            Assert.AreEqual(20.25f, CityClock.Hour, 0.01f);
            Assert.AreEqual(12f, CityClock.CityHour, 0.05f, "the city keeps its own time");
            Admin.Freeze.onClick.Invoke();
            Assert.IsTrue(CityClock.Frozen);
            PhotoOfScreen("admin_film");
            yield return Tap(Key.Escape);
            yield return Hold(1.5f);
            CityClock.Tick(600f);
            Assert.AreEqual(20.25f, CityClock.Hour, 0.001f, "stands still");
            Assert.Greater(CityClock.CityHour, 12.5f, "the city goes on");
            Assert.Greater(DayNight.Night, 0.3f);
            yield return Tap(Key.F9);
            Admin.Tabs[1].onClick.Invoke();
            Admin.Freeze.onClick.Invoke();
            CityClock.Tick(600f);
            Assert.Greater(CityClock.Hour, 20.5f, "goes on from there");
            Admin.CityTime.onClick.Invoke();
            Assert.IsTrue(!CityClock.Filming && Mathf.Approximately(CityClock.Hour, CityClock.CityHour));
            Admin.FilmTime.value = 5f;
            Admin.Times[1].onClick.Invoke();
            Assert.IsFalse(CityClock.Filming, "the four buttons are for everybody");
        }

        [UnityTest]
        public IEnumerator StaysOutOfWallsAndOnTheMap()
        {
            Assert.IsTrue(Drone.TakeOff());
            Drone.NeedsClick = false;
            Drone.Speed = DroneCam.Fastest;
            yield return Hold(1.5f, Key.Q);
            float ground = streamer.ChunkAt(Eye.position).Ground(new Vector2(Eye.position.x, Eye.position.z));
            Assert.That(Eye.position.y - ground, Is.InRange(0.3f, 2.5f), "not into the street");
            Vector3 home = Player.Current.position;
            yield return Hold(1.2f, Key.E);
            yield return Hold(6f, Key.W, Key.LeftShift);
            yield return Hold(1.5f);
            Assert.Greater(Vector3.Distance(home, Eye.position), 250f);
            yield return MapToLoad();
            Assert.IsTrue(streamer.ChunkAt(Eye.position) != null, "the map is there where the drone is");
            Assert.IsTrue(streamer.ChunkAt(Player.Current.position) != null, "and under the player");
            Assert.Less(Vector3.Distance(home, Player.Current.position), 0.2f);
            Drone.Leave();
            yield return MapToLoad();
            Assert.Less(Vector3.Distance(Eye.position, Player.Current.position), 12f);
        }
    }

    /// <summary>In a session with a pretend relay, and somebody to film.</summary>
    public class YpsiFilmingOnlineTests : FilmingTest
    {
        PretendLine line;
        protected override System.Func<ILine> Line => () => line = new PretendLine { Open = true, Answer = new[] { PretendLine.Card(3, new CharacterProfile { name = "Tasha", frame = 1, fit = 10 }) } };

        // Tasha drives past, with a cruiser behind her.
        [UnityTest]
        public IEnumerator FollowsAChaseAndLetsGo()
        {
            yield return null;
            Assert.IsTrue(Net.Online);
            Vector3 ahead = car.transform.forward, start = car.transform.position + ahead * 15f;
            var cop = new CopState { slot = 0, flags = CopState.Flag.Lights | CopState.Flag.Siren, turn = car.transform.eulerAngles, speed = ahead * 9f };
            float began = Time.time, next = 0f;
            IEnumerator Drives(float seconds)
            {
                for (float until = Time.time + seconds; Time.time < until;)
                {
                    float t = Time.time - began;
                    if (t >= next)
                    {
                        next = t + 1f / 12f;
                        double now = Time.realtimeSinceStartupAsDouble;
                        cop.at = start + ahead * (9f * t - 12f);
                        line.coming.Add(new PlayerState { time = now, driving = true, at = start + ahead * (9f * t), speed = ahead * 9f, turn = cop.turn }.Encode().Insert(2, "3|"));
                        line.coming.Add(CopState.Encode(now, new System.Collections.Generic.List<CopState> { cop }).Insert(2, "3|"));
                    }
                    yield return null;
                }
            }
            yield return Drives(1f);
            Assert.IsTrue(Drone.TakeOff());
            Drone.NeedsClick = false;
            Drone.Next();
            Assert.AreEqual("Chase: Tasha", Drone.FollowingWho, "a chase comes first");
            yield return Drives(3.5f);
            RemotePlayer her = Net.Others[3];
            Vector3 to = her.Position + Vector3.up - Eye.position;
            Assert.Less(Vector3.Angle(Eye.forward, to), 18f, "looks at the chase");
            Assert.That(to.magnitude, Is.InRange(4f, 40f));
            Assert.Greater(Drone.Velocity.magnitude, 5f, "moves along");
            PhotoOfScreen("drone_chase");
            Press(Key.A);
            yield return Drives(0.1f); // the picture took a moment
            yield return Drives(0.2f);
            Assert.IsFalse(Drone.Following, "steering lets go");
            Press();
            yield return Drives(0.1f);
            var names = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 12; i++) { Drone.Next(); if (!Drone.Following) break; names.Add(Drone.FollowingWho); }
            Assert.IsFalse(Drone.Following, "free again after the last one");
            foreach (string who in new[] { "Chase: Tasha", "You", "Tasha", "YPD cruiser" }) CollectionAssert.Contains(names, who);
            CollectionAssert.AllItemsAreUnique(names);
            Drone.Leave();
            Assert.IsFalse(Controls.InMenu);
        }
    }

    /// <summary>The weight of the camera behind the player.</summary>
    public class YpsiCameraTests : OnlineTest
    {
        static FollowCamera View => The<FollowCamera>();

        [UnityTest]
        public IEnumerator TheCameraHasWeight()
        {
            float usual = Camera.main.fieldOfView;
            float most = 0f, widest = 0f;
            Press(Key.W);
            for (float until = Time.time + 5f; Time.time < until;)
            {
                yield return null;
                most = Mathf.Max(most, Vector3.Dot(View.Sway, -car.transform.forward));
                widest = Mathf.Max(widest, View.Lift);
                Assert.LessOrEqual(View.Sway.magnitude, 1.25f);
            }
            Assert.Greater(most, 0.15f, "falls back when the car takes off");
            Assert.Greater(widest, 1f, "sees wider at speed");
            Assert.AreEqual(usual + View.Lift, Camera.main.fieldOfView, 0.01f);
            yield return Hold(4f, Key.S);
            Press();
            body.linearVelocity = Vector3.zero;
            yield return Hold(3f, Key.Space);
            Assert.Less(View.Sway.magnitude, 0.05f, "back in its place");
            Assert.Less(View.Lift, 0.3f);
            Press();
        }
    }
}
