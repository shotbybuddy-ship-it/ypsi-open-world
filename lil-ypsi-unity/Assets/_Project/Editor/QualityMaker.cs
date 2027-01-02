using System;
using System.Linq;
using LilYpsi.Core;
using LilYpsi.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Set Up The Graphics Presets. Makes one Unity quality level for each QualityPreset,
    /// each with its own URP file in Assets/Settings. Balanced is the file that Daylight sets; the other two
    /// are copies of it with the changes below. Run it again after changing this or the daylight.
    /// </summary>
    public static class QualityMaker
    {
        const string Balanced = "Assets/Settings/Mobile_RPAsset.asset", OldName = "Mobile";
        const string PlainRenderer = "Assets/Settings/Mobile_Renderer.asset", HighRenderer = "Assets/Settings/High_Renderer.asset", Sample = "Assets/Settings/PC_Renderer.asset";
        public const string BalancedLook = "Assets/Settings/Balanced_Look.asset", HighLook = "Assets/Settings/High_Look.asset", PhoneLook = "Assets/Settings/Performance_Look.asset", StudioLook = "Assets/Settings/Studio_Look.asset";
        /// <summary>The dark corners of High, so the game can turn them off on a phone.</summary>
        public static ScriptableRendererFeature Corners => AssetDatabase.LoadAssetAtPath<UniversalRendererData>(HighRenderer).rendererFeatures.First(f => f != null);

        [MenuItem("Lil Ypsi/Set Up The Graphics Presets")]
        public static void Build()
        {
            var file = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(Balanced));
            file.FindProperty("m_SupportsHDR").boolValue = true;
            file.FindProperty("m_ColorGradingMode").intValue = 1; // film colours need bright light to stay bright
            file.ApplyModifiedPropertiesWithoutUndo();
            MakeLook(PhoneLook, QualityPreset.Performance);
            MakeLook(BalancedLook, QualityPreset.Balanced);
            MakeLook(HighLook, QualityPreset.High);
            MakeStudioLook();
            foreach (QualityPreset preset in Enum.GetValues(typeof(QualityPreset))) MakeLevel(preset, MakeFile(preset));
            AssetDatabase.SaveAssets();
            Debug.Log("[Quality] Levels: " + string.Join(", ", QualitySettings.names));
        }

        static UnityEngine.Object MakeFile(QualityPreset preset)
        {
            if (preset == QualityPreset.Balanced) return AssetDatabase.LoadMainAssetAtPath(Balanced);
            string path = $"Assets/Settings/{preset}_RPAsset.asset";
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) AssetDatabase.CopyAsset(Balanced, path);
            UnityEngine.Object file = AssetDatabase.LoadMainAssetAtPath(path);
            EditorUtility.CopySerialized(AssetDatabase.LoadMainAssetAtPath(Balanced), file);
            file.name = preset + "_RPAsset";
            bool high = preset == QualityPreset.High;
            var values = new SerializedObject(file);
            values.FindProperty("m_RenderScale").floatValue = high ? 1.2f : 0.75f;
            values.FindProperty("m_MSAA").intValue = high ? 4 : 1;
            values.FindProperty("m_ShadowDistance").floatValue = high ? 120f : 40f;
            values.FindProperty("m_MainLightShadowmapResolution").intValue = high ? 4096 : 1024;
            values.FindProperty("m_ShadowCascadeCount").intValue = high ? 2 : 1;
            values.FindProperty("m_SoftShadowsSupported").boolValue = high;
            // Also for phones: the small kind of HDR picture takes as much memory as a plain one, and lights can glow.
            values.FindProperty("m_SupportsHDR").boolValue = true;
            values.FindProperty("m_HDRColorBufferPrecision").intValue = 0;
            values.FindProperty("m_ColorGradingMode").intValue = 1;
            values.FindProperty("m_ColorGradingLutSize").intValue = high ? 32 : 24;
            if (high) values.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0).objectReferenceValue = MakeRenderer();
            values.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(file);
            return file;
        }

        // The renderer of High also darkens corners and the ground under things (ambient occlusion).
        static UnityEngine.Object MakeRenderer()
        {
            if (AssetDatabase.LoadMainAssetAtPath(HighRenderer) is UniversalRendererData there && there.rendererFeatures.Any(f => f != null)) return there;
            AssetDatabase.DeleteAsset(HighRenderer);
            AssetDatabase.CopyAsset(PlainRenderer, HighRenderer);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(HighRenderer);
            var from = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Sample).rendererFeatures.First(f => f.name.Contains("AmbientOcclusion"));
            var shade = UnityEngine.Object.Instantiate(from);
            shade.name = "ScreenSpaceAmbientOcclusion";
            AssetDatabase.AddObjectToAsset(shade, renderer);
            var values = new SerializedObject(shade);
            SerializedProperty settings = values.FindProperty("m_Settings");
            settings.FindPropertyRelative("Source").intValue = 0; // from the depth, there are no normals to read
            settings.FindPropertyRelative("Intensity").floatValue = 1.1f;
            settings.FindPropertyRelative("Radius").floatValue = 0.55f;
            settings.FindPropertyRelative("DirectLightingStrength").floatValue = 0.3f;
            settings.FindPropertyRelative("Downsample").boolValue = true;
            settings.FindPropertyRelative("Falloff").floatValue = 70f;
            values.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(shade, out _, out long id);
            var data = new SerializedObject(renderer);
            SerializedProperty list = data.FindProperty("m_RendererFeatures"), map = data.FindProperty("m_RendererFeatureMap");
            list.arraySize = map.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = shade;
            map.GetArrayElementAtIndex(0).longValue = id;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
            return renderer;
        }

        // Film colours: deep blacks, slightly washed-out, a little warm. Only real lights glow.
        static void MakeLook(string path, QualityPreset preset)
        {
            bool high = preset == QualityPreset.High, phone = preset == QualityPreset.Performance;
            VolumeProfile look = NewLook(path);
            Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>();
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(high ? 0.55f : phone ? 0.28f : 0.35f);
            bloom.scatter.Override(high ? 0.66f : phone ? 0.5f : 0.58f);
            bloom.highQualityFiltering.Override(false);
            bloom.maxIterations.Override(high ? 6 : phone ? 3 : 4);
            if (phone) bloom.downscale.Override(BloomDownscaleMode.Quarter);
            var grade = Add<ColorAdjustments>();
            grade.postExposure.Override(0.66f);
            grade.contrast.Override(4f);
            grade.saturation.Override(-7f);
            var tones = Add<ShadowsMidtonesHighlights>();
            tones.shadows.Override(new Vector4(0.96f, 1f, 1.05f, 0.03f));
            tones.highlights.Override(new Vector4(1.03f, 1f, 0.95f, 0f));
            if (high)
            {
                var edge = Add<Vignette>();
                edge.intensity.Override(0.22f);
                edge.smoothness.Override(0.55f);
                // Dark corners and ground under things. Since Unity 6000.7 the numbers on the renderer do nothing, only these do.
                // From the depth: by itself it would ask for normals, which our shaders do not draw, and then it sees nothing.
                var corners = Add<ScreenSpaceAmbientOcclusionVolumeOverride>();
                corners.mode = ScreenSpaceAmbientOcclusionMode.SSAO;
                corners.quality = ScreenSpaceAmbientOcclusionQuality.Custom; // or the depth source below does not count
                corners.depthSource = ScreenSpaceAmbientOcclusionDepthSource.Depth;
                corners.normalQuality = ScreenSpaceAmbientOcclusionNormalQuality.Medium;
                corners.intensity = 1.1f;
                corners.radius = 0.55f;
                corners.directLightingStrength = 0.3f;
                corners.falloffDistance = 70f;
                corners.downsample = true;
                corners.SetAllOverridesTo(true);
                // Only for the Drone Cam while it follows somebody: LookOfPreset turns it on and moves it.
                var soft = Add<DepthOfField>();
                soft.mode.Override(DepthOfFieldMode.Gaussian);
                soft.gaussianStart.Override(LookOfPreset.SoftFrom);
                soft.gaussianEnd.Override(LookOfPreset.SoftTo);
                soft.gaussianMaxRadius.Override(0.5f);
                soft.highQualitySampling.Override(false);
            }
            EditorUtility.SetDirty(look);

            T Add<T>() where T : VolumeComponent => AddTo<T>(look);
        }

        // The Character Creator and the clothing shops: the person is sharp, the lights behind are soft.
        static void MakeStudioLook()
        {
            VolumeProfile look = NewLook(StudioLook);
            var soft = AddTo<DepthOfField>(look);
            soft.mode.Override(DepthOfFieldMode.Gaussian); // the other kind draws a halo around the person
            soft.gaussianStart.Override(5.4f); // Studio moves these two with the person
            soft.gaussianEnd.Override(8f);
            soft.gaussianMaxRadius.Override(1.5f);
            soft.highQualitySampling.Override(true);
            // No dark corners here. They are on by themselves, and take away the depth that the lens needs.
            var corners = AddTo<ScreenSpaceAmbientOcclusionVolumeOverride>(look);
            corners.intensity = 0f;
            corners.SetAllOverridesTo(true);
            EditorUtility.SetDirty(look);
        }

        static VolumeProfile NewLook(string path)
        {
            AssetDatabase.DeleteAsset(path);
            var look = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(look, path);
            return look;
        }

        static T AddTo<T>(VolumeProfile look) where T : VolumeComponent
        {
            T part = look.Add<T>();
            part.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(part, look);
            return part;
        }

        static void MakeLevel(QualityPreset preset, UnityEngine.Object file)
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").First());
            SerializedProperty levels = settings.FindProperty("m_QualitySettings");
            int at = -1, balanced = 0;
            for (int i = 0; i < levels.arraySize; i++)
            {
                string name = levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue;
                if (name == preset.ToString() || preset == QualityPreset.Balanced && name == OldName) at = i;
                if (name == QualityPreset.Balanced.ToString() || name == OldName) balanced = i;
            }
            if (at < 0)
            {
                // A new one copies the one before it. Put it at the end, so the numbers of the others stay the same.
                levels.InsertArrayElementAtIndex(balanced);
                at = levels.arraySize - 1;
                levels.MoveArrayElement(balanced + 1, at);
            }
            SerializedProperty level = levels.GetArrayElementAtIndex(at);
            level.FindPropertyRelative("name").stringValue = preset.ToString();
            level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = file;
            // Bumps and shine at half the sharpness on phones. The colours stay sharp, see ReliefPicture.
            level.FindPropertyRelative("globalTextureMipmapLimit").intValue = preset == QualityPreset.Performance ? 1 : 0;
            level.FindPropertyRelative("excludedTargetPlatforms").ClearArray();
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
