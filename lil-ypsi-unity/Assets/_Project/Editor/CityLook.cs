using System.Linq;
using LilYpsi.MapData;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Dress The Materials. Gives every solid material the shader LilYpsi/City with the right
    /// pictures, bumps, dirt and shine. Run it after painting pictures or after adding a material.
    /// Rebuild The Whole Look runs all steps of the look in the right order. None of them touches the map.
    /// </summary>
    public static class CityLook
    {
        const string Folder = "Assets/_Project/Materials/", OldShader = "Universal Render Pipeline/Lit";
        public const string ShaderName = "LilYpsi/City";

        [MenuItem("Lil Ypsi/Rebuild The Whole Look")]
        public static void RebuildAll()
        {
            SurfacePainter.Paint();
            FrontPainter.Paint();
            SceneryModels.Rebuild();
            Dress();
            SedanMaker.Rebuild();
            CrimeMaker.RebuildCar();
            CrimeMaker.RebuildYard();
            Dress();
            foreach (string scene in new[] { "YpsiStreets", "TestDrive" })
            {
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene($"Assets/_Project/Scenes/{scene}.unity");
                Daylight.Apply();
                UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
            }
            QualityMaker.Build();
            SoundSetup.Run();
            PracticeScene.Dress();
            ScreenMaker.Build();
            Debug.Log("[Look] Everything rebuilt");
        }

        [MenuItem("Lil Ypsi/Dress The Materials")]
        public static void Dress()
        {
            Shader city = Shader.Find(ShaderName);
            int switched = 0;
            foreach (Material m in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Project" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Select(AssetDatabase.LoadAssetAtPath<Material>))
            {
                if (m == null || m.shader.name != OldShader) continue;
                bool shines = m.IsKeywordEnabled("_EMISSION");
                Color light = m.GetColor("_EmissionColor");
                m.shader = city;
                m.shaderKeywords = new string[0];
                m.SetColor("_EmissionColor", shines ? light : Color.black);
                EditorUtility.SetDirty(m);
                switched++;
            }

            Ground("Asphalt", "Asphalt", SurfacePainter.AsphaltMetres, Color.white, 0.95f, 0.55f);
            Ground("Apron", "Asphalt", SurfacePainter.AsphaltMetres, new Color(1.62f, 1.58f, 1.50f), 0.6f, 0.45f);
            Ground("Landmarks/LotAsphalt", "Asphalt", SurfacePainter.AsphaltMetres, new Color(1.08f, 1.08f, 1.08f), 0.9f, 0.45f);
            Ground("Grass", "Grass", SurfacePainter.GrassMetres, Color.white, 1f, 0.75f);
            Ground("ParkGrass", "Grass", SurfacePainter.GrassMetres, new Color(0.90f, 1.06f, 0.80f), 1f, 0.6f);
            Ground("Sidewalk", "SidewalkSlab", 1f, Color.white, 0.9f, 0.5f).SetTextureScale("_BaseMap", new Vector2(1f, 1f / SurfacePainter.Slabs));
            foreach ((string name, Color colour) in new[] { ("RoadPaint", new Color(0.84f, 0.62f, 0.16f)), ("CrosswalkPaint", new Color(0.80f, 0.79f, 0.75f)) })
            {
                Material paint = Ground(name, "WornPaint", 1f, colour, 0.7f, 0.35f);
                paint.SetFloat("_WorldMetres", SurfacePainter.PaintMetres);
            }

            foreach (string wide in new[] { "Asphalt", "Apron", "Landmarks/LotAsphalt", "Grass", "ParkGrass" }) Load(wide).SetFloat("_Mixed", 1f);

            // Only High shows it: damp patches after the rain.
            foreach ((string name, float much) in new[] { ("Asphalt", 1f), ("Apron", 0.5f), ("Landmarks/LotAsphalt", 1f), ("Sidewalk", 0.6f), ("RoadPaint", 1f), ("CrosswalkPaint", 1f) }) Load(name).SetFloat("_Wets", much);

            Material fronts = Ground("Buildings", "BuildingFronts", 1f, Color.white, 1f, 0.42f);
            Switch(fronts, "_FRONTS", "_Fronts", true);

            Material river = Load("River");
            Switch(river, "_WATER", "_Water", true);
            river.SetColor("_BaseColor", new Color(0.105f, 0.135f, 0.120f));
            river.SetFloat("_Smoothness", 0.90f);

            Material concrete = Load("Concrete");
            concrete.SetColor("_BaseColor", new Color(0.50f, 0.485f, 0.455f));
            concrete.SetFloat("_Patchy", 0.8f);
            foreach (string name in new[] { "Landmarks/LandmarkSheet", "Landmarks/LotConcrete", "Landmarks/block", "Landmarks/brick", "Landmarks/concrete", "Landmarks/siding", "Landmarks/stone", "Landmarks/shingle", "BlockBrick", "BlockStone" })
                Load(name).SetFloat("_Patchy", 0.4f);
            Load("Landmarks/metal").SetFloat("_Metallic", 0.5f);
            Load("Landmarks/metal").SetFloat("_Smoothness", 0.5f);
            Material neon = Load("Landmarks/LandmarkNeon");
            neon.SetFloat("_PictureGlow", 1f);
            neon.SetColor("_EmissionColor", Color.white * 1.3f);

            var scenery = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Scenery/Scenery.mat");
            Switch(scenery, "_LEAVES", "_Leaves", true);
            scenery.SetVector("_LampUv", SceneryModels.LampAndLeaves);
            EditorUtility.SetDirty(scenery);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Look] Materials dressed, {switched} new ones switched to {ShaderName}");
        }

        static Material Load(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat");
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Ground(string name, string picture, float metres, Color colour, float bump, float dirt)
        {
            Material m = Load(name);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + picture + ".png"));
            m.SetTexture("_ReliefMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + picture + "Relief.png"));
            m.SetTextureScale("_BaseMap", Vector2.one / metres);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", 0.5f); // then the relief decides
            m.SetFloat("_Bump", bump);
            m.SetFloat("_Patchy", dirt);
            Switch(m, "_RELIEF", "_Relief", true);
            return m;
        }

        static void Switch(Material m, string keyword, string property, bool on)
        {
            m.SetFloat(property, on ? 1f : 0f);
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }
    }
}
