using System.Globalization;
using UnityEngine;

namespace LilYpsi.Core
{
    /// <summary>How long a day in the game lasts: like GTA 6 (2 h 24 min), like GTA 5 (48 min), or 12 minutes.</summary>
    public enum DaySpeed { Gta6, Gta5, Fast }

    /// <summary>
    /// What time it is in the city. Every visit starts at half past four in the afternoon. DayNight lets it
    /// run and shows it in the sky. In multiplayer the server calls Set, so everybody has the same time.
    /// </summary>
    public static class CityClock
    {
        public const float FirstHour = 16.5f;
        static readonly float[] minutesPerDay = { 144f, 48f, 12f };

        /// <summary>0 to 24. 16.5 is 4:30 PM.</summary>
        public static float Hour { get; private set; } = FirstHour;
        /// <summary>Days since the visit started.</summary>
        public static int Day { get; private set; }
        /// <summary>Stands still until the player has picked a neighborhood.</summary>
        public static bool Held { get; set; }

        /// <summary>Real minutes that one day in the game takes.</summary>
        public static float MinutesPerDay(DaySpeed speed) => minutesPerDay[(int)speed];
        /// <summary>Real seconds that one minute in the game takes. 6 at the speed of GTA 6.</summary>
        public static float SecondsPerMinute(DaySpeed speed) => MinutesPerDay(speed) * 60f / 1440f;

        /// <summary>Lets real time pass.</summary>
        public static void Tick(float seconds)
        {
            if (!Held) Set(Hour + seconds / SecondsPerMinute(GameSettings.DaySpeed) / 60f, Day);
        }

        /// <summary>An hour past midnight goes on into the next day.</summary>
        public static void Set(float hour, int day = 0)
        {
            int days = Mathf.FloorToInt(hour / 24f);
            Hour = hour - days * 24f;
            Day = day + days;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void StartOver()
        {
            Held = false;
            Set(FirstHour);
        }

        /// <summary>Such as 4:30 PM.</summary>
        public static string Words
        {
            get
            {
                int minutes = Mathf.FloorToInt(Hour * 60f + 0.001f) % 1440, hour = minutes / 60;
                return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00} {2}", (hour + 11) % 12 + 1, minutes % 60, hour < 12 ? "AM" : "PM");
            }
        }
    }
}
