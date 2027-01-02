using System;
using LilYpsi.Core;
using UnityEngine;

namespace LilYpsi.World
{
    /// <summary>
    /// Lets the clock run and paints the hour: sky, clouds, sun or moon, shadows, haze and the light in the
    /// shade. Muted, overcast Midwest colours by day, dark blue with warm windows at night. How far the haze
    /// reaches is not decided here but by the graphics preset.
    /// </summary>
    public class DayNight : MonoBehaviour
    {
        /// <summary>How the city looks at one hour. Between two of these everything changes smoothly.</summary>
        public struct Look
        {
            public float hour, sun, shadows, clouds, mirror, stars, night;
            public Color sunColour, sky, side, ground, horizon, middle, top, cloud, underCloud;
        }

        public const float Sunrise = 6.3f, Sunset = 20.2f;
        const float Every = 0.1f;

        static readonly Look[] looks =
        {
            At(0f,    0.50f, 0.60f, 0.45f, 0.30f, 1f,   1f,   "8FA6D8", "3A486E", "2F3954", "222732", "1B2233", "111829", "080D1A", "2A3246", "121724"),
            At(4.8f,  0.45f, 0.60f, 0.50f, 0.30f, 0.9f, 1f,   "8FA6D8", "3A476B", "303954", "222732", "1E2536", "131A2B", "0A0F1C", "2C3448", "141926"),
            At(6.3f,  0f,    0.40f, 0.60f, 0.45f, 0.2f, 0.75f,"E8B48C", "4F566A", "4B4A54", "2B2A2C", "8D7F80", "566079", "2F3B55", "8C7F85", "4A4E5E"),
            At(7.4f,  0.75f, 0.60f, 0.62f, 0.65f, 0f,   0.15f,"FFCB99", "7D8798", "767678", "46433F", "C2AE9E", "8E99A9", "596A83", "D2BEB0", "737784"),
            At(9.5f,  1.15f, 0.66f, 0.72f, 0.85f, 0f,   0f,   "FFEBD2", "98A2AD", "8A8E90", "53514B", "B7BFC4", "8C9AA7", "5F7389", "D6D7D6", "7F868E"),
            At(13f,   1.25f, 0.66f, 0.80f, 0.90f, 0f,   0f,   "FFF3E2", "9CA6B0", "8F9394", "57554F", "B4BBBF", "8A97A3", "60728A", "D4D5D4", "7E858C"),
            At(16.5f, 1.20f, 0.70f, 0.82f, 0.85f, 0f,   0f,   "FFE6C4", "929CA8", "898B8B", "53504A", "B3B5B4", "87919B", "596A7F", "D3CFC7", "747A83"),
            At(18.3f, 0.95f, 0.66f, 0.76f, 0.75f, 0f,   0.08f,"FFBF82", "7C8496", "7B7672", "474340", "BFA389", "86889A", "4D5A75", "D9B99B", "6B6A77"),
            At(19.5f, 0.45f, 0.50f, 0.70f, 0.55f, 0.05f,0.6f, "FF9560", "545B74", "57525A", "322F31", "9E7664", "5F6078", "303B58", "A98078", "484A5C"),
            At(20.2f, 0f,    0.40f, 0.62f, 0.42f, 0.3f, 0.9f, "C98872", "465070", "434558", "2C2A31", "53495A", "363E59", "1B253E", "5C5365", "2A3044"),
            At(21.5f, 0.48f, 0.60f, 0.50f, 0.30f, 0.9f, 1f,   "8FA6D8", "3B4970", "303B57", "232833", "20283B", "141C30", "0A101F", "2F374D", "151A29"),
        };

        [SerializeField] Light sun;

        static readonly int nightId = Shader.PropertyToID("_CityNight"), mirrorId = Shader.PropertyToID("_CityMirror"), sunId = Shader.PropertyToID("_SunColour");
        static readonly int[] skyIds = Array.ConvertAll(new[] { "_Horizon", "_Middle", "_Top", "_Ground", "_CloudColour", "_CloudShade", "_CloudAmount", "_Stars", "_Moon" }, Shader.PropertyToID);

        Material sky, original;
        float paintAt;

        /// <summary>0 by day, 1 at night. Lamps, windows and headlights follow it.</summary>
        public static float Night { get; private set; }
        public Look Now { get; private set; }
        public Light Sun => sun;

        // Inside a house: no sun, and the same dim warm light in every corner at any hour. The lamps in the room do the rest.
        static readonly Color roomAbove = new(0.33f, 0.29f, 0.25f), roomSide = new(0.27f, 0.235f, 0.20f), roomBelow = new(0.15f, 0.125f, 0.105f);
        static bool indoors;
        static DayNight shown;
        /// <summary>Our player is in a house. Only this screen changes, the city goes on.</summary>
        public static bool Indoors
        {
            get => indoors;
            set
            {
                if (indoors == value) return;
                indoors = value;
                if (shown != null) shown.Paint();
            }
        }

        void Awake()
        {
            (shown, indoors) = (this, false);
            CityClock.StopFilming();
            CityClock.Set(CityClock.FirstHour);
            // A copy, or playing in the editor would change the project's sky.
            original = RenderSettings.skybox;
            RenderSettings.skybox = sky = new Material(original);
            GameSettings.Changed += Paint;
            Paint();
        }

        void OnDestroy()
        {
            if (shown == this) (shown, indoors) = (null, false);
            GameSettings.Changed -= Paint;
            if (RenderSettings.skybox == sky) RenderSettings.skybox = original;
            Destroy(sky);
            Night = 0f; // the practice scene has no night
            Shader.SetGlobalFloat(nightId, 0f);
            Shader.SetGlobalColor(mirrorId, Color.clear);
        }

