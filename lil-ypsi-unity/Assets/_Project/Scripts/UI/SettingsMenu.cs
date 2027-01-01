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
    /// with a slider for how strongly it steers. The speed of the day and the sound have their own buttons and
    /// sliders. Changes show at once and are saved.
    /// </summary>
    public class SettingsMenu : MenuPanel
    {
        [SerializeField] Button gear, close, startOver;
        [SerializeField] Button customize, staff;
        [SerializeField] CharacterCreator creator;
        [SerializeField] AdminMenu admin;
        [SerializeField] Text touchWords, sensitivityWords;
        [SerializeField] Slider sensitivity;
        [Tooltip("In the order of DaySpeed.")]
        [SerializeField] Button[] days;
        [Header("Sound")]
        [SerializeField] Slider master;
        [SerializeField] Slider sfx, sirens;
        [SerializeField] Text masterWords, sfxWords, sirenWords, muteWords;
        [SerializeField] Button mute, test;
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
        public Button CustomizeButton => customize;
        /// <summary>Opens the staff menu, which asks for a PIN.</summary>
        public Button StaffButton => staff;
        public Slider Sensitivity => sensitivity;
        public Button[] Days => days;
        public Slider Master => master;
        public Slider Sfx => sfx;
        public Slider Sirens => sirens;
        public Button Mute => mute;
        /// <summary>GameSounds plays the chime.</summary>
        public Button Test => test;

        protected override void Awake()
        {
            base.Awake();
            gear.onClick.AddListener(Show);
            close.onClick.AddListener(Back);
            startOver.onClick.AddListener(() => { player.StartOver(); Back(); });
            customize.onClick.AddListener(() => { Back(); creator.Show(); });
            staff.onClick.AddListener(() => { Back(); admin.Show(); });
            sensitivity.minValue = GameSettings.LeastSensitive;
            sensitivity.maxValue = GameSettings.MostSensitive;
            sensitivity.onValueChanged.AddListener(percent => GameSettings.SteeringSensitivity = Fives(percent));
            for (int i = 0; i < days.Length; i++)
            {
                var speed = (DaySpeed)i;
                days[i].onClick.AddListener(() => GameSettings.DaySpeed = speed);
            }
            master.onValueChanged.AddListener(v => GameSettings.MasterVolume = Fives(v));
            sfx.onValueChanged.AddListener(v => GameSettings.SfxVolume = Fives(v));
            sirens.onValueChanged.AddListener(v => GameSettings.SirenVolume = Fives(v));
            mute.onClick.AddListener(() => GameSettings.Muted = !GameSettings.Muted);
            mouseLook.MouseLost += ShowAfterMouse;
            GameSettings.Changed += Refresh;
            Refresh();
        }

        static int Fives(float percent) => Mathf.RoundToInt(percent / 5f) * 5;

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
            for (int i = 0; i < days.Length; i++) days[i].image.color = i == (int)GameSettings.DaySpeed ? on : off;
            foreach ((Slider slider, Text words, int volume) in new[] { (master, masterWords, GameSettings.MasterVolume), (sfx, sfxWords, GameSettings.SfxVolume), (sirens, sirenWords, GameSettings.SirenVolume) })
            {
                slider.SetValueWithoutNotify(volume);
                words.text = volume + "%";
            }
            mute.image.color = GameSettings.Muted ? on : off;
            muteWords.text = GameSettings.Muted ? "On" : "Off";
        }
    }
}
