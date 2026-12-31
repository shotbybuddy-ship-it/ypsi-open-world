using System.Collections.Generic;
using LilYpsi.Player;
using LilYpsi.Streaming;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// A test menu. T opens and closes it. Its buttons, or the number keys, move the player across the
    /// city and township at once. The places come from the map's manifest.
    /// </summary>
    public class JumpMenu : MonoBehaviour
    {
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] MouseLook mouseLook;
        [SerializeField] GameObject panel;
        [SerializeField] Button[] buttons;
        [SerializeField] Text numbers;

        const float RefreshEvery = 0.5f;
        float refreshAt;
        int frames;
        float since;

        public bool Open => panel.activeSelf;
        public IReadOnlyList<Button> Buttons => buttons;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern float GameMemoryMB();
#else
        static float GameMemoryMB() => UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576f;
#endif

        void Start()
        {
            panel.SetActive(false);
            for (int i = 0; i < buttons.Length; i++)
            {
                int number = i;
                buttons[i].onClick.AddListener(() => Go(number));
            }
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.tKey.wasPressedThisFrame) Show(!Open);
            if (!Open) return;
            CountFrames();
            if (keys == null) return;
            for (int i = 0; i < buttons.Length; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame) { Go(i); return; }
        }

        /// <summary>Opening it gives the mouse back, so the buttons can be clicked.</summary>
        public void Show(bool open)
        {
            panel.SetActive(open);
            mouseLook.enabled = !open;
            if (!open) return;
            MapManifest map = streamer.Manifest;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool there = map != null && i < map.spots.Length;
                buttons[i].gameObject.SetActive(there);
                if (there) buttons[i].GetComponentInChildren<Text>().text = $"{i + 1}   {map.spots[i].name}";
            }
            frames = 0;
            since = 0f;
            refreshAt = 0f;
        }

        void Go(int number)
        {
            if (streamer.Manifest == null || number >= streamer.Manifest.spots.Length) return;
            streamer.Jump(streamer.Manifest.spots[number]);
            Show(false);
        }

        void CountFrames()
        {
            frames++;
            since += Time.unscaledDeltaTime;
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + RefreshEvery;
            numbers.text = $"{streamer.Ready} map chunks loaded\n{GameMemoryMB():F0} MB of memory\n{frames / Mathf.Max(since, 0.001f):F0} frames a second";
            frames = 0;
            since = 0f;
        }
    }
}
