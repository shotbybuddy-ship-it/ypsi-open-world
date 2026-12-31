using LilYpsi.Core;
using NUnit.Framework;
using UnityEngine;

namespace LilYpsi.Tests
{
    /// <summary>Checks that the choices from the Settings menu are kept, and what a first visit gets.</summary>
    public class GameSettingsTests
    {
        const string Prefix = "LilYpsi.Test."; // never the real ones

        [SetUp, TearDown]
        public void Clean()
        {
            PlayerPrefs.DeleteKey(Prefix + "Quality");
            PlayerPrefs.DeleteKey(Prefix + "TouchControls");
            GameSettings.Load(new MemorySettingsStore(), false);
        }

        [Test]
        public void SteeringChoicesAreSavedAndKeptInRange()
        {
            var store = new MemorySettingsStore();
            GameSettings.Load(store, true);
            Assert.AreEqual((SteeringStyle.Buttons, 100), (GameSettings.Steering, GameSettings.SteeringSensitivity));
            GameSettings.Steering = SteeringStyle.Thumbstick;
            GameSettings.SteeringSensitivity = 999;
            GameSettings.Load(store, true);
            Assert.AreEqual((SteeringStyle.Thumbstick, GameSettings.MostSensitive), (GameSettings.Steering, GameSettings.SteeringSensitivity));
        }

        [Test]
        public void AFirstVisitSuitsTheDevice()
        {
            Assert.AreEqual(QualityPreset.Balanced, GameSettings.Quality);
            Assert.IsFalse(GameSettings.TouchControls);
            GameSettings.Load(new MemorySettingsStore(), true);
            Assert.AreEqual(QualityPreset.Performance, GameSettings.Quality);
            Assert.IsTrue(GameSettings.TouchControls);
        }

        [Test]
        public void ChoicesSurviveARefresh([Values] QualityPreset preset, [Values] bool touch, [Values] bool onPhone)
        {
            GameSettings.Load(new LocalSettingsStore(Prefix), onPhone);
            GameSettings.Quality = preset;
            GameSettings.TouchControls = touch;
            GameSettings.Load(new MemorySettingsStore(), !onPhone);
            GameSettings.Load(new LocalSettingsStore(Prefix), onPhone); // what a page refresh does
            Assert.AreEqual(preset, GameSettings.Quality);
            Assert.AreEqual(touch, GameSettings.TouchControls);
        }

        [Test]
        public void NonsenseCountsAsAFirstVisit()
        {
            var store = new MemorySettingsStore();
            store.Save("Quality", 77);
            GameSettings.Load(store, true);
            Assert.AreEqual(QualityPreset.Performance, GameSettings.Quality);
        }

        [Test]
        public void SaysSoOnlyWhenSomethingChanges()
        {
            int times = 0;
            void Count() => times++;
            GameSettings.Changed += Count;
            GameSettings.Quality = QualityPreset.High;
            GameSettings.Quality = QualityPreset.High;
            GameSettings.TouchControls = true;
            GameSettings.Changed -= Count;
            Assert.AreEqual(2, times);
        }
    }
}
