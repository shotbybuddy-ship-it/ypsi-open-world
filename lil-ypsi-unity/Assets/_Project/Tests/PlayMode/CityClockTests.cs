using LilYpsi.Core;
using LilYpsi.World;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>The clock and the colours of the day, without a scene.</summary>
    public class CityClockTests
    {
        [SetUp, TearDown]
        public void Clean()
        {
            GameSettings.Load(new MemorySettingsStore(), false);
            CityClock.StartOver();
        }

        [Test]
        public void AVisitStartsLateInTheAfternoon()
        {
            Assert.AreEqual(16.5f, CityClock.Hour);
            Assert.AreEqual("4:30 PM", CityClock.Words);
        }

        [TestCase(DaySpeed.Gta6, 6f, 144f)]
        [TestCase(DaySpeed.Gta5, 2f, 48f)]
        [TestCase(DaySpeed.Fast, 0.5f, 12f)]
        public void ADayTakesAsLongAsItSays(DaySpeed speed, float secondsPerMinute, float minutesPerDay)
        {
            GameSettings.DaySpeed = speed;
            Assert.AreEqual(secondsPerMinute, CityClock.SecondsPerMinute(speed), 0.0001f);
            CityClock.Tick(secondsPerMinute * 5f);
            Assert.AreEqual("4:35 PM", CityClock.Words);
            CityClock.StartOver();
            const int steps = 2000;
            for (int i = 0; i < steps; i++) CityClock.Tick(minutesPerDay * 60f / steps);
            Assert.AreEqual(1, CityClock.Day);
            Assert.AreEqual(16.5f, CityClock.Hour, 0.05f);
        }

        [Test]
        public void ItGoesPastMidnightAndWaitsWhenHeld()
        {
            CityClock.Set(23.99f);
            Assert.AreEqual("11:59 PM", CityClock.Words);
            CityClock.Tick(6f);
            Assert.AreEqual("12:00 AM", CityClock.Words);
            Assert.AreEqual(1, CityClock.Day);
            CityClock.Held = true;
            CityClock.Tick(600f);
            Assert.AreEqual("12:00 AM", CityClock.Words);
            CityClock.Set(12f);
            Assert.AreEqual("12:00 PM", CityClock.Words);
        }

        [Test]
        public void TheLightChangesSmoothlyAllDay()
        {
            DayNight.Look before = DayNight.LookAt(0f);
            for (int minute = 1; minute <= 1440; minute++)
            {
                DayNight.Look now = DayNight.LookAt(minute == 1440 ? 0f : minute / 60f);
                Assert.Less(Mathf.Abs(now.sun - before.sun), 0.03f, "sun at minute " + minute);
                Assert.Less(Mathf.Abs(now.night - before.night), 0.03f, "lamps at minute " + minute);
                foreach ((Color a, Color b) in new[] { (now.horizon, before.horizon), (now.sky, before.sky), (now.top, before.top) })
                    Assert.Less(Vector4.Distance(a, b), 0.03f, "colour at minute " + minute);
                before = now;
            }
            // Where sun and moon take over from each other neither gives light, so the shadows do not jump.
            Assert.Less(DayNight.LookAt(DayNight.Sunrise).sun, 0.01f);
            Assert.Less(DayNight.LookAt(DayNight.Sunset).sun, 0.01f);
            Assert.AreEqual((0f, 1f), (DayNight.LookAt(16.5f).night, DayNight.LookAt(23f).night));
            Assert.Greater(DayNight.SunWay(9f).x, 0.3f, "the morning sun is in the east");
            Assert.Less(DayNight.SunWay(18f).x, -0.3f, "the evening sun is in the west");
        }
    }
}
