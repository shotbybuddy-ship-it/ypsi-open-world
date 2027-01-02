using System.Collections;
using System.IO;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.Crime;
using LilYpsi.MapData;
using LilYpsi.Net;
using LilYpsi.People;
using LilYpsi.Streaming;
using LilYpsi.Town;
using LilYpsi.UI;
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
        /// <summary>Leave the neighborhood picker open. Other tests skip it and start on Cross St.</summary>
        protected virtual bool KeepPicker => false;
        /// <summary>What the wallet finds when the scene opens. Empty, like a first visit.</summary>
        protected virtual IWalletStore Savings => new MemoryWalletStore();
        /// <summary>What was chosen in the Settings menu before. Nothing, like a first visit.</summary>
        protected virtual ISettingsStore Choices => new MemorySettingsStore();
        /// <summary>Pretend the game runs on a phone.</summary>
        protected virtual bool OnPhone => false;
        /// <summary>Police cars on the streets. Only for tests about them.</summary>
        protected virtual bool Police => false;
        /// <summary>The trouble with the law from an earlier visit. None, like a first visit.</summary>
        protected virtual ICrimeStore Trouble => new MemoryCrimeStore();
        /// <summary>Gas, gas cans and energy from an earlier visit. Full, like a first visit.</summary>
        protected virtual ISuppliesStore Trunk => new MemorySuppliesStore();
        /// <summary>The character from an earlier visit. There is one, so the Character Creator does not open.</summary>
        protected virtual IProfileStore Looks => new MemoryProfileStore(new CharacterProfile());
        /// <summary>The clothes bought on an earlier visit. None, like a first visit.</summary>
        protected virtual IClosetStore Clothes => new MemoryClosetStore();
        /// <summary>The connection to a pretend relay. None: these tests play alone.</summary>
        protected virtual System.Func<ILine> Line => null;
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
            Permissions.Grant(Role.Player);
            // The scene of the last test runs on while the new one loads, and must not save its stars into the new store.
            foreach (JailManager old in Object.FindObjectsByType<JailManager>(FindObjectsInactive.Include)) old.enabled = false;
            JailManager.Store = Trouble;
            PoliceDispatch.Quiet = !Police;
            Supplies.Store = Trunk;
            Wallet.Store = Savings; // never the real savings of whoever runs the tests
            GameSettings.Load(Choices, OnPhone); // and never their settings
            MyCharacter.Load(Looks, Clothes);
            Multiplayer.MakeLine = Line;
            yield return SceneManager.LoadSceneAsync(SceneName);
            car = Object.FindAnyObjectByType<CarController>();
            body = car.GetComponent<Rigidbody>();
            streamer = Object.FindAnyObjectByType<ChunkStreamer>();
            if (streamer != null)
            {
                if (!KeepPicker) Object.FindAnyObjectByType<SpawnPicker>().Skip();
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

        /// <summary>A picture of the game with its menus and texts on it.</summary>
        protected static void PhotoOfScreen(string name) => InWindow(1280, 720, () => Photo(name));

        /// <summary>Does something while the screen has another size.</summary>
        protected static void InWindow(int width, int height, System.Action look)
        {
            Canvas[] screens = Object.FindObjectsByType<Canvas>().Where(c => c.isRootCanvas && c.renderMode != RenderMode.WorldSpace).ToArray();
            var target = new RenderTexture(width, height, 24);
            int layers = Camera.main.cullingMask;
            Camera.main.cullingMask = ~0; // the Character Creator hides the city, and the menus with it here
            Camera.main.targetTexture = target; // so the menus get the size of the picture
            foreach (Canvas c in screens)
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = Camera.main;
                c.planeDistance = 0.6f;
            }
            Canvas.ForceUpdateCanvases();
            // Layouts that follow the window need to hear about it.
            foreach (PickerLayout layout in Object.FindObjectsByType<PickerLayout>()) layout.SendMessage("LateUpdate");
            foreach (BusLayout layout in Object.FindObjectsByType<BusLayout>()) layout.SendMessage("LateUpdate");
            foreach (SheetLayout layout in Object.FindObjectsByType<SheetLayout>()) layout.SendMessage("LateUpdate");
            foreach (ToastPlace layout in Object.FindObjectsByType<ToastPlace>()) layout.SendMessage("LateUpdate");
            foreach (PlaceNames layout in Object.FindObjectsByType<PlaceNames>()) layout.SendMessage("LateUpdate");
            foreach (CombatButtons layout in Object.FindObjectsByType<CombatButtons>()) layout.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
            look();
            Camera.main.targetTexture = null;
            Camera.main.cullingMask = layers;
            foreach (Canvas c in screens) c.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        // Saves a picture only when LILYPSI_PHOTO_DIR is set.
        protected static void Photo(string name, Camera cam = null, int width = 1280, int height = 720)
        {
            string folder = System.Environment.GetEnvironmentVariable("LILYPSI_PHOTO_DIR");
            if (string.IsNullOrEmpty(folder)) return;
            var target = new RenderTexture(width, height, 24);
            if (cam == null) cam = Camera.main;
            cam.targetTexture = target;
            if (Object.FindAnyObjectByType<SceneryDrawer>() is SceneryDrawer scenery) scenery.Draw(cam);
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
        }
    }
}
