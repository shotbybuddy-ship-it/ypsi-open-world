using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Set Daylight In This Scene. Soft sky, warm sun, gentle light in the shade and
    /// haze that matches the horizon. Also sets the shadow quality of the web version.
    /// </summary>
    public static class Daylight
    {
        const string SkyPath = "Assets/_Project/Materials/Sky.mat", ReflectionPath = "Assets/_Project/Materials/SkyReflection.asset";
        const string WebQuality = "Assets/Settings/Mobile_RPAsset.asset";
        static readonly Color Horizon = new(0.80f, 0.85f, 0.88f), Middle = new(0.56f, 0.70f, 0.83f), Top = new(0.33f, 0.50f, 0.70f), Ground = new(0.36f, 0.36f, 0.31f);

        [MenuItem("Lil Ypsi/Set Daylight In This Scene")]
        public static void Apply()
        {
            Light sun = null;
            foreach (Light light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional) sun = light;
            sun.color = new Color(1f, 0.95f, 0.87f);
            sun.intensity = 1.35f;
            sun.transform.rotation = Quaternion.Euler(47f, -38f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;

            RenderSettings.skybox = Sky();
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.57f, 0.64f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.46f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.27f, 0.26f, 0.23f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Reflection();
            RenderSettings.reflectionIntensity = 0.8f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Horizon;
            RenderSettings.fogStartDistance = 150f;
            RenderSettings.fogEndDistance = 560f;
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            WebShadows();
        }

        static Material Sky()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (sky == null) AssetDatabase.CreateAsset(sky = new Material(Shader.Find("LilYpsi/Sky")), SkyPath);
            sky.SetColor("_Horizon", Horizon);
            sky.SetColor("_Middle", Middle);
            sky.SetColor("_Top", Top);
            sky.SetColor("_Ground", Horizon); // past the haze there is nothing to see
            EditorUtility.SetDirty(sky);
            return sky;
        }

        // A tiny sky picture for car paint, glass and water to mirror.
        static Cubemap Reflection()
        {
            const int size = 32;
            var cube = new Cubemap(size, TextureFormat.RGB24, true) { name = "SkyReflection" };
            for (int mip = 0; mip < cube.mipmapCount; mip++)
            {
                int side = Mathf.Max(1, size >> mip);
                float blur = 0.04f + 0.9f * mip / (cube.mipmapCount - 1);
                for (int face = 0; face < 6; face++)
                {
                    var pixels = new Color[side * side];
                    for (int y = 0; y < side; y++)
                        for (int x = 0; x < side; x++)
                        {
                            float u = (x + 0.5f) / side * 2f - 1f, v = 1f - (y + 0.5f) / side * 2f;
                            float up = (CubemapFace)face switch { CubemapFace.PositiveY => 1f, CubemapFace.NegativeY => -1f, _ => v } / Mathf.Sqrt(1f + u * u + v * v);
                            Color above = Color.Lerp(Horizon, Top, Mathf.Clamp01(up * 1.3f));
                            pixels[y * side + x] = Color.Lerp(Ground, above, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-blur, blur, up)));
                        }
                    cube.SetPixels(pixels, (CubemapFace)face, mip);
                }
            }
            cube.Apply(false);
            var old = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
            if (old == null) { AssetDatabase.CreateAsset(cube, ReflectionPath); return cube; }
            EditorUtility.CopySerialized(cube, old);
            EditorUtility.SetDirty(old);
            return old;
        }

        static void WebShadows()
        {
            var quality = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(WebQuality));
            quality.FindProperty("m_SoftShadowsSupported").boolValue = true;
            quality.FindProperty("m_SoftShadowQuality").intValue = 2; // medium
            quality.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            quality.FindProperty("m_ShadowDistance").floatValue = 75f;
            quality.FindProperty("m_ShadowCascadeCount").intValue = 2;
            quality.FindProperty("m_Cascade2Split").floatValue = 0.28f;
            quality.FindProperty("m_MSAA").intValue = 2;
            quality.FindProperty("m_RenderScale").floatValue = 1f;
            quality.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
