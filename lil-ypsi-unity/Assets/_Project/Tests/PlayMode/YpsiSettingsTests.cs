using System.Collections;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Jobs;
using LilYpsi.MapData;
using LilYpsi.Player;
using LilYpsi.Streaming;
using LilYpsi.Travel;
using LilYpsi.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LilYpsi.Tests
{
    /// <summary>Checks the Settings menu and what the graphics presets change in the real map.</summary>
    public class YpsiSettingsTests : DrivingTest
    {
        protected override string SceneName => "YpsiStreets";
        MemorySettingsStore choices;
        protected override ISettingsStore Choices => choices = new MemorySettingsStore();

        static SettingsMenu Menu => Object.FindAnyObjectByType<SettingsMenu>();
        static UniversalRenderPipelineAsset Look => (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;

        IEnumerator Tap(Key key)
        {
            yield return Hold(0.1f, key);
            yield return Hold(0.2f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator PresetsChangeTheLookAndTheMap()
        {
            Assert.AreEqual("Balanced", QualitySettings.names[QualitySettings.GetQualityLevel()]);
            (float sharp, float shadows) balanced = (Look.renderScale, Look.shadowDistance);
            int chunks = streamer.Ready;

            Menu.Gear.onClick.Invoke();
            Assert.IsTrue(Menu.Open);
            PhotoOfScreen("settings");
            yield return Tap(Key.Digit1);
            Assert.AreEqual("Performance", QualitySettings.names[QualitySettings.GetQualityLevel()]);
            Assert.Less(Look.renderScale, balanced.sharp);
            Assert.Less(Look.shadowDistance, balanced.shadows);
            Assert.AreEqual(380f, RenderSettings.fogEndDistance, 1f);
            Assert.AreEqual(390f, Camera.main.layerCullDistances[ChunkStreamer.Layer], 1f);
            Assert.IsTrue(choices.TryLoad("Quality", out int saved));
            Assert.AreEqual((int)QualityPreset.Performance, saved);
            yield return new WaitForSeconds(1f);
            Assert.Less(streamer.Ready, chunks, "the map did not get smaller");
            Menu.CloseButton.onClick.Invoke();
            Photo("preset_performance");

            GameSettings.Quality = QualityPreset.High;
            Assert.AreEqual("High", QualitySettings.names[QualitySettings.GetQualityLevel()]);
            Assert.Greater(Look.renderScale, balanced.sharp);
            Assert.Greater(Look.shadowDistance, balanced.shadows);
            Assert.AreEqual(380f, RenderSettings.fogEndDistance, 1f, "the haze must wait for the map");
            yield return MapToLoad();
            for (float end = Time.realtimeSinceStartup + 6f; RenderSettings.fogEndDistance < 749f && Time.realtimeSinceStartup < end;) yield return null;
            Assert.AreEqual(750f, RenderSettings.fogEndDistance, 1f);
            Assert.Greater(streamer.Ready, chunks);
            Photo("preset_high");
            GameSettings.Quality = QualityPreset.Balanced;
            yield return null;
            Assert.AreEqual(560f, RenderSettings.fogEndDistance, 1f);
            Photo("preset_balanced");
        }

        [Test]
        public void TheHazeAlwaysHidesTheEdgeOfTheMap()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(QualityPreset)).Length, GraphicsPreset.Reaches.Length);
            foreach (GraphicsPreset.Reach reach in GraphicsPreset.Reaches) Assert.GreaterOrEqual(reach.map, reach.hazeEnd + 100f);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator EscPausesAndGoesOn()
        {
            var jobs = Object.FindAnyObjectByType<YberJobs>();
            yield return Tap(Key.Y);
            yield return Tap(Key.Escape);
            Assert.IsTrue(Menu.Open);
            Assert.IsTrue(Controls.Paused);
            Vector3 parked = body.position;
            yield return Hold(7f, Key.W);
            Assert.Less(Vector3.Distance(parked, body.position), 0.2f, "drove while paused");
            Assert.AreEqual(YberStage.Searching, jobs.Shift.Stage, "the job did not wait");
            yield return Tap(Key.Digit4);
            Assert.IsTrue(GameSettings.TouchControls);
            yield return Tap(Key.Digit4);
            Assert.IsFalse(GameSettings.TouchControls);
            yield return Tap(Key.Escape);
            Assert.IsFalse(Menu.Open);
            Assert.IsFalse(Controls.Paused);
            yield return Hold(1.5f, Key.W);
            Assert.Greater(car.ForwardSpeed, 3f);
        }

        // Esc closes the bus menu. The same press must not open Settings.
        [UnityTest]
        [Timeout(120000)]
        public IEnumerator EscInAnotherMenuOnlyClosesThatMenu()
        {
            var bus = Object.FindAnyObjectByType<BusStops>();
            CityHubs.Hub hub = bus.Hubs[0];
            bus.Go(hub, false);
            yield return MapToLoad();
            body.position = hub.bay + Vector3.up * 0.7f;
            yield return Hold(0.6f);
            yield return Tap(Key.E);
            var menu = Object.FindAnyObjectByType<BusMenu>();
            Assert.IsTrue(menu.Open);
            Menu.Show();
            Assert.IsFalse(Menu.Open);
            yield return Tap(Key.Escape);
            Assert.IsFalse(menu.Open);
            Assert.IsFalse(Menu.Open);
        }

        [UnityTest]
        public IEnumerator PutsTheCarBack()
        {
            Vector3 start = body.position;
            yield return Hold(2f, Key.W);
            yield return Tap(Key.Escape);
            Assert.Greater(Vector3.Distance(start, body.position), 5f);
            Menu.StartOverButton.onClick.Invoke();
            yield return Hold(0.8f);
            Assert.IsFalse(Menu.Open);
            Assert.Less(Vector3.Distance(start, body.position), 1f);
        }
    }
}