        void Update()
        {
            if (!Controls.Paused || CityClock.Shared) CityClock.Tick(CityClock.Shared ? Time.unscaledDeltaTime : Time.deltaTime);
            if (Time.unscaledTime < paintAt) return;
            paintAt = Time.unscaledTime + Every;
            Paint();
        }

        /// <summary>Shows the time on the clock right now.</summary>
        public void Paint()
        {
            float hour = CityClock.Hour;
            Look look = Now = LookAt(hour);
            Night = look.night;
            bool moon = hour < Sunrise || hour > Sunset;

            sun.transform.rotation = Quaternion.LookRotation(-SunWay(hour));
            sun.color = look.sunColour;
            sun.intensity = look.sun;
            sun.shadowStrength = look.shadows;

            RenderSettings.ambientSkyColor = look.sky;
            RenderSettings.ambientEquatorColor = look.side;
            // The sun on the street throws some of its colour back up, under roofs, cars and chins.
            RenderSettings.ambientGroundColor = look.ground + look.sunColour * (look.sun * (1f - look.night) * 0.07f);
            RenderSettings.reflectionIntensity = look.mirror;
            RenderSettings.fogColor = look.horizon;

            if (indoors)
            {
                sun.intensity = 0f;
                (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.reflectionIntensity) = (roomAbove, roomSide, roomBelow, 0.12f);
            }

            sky.SetColor(skyIds[0], look.horizon);
            sky.SetColor(skyIds[1], look.middle);
            sky.SetColor(skyIds[2], look.top);
            sky.SetColor(skyIds[3], look.horizon); // past the haze there is nothing to see
            sky.SetColor(skyIds[4], look.cloud);
            sky.SetColor(skyIds[5], look.underCloud);
            sky.SetFloat(skyIds[6], look.clouds);
            sky.SetFloat(skyIds[7], look.stars);
            sky.SetFloat(skyIds[8], moon ? 1f : 0f);
            sky.SetColor(sunId, look.sunColour * Mathf.Clamp01(look.sun * (moon ? 3f : 1f)));
            Shader.SetGlobalFloat(nightId, look.night);
            Shader.SetGlobalColor(mirrorId, Mirror(look));
        }

        // Paint, glass and water mirror one small sky picture, made for the first hour. This gives it the colours of this hour:
        // warm at dusk, blue at night. How bright it is comes from Look.mirror.
        static readonly Color madeFor = Hue(LookAt(CityClock.FirstHour));
        static Color Mirror(Look look)
        {
            Color now = Hue(look);
            float bright = Mathf.Lerp(1f, 0.74f, look.night);
            return new Color(now.r / madeFor.r * bright, now.g / madeFor.g * bright, now.b / madeFor.b * bright, 1f);
        }

        // The colour of the sky without how bright it is.
        static Color Hue(Look look)
        {
            Color c = (look.horizon * 2f + look.middle + look.cloud) / 4f;
            return c / Mathf.Max(0.001f, c.r * 0.3f + c.g * 0.59f + c.b * 0.11f);
        }

        /// <summary>Where the sun is, or at night the moon. It rises in the east, is south at noon and sets in the west.</summary>
        public static Vector3 SunWay(float hour)
        {
            bool moon = hour < Sunrise || hour > Sunset;
            float t = moon ? Mathf.Repeat(hour - Sunset, 24f) / (24f - Sunset + Sunrise) : (hour - Sunrise) / (Sunset - Sunrise);
            // Never quite at the horizon: shadows would become endless.
            float up = (moon ? 24f : 9f) + Mathf.Sin(t * Mathf.PI) * (moon ? 26f : 36f), compass = Mathf.Lerp(90f, 270f, t);
            return Quaternion.Euler(-up, compass, 0f) * Vector3.forward;
        }

        public static Look LookAt(float hour)
        {
            int next = Array.FindIndex(looks, l => l.hour > hour), last = (next < 0 ? looks.Length : next) - 1;
            Look a = looks[last], b = looks[next < 0 ? 0 : next];
            float end = next < 0 ? 24f : b.hour, t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.hour, end, hour));
            float F(float x, float y) => Mathf.Lerp(x, y, t);
            Color C(Color x, Color y) => Color.Lerp(x, y, t);
            return new Look
            {
                hour = hour, sun = F(a.sun, b.sun), shadows = F(a.shadows, b.shadows), clouds = F(a.clouds, b.clouds), mirror = F(a.mirror, b.mirror), stars = F(a.stars, b.stars), night = F(a.night, b.night),
                sunColour = C(a.sunColour, b.sunColour), sky = C(a.sky, b.sky), side = C(a.side, b.side), ground = C(a.ground, b.ground),
                horizon = C(a.horizon, b.horizon), middle = C(a.middle, b.middle), top = C(a.top, b.top), cloud = C(a.cloud, b.cloud), underCloud = C(a.underCloud, b.underCloud),
            };
        }

        static Look At(float hour, float sun, float shadows, float clouds, float mirror, float stars, float night, params string[] c)
        {
            Color Hex(int i) => ColorUtility.TryParseHtmlString("#" + c[i].Substring(0, 6), out Color colour) ? colour : throw new ArgumentException(c[i]);
            return new Look
            {
                hour = hour, sun = sun, shadows = shadows, clouds = clouds, mirror = mirror, stars = stars, night = night,
                sunColour = Hex(0), sky = Hex(1), side = Hex(2), ground = Hex(3), horizon = Hex(4), middle = Hex(5), top = Hex(6), cloud = Hex(7), underCloud = Hex(8),
            };
        }
    }
}
