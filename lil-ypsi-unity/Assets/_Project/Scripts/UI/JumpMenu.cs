using System.Collections.Generic;
using LilYpsi.Core;
using LilYpsi.Player;
using LilYpsi.Streaming;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The admin quick-jump menu. Only for admins (see Permissions): for anybody else F8 does nothing. F8 opens and closes it. Its buttons, or the number keys, move the player across the
    /// city and township at once. The places come from the map's manifest.
    /// </summary>
    public class JumpMenu : MonoBehaviour
    {
        [SerializeField] ChunkStreamer streamer;
        [SerializeField] MouseLook mouseLook;
        [SerializeField] GameObject panel;
        [SerializeField] Button[] buttons;
        [SerializeField] Text numbers;
        [Tooltip("The reminder in the corner. Only admins see it.")]
        [SerializeField] GameObject hint;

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
            Permissions.Changed += CheckRole;
            CheckRole();
        }

        void OnDestroy() => Permissions.Changed -= CheckRole;

        void CheckRole()
        {
            ShowHint();
            if (!Permissions.IsAdmin && Open) Show(false);
        }

        // A phone has no F8, and the minimap is in that corner there.
        void ShowHint()
        {
            bool show = Permissions.IsAdmin && !GameSettings.TouchControls;
            if (hint.activeSelf != show) hint.SetActive(show);
        }

        void Update()
        {
            ShowHint();
            if (Controls.AdminJump.WasPressedThisFrame() && !Controls.InMenu) Show(!Open);
            if (!Open) return;
            CountFrames();
            for (int i = 0; i < buttons.Length && i < Controls.Rows.Count; i++)
                if (Controls.Rows[i].WasPressedThisFrame()) { Go(i); return; }
        }

        /// <summary>Opening it gives the mouse back, so the buttons can be clicked.</summary>
        public void Show(bool open)
        {
            if (open && !Permissions.IsAdmin) return;
            panel.SetActive(open);
            mouseLook.enabled = !open;
            if (!open) return;
            MapManifest map = streamer.Manifest;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool there = map != null && i < map.spots.Length;
                buttons[i].gameObject.SetActive(there);
                if (there) buttons[i].GetComponentInChildren<Text>().text = $"{(i < Controls.RowNames.Length ? Controls.RowNames[i] : " ")}   {map.spots[i].name}";
            }
            frames = 0;
            since = 0f;
            refreshAt = 0f;
        }

        void Go(int number)
        {
            if (!Permissions.IsAdmin || streamer.Manifest == null || number >= streamer.Manifest.spots.Length) return;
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
