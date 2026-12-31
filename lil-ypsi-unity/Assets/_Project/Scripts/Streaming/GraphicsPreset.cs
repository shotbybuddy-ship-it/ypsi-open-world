using System;
using LilYpsi.Core;
using LilYpsi.MapData;
using UnityEngine;

namespace LilYpsi.Streaming
{
    /// <summary>
    /// Makes the game look like the chosen preset. Sharpness, shadows and smooth edges are in the quality
    /// level with the same name (QualityMaker makes those). How far the map is loaded and drawn is here.
    /// </summary>
    public class GraphicsPreset : MonoBehaviour
    {
        [Serializable]
        public struct Reach
        {
            [Tooltip("Metres of map to load. Must be well past the haze.")]
            public float map;
            [Tooltip("Where the haze starts, and where it hides everything.")]
            public float hazeStart, hazeEnd;
            [Tooltip("Trees closer than this are detailed and cast shadows.")]
            public float detailedTrees;
        }

        /// <summary>In the order of QualityPreset.</summary>
        public static readonly Reach[] Reaches =
        {
            new() { map = 500f, hazeStart = 100f, hazeEnd = 380f, detailedTrees = 55f },
            new() { map = 750f, hazeStart = 150f, hazeEnd = 560f, detailedTrees = 110f },
            new() { map = 950f, hazeStart = 200f, hazeEnd = 750f, detailedTrees = 140f },
        };

        [SerializeField] ChunkStreamer streamer;
        [SerializeField] SceneryDrawer scenery;

        QualityPreset? shown;
        int levelBefore;

        void Awake()
        {
            levelBefore = QualitySettings.GetQualityLevel();
            GameSettings.Changed += Apply;
            Apply();
        }

        void OnDestroy() => GameSettings.Changed -= Apply;

        void Apply()
        {
            QualityPreset wanted = GameSettings.Quality;
            if (shown == wanted) return;
            shown = wanted;
            int level = Array.IndexOf(QualitySettings.names, wanted.ToString());
            if (level < 0) Debug.LogWarning($"[Quality] There is no quality level called {wanted}. Run Lil Ypsi > Set Up The Graphics Presets.");
            else if (level != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(level, true);

            Reach reach = Reaches[(int)wanted];
            streamer.SetReach(reach.map, reach.hazeStart, reach.hazeEnd);
            scenery.Detailed = reach.detailedTrees;
            scenery.Farthest = reach.hazeEnd + 10f;
        }

#if UNITY_EDITOR
        // The editor would remember the last preset as a change to the project.
        void OnApplicationQuit() => QualitySettings.SetQualityLevel(levelBefore, true);
#endif
    }
}
