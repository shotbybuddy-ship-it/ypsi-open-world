using System.Collections.Generic;
using LilYpsi.Core;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.World
{
    /// <summary>
    /// Tells the city shader which lights are near: headlights, police lights, and at night the closest
    /// streetlights. Weaker computers get fewer. The farthest ones fade, so none pops in or out.
    /// </summary>
    public class NightLights : MonoBehaviour
    {
        const int Most = 24; // the same number is in City.hlsl
        /// <summary>In the order of QualityPreset.</summary>
        public static readonly int[] Limits = { 8, 16, 24 };
        const float Farthest = 150f, Room = 30f, LookAgain = 0.4f, Ahead = 28f;
        static readonly int atId = Shader.PropertyToID("_CityLightAt"), colourId = Shader.PropertyToID("_CityLightColour"), wayId = Shader.PropertyToID("_CityLightWay"), countId = Shader.PropertyToID("_CityLightCount");
        static readonly Color sodium = new(1f, 0.66f, 0.34f);

        readonly Vector4[] at = new Vector4[Most], colours = new Vector4[Most], ways = new Vector4[Most];
        readonly List<(Vector3 at, float reach)> lamps = new();
        SceneryDrawer[] scenery;
        float lookAt;
        int count;

        /// <summary>Lights shining now, and how many of them are streetlights.</summary>
        public int Count => count;
        public int Lamps { get; private set; }

        void Start() => scenery = FindObjectsByType<SceneryDrawer>();

        void OnDisable() => Shader.SetGlobalFloat(countId, 0f);

        void LateUpdate()
        {
            Camera eye = Camera.main;
            if (eye == null) return;
            int limit = Limits[(int)GameSettings.Quality];
            count = Lamps = 0;
            // In a house only its own lamps, or the lights of the street above would use up the few a phone gets.
            bool indoors = DayNight.Indoors;
            float farthest = indoors ? Room : Farthest;
            Vector3 focus = eye.transform.position + Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized * (indoors ? 0f : Ahead);

            foreach (CityLight light in CityLight.all)
            {
                float away = Vector3.Distance(light.transform.position, focus);
                if (count == limit || light.Strength <= 0.001f || away > farthest) continue;
                Add(light.transform.position, light.Reach, light.Colour * (light.Strength * Fade(away, farthest)), light.transform.forward, light.Beam);
            }

            if (DayNight.Night > 0.01f && !indoors)
            {
                if (Time.unscaledTime >= lookAt) FindLamps(focus);
                int room = limit - count;
                float edge = lamps.Count > room ? Mathf.Min(Farthest, Vector3.Distance(lamps[room].at, focus)) : Farthest;
                for (int i = 0; i < Mathf.Min(room, lamps.Count); i++, Lamps++)
                    Add(lamps[i].at, lamps[i].reach, sodium * (4.6f * DayNight.Night * Fade(Vector3.Distance(lamps[i].at, focus), edge)), Vector3.down, 150f);
            }

            Shader.SetGlobalVectorArray(atId, at);
            Shader.SetGlobalVectorArray(colourId, colours);
            Shader.SetGlobalVectorArray(wayId, ways);
            Shader.SetGlobalFloat(countId, count);
        }

        void FindLamps(Vector3 focus)
        {
            lookAt = Time.unscaledTime + LookAgain;
            lamps.Clear();
            foreach (SceneryDrawer s in scenery) if (s != null) s.FindLamps(focus, Farthest, lamps);
            foreach (NightLamp l in NightLamp.all) if ((l.transform.position - focus).sqrMagnitude < Farthest * Farthest) lamps.Add((l.transform.position, l.Reach));
            lamps.Sort((a, b) => (a.at - focus).sqrMagnitude.CompareTo((b.at - focus).sqrMagnitude));
        }

        static float Fade(float away, float edge) => Mathf.Clamp01((edge - away) / (edge * 0.3f));

        void Add(Vector3 where, float reach, Color colour, Vector3 way, float beam)
        {
            at[count] = new Vector4(where.x, where.y, where.z, 1f / reach);
            colours[count] = new Vector4(colour.r, colour.g, colour.b, beam);
            ways[count] = new Vector4(way.x, way.y, way.z, Mathf.Cos(beam * 0.5f * Mathf.Deg2Rad));
            count++;
        }
    }
}
