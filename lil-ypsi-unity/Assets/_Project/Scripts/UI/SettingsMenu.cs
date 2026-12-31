using LilYpsi.Core;
using LilYpsi.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// The Settings and pause menu: the gear on the screen, or Esc. Its first three buttons are the graphics
    /// presets, in the order of QualityPreset. Then touch controls on or off, and the two steering styles
    /// with a slider for how strongly it steers. Changes show at once and are saved.
    /// </summary>
    public class SettingsMenu : MenuPanel
    {
        [SerializeField] Button gear, close, startOver;
        [SerializeField] Text touchWords, sensitivityWords;
        [SerializeField] Slider sensitivity;
        [SerializeField] MouseLook mouseLook;
        [SerializeField] GetInAndOut player;
        [SerializeField] Color off = new(0.125f, 0.19f, 0.275f), on = new(0.1f, 0.45f, 0.27f);

        // Some browsers let go of the mouse on Esc and also tell the game about the key.
        const int Presets = 3, TouchButton = 3, FirstStyle = 4;
        const float SamePress = 0.3f;
        float listenAt;

        public Button Gear => gear;
        public Button CloseButton => close;
        public Button StartOverButton => startOver;
        public Slider Sensitivity => sensitivity;

        protected override void Awake()
        {
            base.Awake();
            gear.onClick.AddListener(Show);
            close.onClick.AddListener(Back);
            startOver.onClick.AddListener(() => { player.StartOver(); Back(); });
            sensitivity.minValue = GameSettings.LeastSensitive;
            sensitivity.maxValue = GameSettings.MostSensitive;
            sensitivity.onValueChanged.AddListener(percent => GameSettings.SteeringSensitivity = Mathf.RoundToInt(percent / 5f) * 5);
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
            if (number < Presets) GameSettings.Quality = (QualityPreset)number;
            else if (number == TouchButton) GameSettings.TouchControls = !GameSettings.TouchControls;
            else GameSettings.Steering = (SteeringStyle)(number - FirstStyle);
        }

        protected override void Back()
        {
            SetOpen(false);
            Controls.Paused = false;
        }

        void Refresh()
        {
            for (int i = 0; i < Presets; i++) buttons[i].image.color = i == (int)GameSettings.Quality ? on : off;
            for (int i = FirstStyle; i < buttons.Length; i++) buttons[i].image.color = i - FirstStyle == (int)GameSettings.Steering ? on : off;
            buttons[TouchButton].image.color = GameSettings.TouchControls ? on : off;
            sensitivity.SetValueWithoutNotify(GameSettings.SteeringSensitivity);
            sensitivityWords.text = GameSettings.SteeringSensitivity + "%";
            touchWords.text = GameSettings.TouchControls ? "On" : "Off";
        }
    }
}
