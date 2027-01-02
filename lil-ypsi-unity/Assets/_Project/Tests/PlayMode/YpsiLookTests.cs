using System.Collections;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.Player;
using LilYpsi.Sound;
using LilYpsi.UI;
using LilYpsi.Vehicles;
using LilYpsi.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Day and night, the finish of each graphics preset, and the sounds, in the real map.</summary>
    public class YpsiLookTests : CrimeTest
    {
        MemorySettingsStore choices;
        protected override ISettingsStore Choices => choices = new MemorySettingsStore();
        static SettingsMenu Menu => The<SettingsMenu>();

        // The clock jumps, and everything that follows it catches up.
        static IEnumerator At(float hour)
        {
            CityClock.Set(hour);
            The<DayNight>().Paint();
            yield return new WaitForSeconds(0.5f);
        }

        // Or a picture shows a shader that is not ready yet as plain blue.
        [OneTimeSetUp]
        public void WaitForShaders() => UnityEditor.ShaderUtil.allowAsyncCompilation = false;
        [OneTimeTearDown]
        public void DoNotWaitForShaders() => UnityEditor.ShaderUtil.allowAsyncCompilation = true;

        // A picture through the game's own camera, with its film colours, from beside the car.
        void Look(string name, Vector3 from, Vector3 to)
        {
            Transform eye = Camera.main.transform;
            eye.position = car.transform.TransformPoint(from);
            eye.LookAt(car.transform.TransformPoint(to));
            The<NightLights>().SendMessage("LateUpdate");
            Photo(name);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheDayGoesRound()
        {
            Assert.AreEqual("4:30 PM", CityClock.Words);
            yield return null;
            Assert.AreEqual("4:30 PM", The<ClockHud>().Words);
            var sun = The<DayNight>().Sun;
            var lights = car.GetComponent<CarLights>();
            Assert.IsFalse(lights.HeadLightsOn);
            Assert.AreEqual(0, The<NightLights>().Lamps);
            float day = sun.intensity;
            foreach (float hour in new[] { 16.5f, 13f, 18.4f, 19.6f, 20.3f, 23f, 6.4f, 7.5f })
            {
                yield return At(hour);
                string name = "hour_" + hour.ToString("00.0").Replace('.', '_').Replace(',', '_');
                Look(name, new Vector3(0f, 2.2f, -6.4f), new Vector3(0f, 0.9f, 4f));
                if (hour is 16.5f or 19.6f or 23f)
                {
                    Look(name + "_front", new Vector3(2.8f, 0.7f, 5.2f), new Vector3(0f, 0.2f, 0f));
                    Look(name + "_back", new Vector3(-2.4f, 0.8f, -4.6f), new Vector3(0f, 0.2f, 0f));
                    Look(name + "_street", new Vector3(-3.4f, 3.4f, -13f), new Vector3(1f, 1f, 14f));
                    Look(name + "_high", new Vector3(20f, 34f, -60f), new Vector3(0f, 0f, 30f));
                }
                if (hour == 23f)
                {
                    Assert.AreEqual(1f, DayNight.Night, 0.01f);
                    Assert.IsTrue(lights.HeadLightsOn);
                    Assert.Greater(The<NightLights>().Lamps, 3);
                    Assert.Less(sun.intensity, day * 0.5f);
                    Assert.AreEqual("11:00 PM", The<ClockHud>().Words);
                }
            }
            // The clock runs, and waits while the game is paused.
            GameSettings.DaySpeed = DaySpeed.Fast;
            yield return At(10f);
            yield return new WaitForSeconds(2f);
            Assert.Greater(CityClock.Hour, 10.04f);
            Menu.Gear.onClick.Invoke();
            yield return null;
            float stopped = CityClock.Hour;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(stopped, CityClock.Hour);
            Menu.CloseButton.onClick.Invoke();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator EachPresetHasItsOwnFinish()
        {
            var finish = The<LookOfPreset>();
            UniversalAdditionalCameraData lens = Camera.main.GetUniversalAdditionalCameraData();
            foreach (float hour in new[] { 16.5f, 22.5f })
                foreach (QualityPreset preset in System.Enum.GetValues(typeof(QualityPreset)))
                {
                    GameSettings.Quality = preset;
                    yield return At(hour);
                    bool rich = preset != QualityPreset.Performance;
                    Assert.AreEqual((rich, true, rich), (finish.Finished, lens.renderPostProcessing, Shader.IsKeywordEnabled("LILYPSI_RICH")), preset.ToString());
                    var asset = (UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                    Assert.IsTrue(asset.supportsHDR, preset.ToString());
                    Assert.AreEqual(rich ? 0 : 1, QualitySettings.globalTextureMipmapLimit, "sharpness of the bumps");
                    Assert.LessOrEqual(The<NightLights>().Count, NightLights.Limits[(int)preset]);
                    Look($"finish_{preset}_{hour:00}", new Vector3(1.5f, 2.2f, -7f), new Vector3(0f, 0.9f, 4f));
                    Assert.IsTrue(finish.Profile.TryGet(out Tonemapping film) && film.mode.value == TonemappingMode.ACES);
                    Assert.IsTrue(finish.Profile.TryGet(out Bloom bloom) && bloom.intensity.value > 0f && bloom.threshold.value >= 1f, "only lights glow");
                    bool high = preset == QualityPreset.High;
                    Assert.AreEqual((high, high), (finish.Profile.Has<Vignette>(), finish.Profile.Has<DepthOfField>()));
                    Assert.AreEqual(high ? 1f : 0f, Shader.GetGlobalFloat("_CityWet"), "damp streets");
                    Assert.AreEqual(high, LookOfPreset.StudioLook != null, "soft background in the shops");
                    if (high)
                    {
                        Assert.IsTrue(finish.Profile.TryGet(out DepthOfField lens2) && !lens2.active, "sharp while playing");
                        Assert.IsTrue(finish.Profile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride corners) && corners.depthSource == ScreenSpaceAmbientOcclusionDepthSource.Depth, "with normals it would see nothing");
                    }
                    if (!rich) Assert.IsTrue(bloom.downscale.value == BloomDownscaleMode.Quarter && bloom.maxIterations.value <= 3, "a light glow for phones");
                }
        }

        [UnityTest]
        public IEnumerator SettingsHasDaySpeedAndSound()
        {
            Menu.Gear.onClick.Invoke();
            yield return null;
            Assert.AreEqual((80f, 80f, 70f), (Menu.Master.value, Menu.Sfx.value, Menu.Sirens.value));
            Menu.Days[1].onClick.Invoke();
            Assert.AreEqual(DaySpeed.Gta5, GameSettings.DaySpeed);
            Menu.Master.value = 52f;
            Assert.AreEqual(50, GameSettings.MasterVolume);
            Assert.IsTrue(choices.TryLoad("MasterVolume", out int saved) && saved == 50);
            Menu.Mute.onClick.Invoke();
            Assert.IsTrue(GameSettings.Muted);
            yield return null;
            PhotoOfScreen("settings_sound");
            foreach ((int w, int h) in new[] { (844, 390), (667, 375), (320, 568) }) InWindow(w, h, () => Photo($"settings_{w}x{h}", null, w, h));
            Menu.Mute.onClick.Invoke();
            Menu.Test.onClick.Invoke();
            Assert.AreSame(SoundBank.Test, The<GameSounds>().Last);
        }

        [UnityTest]
        public IEnumerator TheCarCanBeHeard()
        {
            Assert.IsFalse(AudioSettings.GetConfiguration().sampleRate == 0);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Count(l => l.isActiveAndEnabled));
            CarSounds sounds = The<GameSounds>().Car;
            yield return new WaitForSeconds(0.5f);
            float idle = sounds.Turns;
            Assert.Greater(sounds.EngineVolume, 0.05f);
            yield return Hold(2f, Key.W);
            Assert.Greater(sounds.Turns, idle + 0.2f);
            float slide = 0f;
            Press(Key.W, Key.D, Key.Space);
            for (float end = Time.time + 1.2f; Time.time < end; slide = Mathf.Max(slide, sounds.Slide)) yield return null;
            Assert.Greater(slide, 0.1f, "no screech");
            Press();
            GameSettings.Muted = true;
            yield return null;
            yield return null;
            Assert.AreEqual(0f, sounds.EngineVolume);
            foreach (AudioClip clip in new[] { SoundBank.Idle, SoundBank.Rev, SoundBank.Road, SoundBank.Screech, SoundBank.Crash, SoundBank.Wail, SoundBank.Yelp, SoundBank.Alarm, SoundBank.Click, SoundBank.Test, SoundBank.Offer, SoundBank.Pickup, SoundBank.Payout })
            {
                var wave = new float[clip.samples * clip.channels];
                Assert.IsTrue(clip.GetData(wave, 0));
                float top = wave.Max(Mathf.Abs);
                Assert.That(top, Is.InRange(0.1f, 1f), clip.name);
            }
            // The recordings: whole in memory, and no jump where a loop starts again.
            foreach (AudioClip clip in new[] { SoundBank.Idle, SoundBank.Rev, SoundBank.Road, SoundBank.Screech, SoundBank.Wail, SoundBank.Yelp, SoundBank.Alarm })
            {
                StringAssert.StartsWith("Assets/Audio/Real/", UnityEditor.AssetDatabase.GetAssetPath(clip));
                Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, clip.loadType, clip.name);
                var wave = new float[clip.samples];
                clip.GetData(wave, 0);
                float step = 0f;
                for (int i = 1; i < wave.Length; i++) step = Mathf.Max(step, Mathf.Abs(wave[i] - wave[i - 1]));
                Assert.LessOrEqual(Mathf.Abs(wave[0] - wave[^1]), step, clip.name + " clicks");
            }
        }

        [UnityTest]
        public IEnumerator APoliceCarAtNight()
        {
            var made = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/PoliceCar.prefab"), car.transform.TransformPoint(new Vector3(0f, 0.1f, 9f)), car.transform.rotation);
            made.GetComponent<PoliceCar>().enabled = false;
            yield return At(16.5f);
            Look("police_day", new Vector3(3.6f, 1.0f, 13.6f), new Vector3(0f, 0.3f, 9f));
            Look("police_day_side", new Vector3(5.6f, 0.8f, 8.6f), new Vector3(0f, 0.3f, 9f));
            yield return At(23f);
            foreach (string colour in new[] { "Red", "Blue" })
            {
                CityLight beam = made.GetComponentsInChildren<CityLight>().Single(l => l.name == colour + " glow");
                beam.Strength = 4f;
                Renderer lens = made.GetComponentsInChildren<Renderer>().Single(r => r.name == colour + " light");
                Material off = lens.sharedMaterial;
                lens.sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/Police{colour}On.mat");
                Assert.Greater(lens.sharedMaterial.GetColor("_EmissionColor").maxColorComponent, 2f, "bright enough to glow");
                Look("police_night_" + colour, new Vector3(3.6f, 1.4f, 2.6f), new Vector3(0f, 0.5f, 9f));
                (beam.Strength, lens.sharedMaterial) = (0f, off);
            }
            Object.Destroy(made);
        }
    }
}
