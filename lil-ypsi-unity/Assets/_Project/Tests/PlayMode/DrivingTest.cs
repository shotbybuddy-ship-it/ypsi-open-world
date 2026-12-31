using System.Collections;
using System.IO;
using System.Linq;
using LilYpsi.MapData;
using LilYpsi.Streaming;
using LilYpsi.Vehicles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LilYpsi.Tests
{
    /// <summary>Opens a scene and lets a test drive its car with pretend key presses.</summary>
    public abstract class DrivingTest
    {
        protected CarController car;
        protected Rigidbody body;
        Keyboard keyboard;

        protected abstract string SceneName { get; }
        /// <summary>Metres of map to load around the start. 0 = what the game normally loads.</summary>
        protected virtual float MapNeeded => 0f;
        protected ChunkStreamer streamer;

        [UnitySetUp]
        public IEnumerator OpenScene()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync(SceneName);
            car = Object.FindAnyObjectByType<CarController>();
            body = car.GetComponent<Rigidbody>();
            streamer = Object.FindAnyObjectByType<ChunkStreamer>();
            if (streamer != null)
            {
                streamer.Hurry = true;
                if (MapNeeded > 0f) streamer.LoadDistance = MapNeeded;
                yield return MapToLoad();
            }
            yield return new WaitForSeconds(1f);
        }

        protected IEnumerator MapToLoad()
        {
            float until = Time.realtimeSinceStartup + 60f;
            yield return null;
            while ((!streamer.Complete || streamer.Covered) && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(streamer.Complete, "the map did not load");
        }

        [TearDown]
        public void RemoveKeyboard() => InputSystem.RemoveDevice(keyboard);

        protected void Press(params Key[] keys)
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        }

        protected IEnumerator Hold(float seconds, params Key[] keys)
        {
            Press(keys);
            yield return new WaitForSeconds(seconds);
        }

        // The road, grass or bridge at a spot, looking through trees, buildings, landmarks and the car.
        protected static RaycastHit SurfaceAt(Vector2 p) =>
            Physics.RaycastAll(new Vector3(p.x, 200f, p.y), Vector3.down, 300f)
                .Where(h => h.rigidbody == null && h.collider is not CharacterController && h.collider.name != "Trees" && !h.collider.name.StartsWith("Buildings") && !h.collider.name.EndsWith("Tower"))
                .OrderBy(h => h.distance).FirstOrDefault();

        protected void Place(Vector2 at, Vector2 facing)
        {
            body.position = new Vector3(at.x, SurfaceAt(at).point.y + 0.7f, at.y);
            body.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.y));
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        }

        // Saves a picture only when LILYPSI_PHOTO_DIR is set.
        protected static void Photo(string name, Camera cam = null)
        {
            string folder = System.Environment.GetEnvironmentVariable("LILYPSI_PHOTO_DIR");
            if (string.IsNullOrEmpty(folder)) return;
            var target = new RenderTexture(1280, 720, 24);
            if (cam == null) cam = Camera.main;
            cam.targetTexture = target;
            if (Object.FindAnyObjectByType<SceneryDrawer>() is SceneryDrawer scenery) scenery.Draw(cam);
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        }
    }
}
