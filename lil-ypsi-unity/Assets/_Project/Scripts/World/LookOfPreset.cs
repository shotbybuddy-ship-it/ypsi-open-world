using LilYpsi.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LilYpsi.World
{
    /// <summary>
    /// The finishing touch of each graphics preset: film colours, glow around lights and dark edges for
    /// Balanced and High, nothing extra for Performance. Also turns bumps on surfaces on or off.
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public class LookOfPreset : MonoBehaviour
    {
        const string Rich = "LILYPSI_RICH";
        [SerializeField] VolumeProfile balanced, high;
        Volume volume;

        public bool Finished { get; private set; }
        public VolumeProfile Profile => volume.sharedProfile;

        void Awake()
        {
            volume = GetComponent<Volume>();
            GameSettings.Changed += Apply;
            Apply();
        }

        void Start() => Apply();
        void OnDestroy() => GameSettings.Changed -= Apply;

        void Apply()
        {
            Finished = GameSettings.Quality != QualityPreset.Performance;
            volume.sharedProfile = GameSettings.Quality == QualityPreset.High ? high : balanced;
            volume.enabled = Finished;
            if (Finished) Shader.EnableKeyword(Rich); else Shader.DisableKeyword(Rich);
            if (Camera.main != null) Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing = Finished;
        }
    }
}
