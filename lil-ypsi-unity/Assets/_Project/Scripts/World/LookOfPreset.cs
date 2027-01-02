using LilYpsi.Core;
using LilYpsi.Creator;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LilYpsi.World
{
    /// <summary>
    /// The finishing touch of each graphics preset. All of them have film colours and a glow around lights, the one for
    /// phones very light. Balanced and High have bumps on surfaces. Only High on a computer also has dark corners, damp
    /// streets and a lens that makes the background soft (in the Character Creator, in the clothing shops and behind what the
    /// Drone Cam follows): a phone that is set to High does without those three.
    /// </summary>
    [RequireComponent(typeof(Volume))]
    public class LookOfPreset : MonoBehaviour
    {
        const string Rich = "LILYPSI_RICH";
        /// <summary>Metres where the distance starts to get soft, and where it is as soft as it gets.</summary>
        public const float SoftFrom = 190f, SoftTo = 620f;
        static readonly int wet = Shader.PropertyToID("_CityWet");

        [SerializeField] VolumeProfile balanced, high, phone, studio;
        [Tooltip("The dark corners (ambient occlusion) of High.")]
        [SerializeField] ScriptableRendererFeature corners;
        [SerializeField] DroneCam drone;
        Volume volume;
        VolumeProfile shown;
        DepthOfField soft;
        static LookOfPreset here;

        /// <summary>High on a computer, with everything there is.</summary>
        public static bool Everything => GameSettings.Quality == QualityPreset.High && !TouchDevice.Here;
        /// <summary>The soft background of the Character Creator and the clothing shops, or null when this preset has none.</summary>
        public static VolumeProfile StudioLook => here != null && Everything ? here.studio : null;

        /// <summary>Has bumps and everything else that is too much for a phone.</summary>
        public bool Finished { get; private set; }
        public VolumeProfile Profile => shown;

        void Awake()
        {
            here = this;
            volume = GetComponent<Volume>();
            GameSettings.Changed += Apply;
            Apply();
        }

        void Start() => Apply();

        void OnDestroy()
        {
            if (here == this) here = null;
            GameSettings.Changed -= Apply;
            Shader.SetGlobalFloat(wet, 0f);
        }

        void Apply()
        {
            Finished = GameSettings.Quality != QualityPreset.Performance;
            volume.profile = null; // the copy of before
            volume.sharedProfile = GameSettings.Quality switch { QualityPreset.High => high, QualityPreset.Balanced => balanced, _ => phone };
            // A copy on High, because the focus moves, and that must not change the file.
            shown = GameSettings.Quality == QualityPreset.High ? volume.profile : volume.sharedProfile;
            if (shown.TryGet(out soft)) soft.active = false;
            volume.enabled = true;
            // The file of the renderer is only touched where it never gets saved.
            if (TouchDevice.Here && corners != null) corners.SetActive(false);
            Shader.SetGlobalFloat(wet, Everything ? 1f : 0f);
            if (Finished) Shader.EnableKeyword(Rich); else Shader.DisableKeyword(Rich);
            if (Camera.main != null) Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        // The Drone Cam keeps what it follows sharp. The tighter its lens, the softer the city behind.
        void LateUpdate()
        {
            if (soft == null) return;
            bool follows = Everything && drone != null && drone.Flying && drone.Following;
            if (follows) soft.active = true;
            else if (soft.active && soft.gaussianStart.value > SoftFrom * 0.9f) soft.active = false; // all sharp again, and no work
            if (!soft.active) return;
            float from = follows ? drone.FocusDistance * 1.3f + 5f : SoftFrom, to = follows ? from * Mathf.Lerp(7f, 2.2f, drone.Tight) + 12f : SoftTo;
            float part = 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime);
            soft.gaussianStart.Override(Mathf.Lerp(soft.gaussianStart.value, from, part));
            soft.gaussianEnd.Override(Mathf.Lerp(soft.gaussianEnd.value, to, part));
            soft.gaussianMaxRadius.Override(Mathf.Lerp(soft.gaussianMaxRadius.value, follows ? Mathf.Lerp(0.6f, 1.4f, drone.Tight) : 0.5f, part));
        }
    }
}
