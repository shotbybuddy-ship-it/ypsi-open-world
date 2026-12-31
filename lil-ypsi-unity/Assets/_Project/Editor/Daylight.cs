using LilYpsi.Core;
using LilYpsi.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Set Daylight In This Scene. An overcast late afternoon, the hour every visit starts
    /// at. In the city DayNight takes over from here; its colours for every hour are the ones to change.
    /// Also sets the shadow quality of the web version.
    /// </summary>
    public static class Daylight
    {
        const string SkyPath = "Assets/_Project/Materials/Sky.mat", ReflectionPath = "Assets/_Project/Materials/SkyReflection.asset";
        const string WebQuality = "Assets/Settings/Mobile_RPAsset.asset";
        static readonly DayNight.Look Now = DayNight.LookAt(CityClock.FirstHour);
        static readonly Color Horizon = Now.horizon, Ground = new(0.24f, 0.235f, 0.22f);

        [MenuItem("Lil Ypsi/Set Daylight In This Scene")]
        public static void Apply()
        {
            Light sun = null;
            foreach (Light light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional) sun = light;
            sun.color = Now.sunColour;
            sun.intensity = Now.sun;
            sun.transform.rotation = Quaternion.LookRotation(-DayNight.SunWay(Now.hour));
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = Now.shadows;

            RenderSettings.skybox = Sky();
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Now.sky;
            RenderSettings.ambientEquatorColor = Now.side;
            RenderSettings.ambientGroundColor = Now.ground;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Reflection();
            RenderSettings.reflectionIntensity = Now.mirror;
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
            sky.SetColor("_Middle", Now.middle);
            sky.SetColor("_Top", Now.top);
            sky.SetColor("_SunColour", Now.sunColour);
            sky.SetColor("_CloudColour", Now.cloud);
            sky.SetColor("_CloudShade", Now.underCloud);
            sky.SetFloat("_CloudAmount", Now.clouds);
            sky.SetFloat("_Stars", 0f);
            sky.SetFloat("_Moon", 0f);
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
                            Color above = Color.Lerp(Horizon, Color.Lerp(Now.middle, Now.cloud, 0.55f), Mathf.Clamp01(up * 1.6f));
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
