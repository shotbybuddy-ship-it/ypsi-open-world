using System.Collections;
using System.IO;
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
            yield return new WaitForSeconds(1f);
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

        // Saves a picture only when LILYPSI_PHOTO_DIR is set.
        protected static void Photo(string name, Camera cam = null)
        {
            string folder = System.Environment.GetEnvironmentVariable("LILYPSI_PHOTO_DIR");
            if (string.IsNullOrEmpty(folder)) return;
            var target = new RenderTexture(1280, 720, 24);
            if (cam == null) cam = Camera.main;
            cam.targetTexture = target;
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
