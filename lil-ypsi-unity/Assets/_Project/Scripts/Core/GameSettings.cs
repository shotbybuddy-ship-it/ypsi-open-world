using System;
using UnityEngine;

namespace LilYpsi.Core
{
    /// <summary>How good the game looks against how fast it runs. The names are also the names of Unity's quality levels.</summary>
    public enum QualityPreset { Performance, Balanced, High }

    /// <summary>How to steer with a finger: a pad with Left and Right, or a stick.</summary>
    public enum SteeringStyle { Buttons, Thumbstick }

    /// <summary>
    /// What the player chose in the Settings menu. Every change is saved at once, next to the cash. Until
    /// somebody chooses, a phone or tablet gets Performance and touch controls, and a computer gets neither.
    /// </summary>
    public static class GameSettings
    {
        const string QualityKey = "Quality", TouchKey = "TouchControls", SteeringKey = "SteeringStyle", SensitivityKey = "SteeringSensitivity";
        /// <summary>Percent.</summary>
        public const int LeastSensitive = 50, MostSensitive = 150;

        static ISettingsStore store;
        static QualityPreset quality;
        static bool touch;
        static SteeringStyle steering;
        static int sensitivity = 100;

        /// <summary>Called when a choice changes.</summary>
        public static event Action Changed;

        public static QualityPreset Quality
        {
            get => quality;
            set
            {
                store.Save(QualityKey, (int)value);
                if (quality == value) return;
                quality = value;
                Changed?.Invoke();
            }
        }

        /// <summary>True while the game is played with a finger: buttons on the screen, bigger menus, a free mouse.</summary>
        public static bool TouchControls
        {
            get => touch;
            set
            {
                store.Save(TouchKey, value ? 1 : 0);
                if (touch == value) return;
                touch = value;
                Changed?.Invoke();
            }
        }

        public static SteeringStyle Steering
        {
            get => steering;
            set
            {
                store.Save(SteeringKey, (int)value);
                if (steering == value) return;
                steering = value;
                Changed?.Invoke();
            }
        }

        /// <summary>How strongly touch steering turns, in percent. 100 is normal.</summary>
        public static int SteeringSensitivity
        {
            get => sensitivity;
            set
            {
                value = Math.Clamp(value, LeastSensitive, MostSensitive);
                store.Save(SensitivityKey, value);
                if (sensitivity == value) return;
                sensitivity = value;
                Changed?.Invoke();
            }
        }

        // The editor keeps old values around between plays.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Changed = null;
            Load(new LocalSettingsStore(), TouchDevice.Here);
            TouchDevice.AllowKeyboard(false);
        }

        /// <summary>Reads the saved choices, or picks what suits the device.</summary>
        public static void Load(ISettingsStore from, bool touchDevice)
        {
            store = from;
            quality = from.TryLoad(QualityKey, out int level) && Enum.IsDefined(typeof(QualityPreset), level) ? (QualityPreset)level
                    : touchDevice ? QualityPreset.Performance : QualityPreset.Balanced;
            touch = from.TryLoad(TouchKey, out int on) ? on != 0 : touchDevice;
            steering = from.TryLoad(SteeringKey, out int style) && Enum.IsDefined(typeof(SteeringStyle), style) ? (SteeringStyle)style : SteeringStyle.Buttons;
            sensitivity = from.TryLoad(SensitivityKey, out int percent) ? Math.Clamp(percent, LeastSensitive, MostSensitive) : 100;
            Changed?.Invoke();
        }
    }
}
