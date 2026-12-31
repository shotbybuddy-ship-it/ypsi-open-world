using LilYpsi.Core;
using LilYpsi.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The Settings and pause menu: the gear on the screen, or Esc. Its first three buttons are the graphics
    /// presets, in the order of QualityPreset, and the last one turns touch controls on and off. Changes
    /// show at once and are saved.
    /// </summary>
    public class SettingsMenu : MenuPanel
    {
        [SerializeField] Button gear, close, startOver;
        [SerializeField] Text touchWords;
        [SerializeField] MouseLook mouseLook;
        [SerializeField] GetInAndOut player;
        [SerializeField] Color off = new(0.125f, 0.19f, 0.275f), on = new(0.1f, 0.45f, 0.27f);

        // Some browsers let go of the mouse on Esc and also tell the game about the key.
        const float SamePress = 0.3f;
        float listenAt;

        public Button Gear => gear;
        public Button CloseButton => close;
        public Button StartOverButton => startOver;

        protected override void Awake()
        {
            base.Awake();
            gear.onClick.AddListener(Show);
            close.onClick.AddListener(Back);
            startOver.onClick.AddListener(() => { player.StartOver(); Back(); });
            mouseLook.MouseLost += ShowAfterMouse;
            GameSettings.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            mouseLook.MouseLost -= ShowAfterMouse;
            GameSettings.Changed -= Refresh;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Controls.Paused = false;
        }

        protected override void Update()
        {
            if (Open && Time.unscaledTime < listenAt) return;
            base.Update();
            if (!Open && Controls.Pause.WasPressedThisFrame() && Controls.MenuChanged != Time.frameCount) Show();
        }

        void ShowAfterMouse()
        {
            Show();
            listenAt = Time.unscaledTime + SamePress;
        }

        public void Show()
        {
            if (Open || Controls.InMenu) return;
            SetOpen(true);
            Controls.Paused = true;
            // The arrows start at the preset in use, so no other one looks chosen.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(buttons[(int)GameSettings.Quality].gameObject);
        }

        protected override void Choose(int number)
        {
            if (number < buttons.Length - 1) GameSettings.Quality = (QualityPreset)number;
            else GameSettings.TouchControls = !GameSettings.TouchControls;
        }

        protected override void Back()
        {
            SetOpen(false);
            Controls.Paused = false;
        }

        void Refresh()
        {
            for (int i = 0; i < buttons.Length - 1; i++) buttons[i].image.color = i == (int)GameSettings.Quality ? on : off;
            buttons[^1].image.color = GameSettings.TouchControls ? on : off;
            touchWords.text = GameSettings.TouchControls ? "On" : "Off";
        }
    }
}
