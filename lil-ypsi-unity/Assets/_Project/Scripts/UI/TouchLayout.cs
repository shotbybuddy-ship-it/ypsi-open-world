using System;
using LilYpsi.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LilYpsi.UI
{
    /// <summary>
    /// Makes one screen bigger for fingers while touch controls are on, and moves things that would be under
    /// a thumb. Everything goes back when touch controls are turned off.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class TouchLayout : MonoBehaviour
    {
        /// <summary>The smallest screen everything has to fit in, in the units of the canvas.</summary>
        public static readonly Vector2 Normal = new(700f, 720f), Touch = new(836f, 470f);

        [Serializable]
        public struct Spot
        {
            public RectTransform what;
            [Tooltip("The corner of the screen it hangs from, and how far from it.")]
            public Vector2 corner, at;
            public Vector2 size;
            public float scale;
        }

        [Tooltip("Where things are with touch controls.")]
        [SerializeField] Spot[] touch = { };

        CanvasScaler scaler;
        Spot[] normal;

        void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
            normal = Array.ConvertAll(touch, t => new Spot { what = t.what, corner = t.what.anchorMin, at = t.what.anchoredPosition, size = t.what.sizeDelta, scale = t.what.localScale.x });
            GameSettings.Changed += Apply;
            Apply();
        }

        void OnDestroy() => GameSettings.Changed -= Apply;

        void Apply()
        {
            bool fingers = GameSettings.TouchControls;
            scaler.referenceResolution = fingers ? Touch : Normal;
            foreach (Spot s in fingers ? touch : normal)
            {
                s.what.anchorMin = s.what.anchorMax = s.what.pivot = s.corner;
                s.what.anchoredPosition = s.at;
                s.what.sizeDelta = s.size;
                s.what.localScale = Vector3.one * s.scale;
            }
        }
    }
}
