using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Characters > 1 Import The Mixamo Files. Gives the characters, their pictures and the animations the
    /// right import settings: humanoid bones, small compressed pictures, and clips that stay on the spot. Slim a new
    /// character first with Tools/fbx-slim.js, the files from Mixamo are far too big.
    /// </summary>
    public static class MixamoImport
    {
        public const string Bodies = "Assets/Models/Characters/", Clips = Bodies + "Animations/", Pictures = "Assets/Materials/Characters/";
        /// <summary>All clips were downloaded for Lewis, so they are read with his bones.</summary>
        const string ClipOwner = "Ch12";

        public static IEnumerable<string> BodyPaths => Files(Bodies).Where(p => !p.StartsWith(Clips));
        public static string BodyPath(string file) => BodyPaths.First(p => Path.GetFileNameWithoutExtension(p) == file);
        static IEnumerable<string> Files(string folder) => Directory.GetFiles(folder, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p, System.StringComparer.Ordinal);

        [MenuItem("Lil Ypsi/Characters/1 Import The Mixamo Files")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (string path in Directory.GetFiles(Pictures, "*.png", SearchOption.AllDirectories)) Picture(path.Replace('\\', '/'));
                foreach (string path in BodyPaths) Body(path);
            }
            finally { AssetDatabase.StopAssetEditing(); }

            Avatar owner = AssetDatabase.LoadAllAssetsAtPath(BodyPath(ClipOwner)).OfType<Avatar>().Single();
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (string path in Files(Clips)) Clip(path, owner);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.SaveAssets();

            foreach (string path in BodyPaths)
            {
                Avatar a = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().SingleOrDefault();
                if (a == null || !a.isValid || !a.isHuman) Debug.LogError($"[Mixamo] {path} has no good human bones");
            }
            foreach (string path in Files(Clips))
                if (ClipAt(path) is not { isHumanMotion: true }) Debug.LogError($"[Mixamo] {path} is no human motion");
            Debug.Log($"[Mixamo] {BodyPaths.Count()} characters and {Files(Clips).Count()} clips imported");
        }

        static void Picture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            bool bumps = name.Contains("normal"), body = name.Contains("1001_diffuse") || name.Contains("body_diffuse");
            importer.textureType = bumps ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !bumps && !name.Contains("opacity");
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.maxTextureSize = body ? 1024 : 512;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.anisoLevel = 2;
            if (name.Contains("diffuse") && importer.DoesSourceTextureHaveAlpha()) importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.4f;
            TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings("WebGL");
            (web.overridden, web.maxTextureSize, web.format, web.textureCompression) = (true, importer.maxTextureSize, TextureImporterFormat.Automatic, TextureImporterCompression.Compressed);
            importer.SetPlatformTextureSettings(web);
            importer.SaveAndReimport();
        }

        static void Body(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.importBlendShapes = importer.importCameras = importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; // only for their names, FitMaker makes ours
            importer.isReadable = true; // FitMaker reads it. This file itself is not in the game
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.maxBonesPerVertex = 4;
            importer.skinWeights = ModelImporterSkinWeights.Standard;
            importer.SaveAndReimport();
        }

        static readonly string[] Loops = { "idle", "walk", "run", "strafe", "driving", "arc" };
        static readonly string[] Once = { "slide", "dying", "turn", "jump" };

        static void Clip(string path, Avatar owner)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            string name = Path.GetFileNameWithoutExtension(path), low = name.ToLowerInvariant(), group = Path.GetFileName(Path.GetDirectoryName(path));
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = owner;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.importBlendShapes = importer.importCameras = importer.importLights = false;
            bool loops = Loops.Any(low.Contains) && !Once.Any(low.Contains);
            ModelImporterClipAnimation clip = importer.defaultClipAnimations.OrderByDescending(c => c.lastFrame - c.firstFrame).First();
            clip.name = $"{group} {name}";
            clip.loopTime = clip.loopPose = loops;
            // On the spot: where a player is comes from the game, never from the animation. A clip that really walks away must
            // NOT have its way baked into the pose: then it would slide forward and jump back every step. Left out of the pose,
            // and with Apply Root Motion off, Unity throws that movement away.
            bool travels = group is "Male" or "Female" or "Pistol" && (low.Contains("walk") || low.Contains("run") || low.Contains("strafe") || low == "pistol jump (2)") || low is "running slide" or "dying" or "walking to dying";
            (clip.lockRootRotation, clip.lockRootPositionXZ, clip.keepOriginalPositionXZ) = (true, !travels, !travels);
            clip.keepOriginalOrientation = true;
            // Jumps: the game lifts the player, so the clip must not do it as well.
            bool jump = low.Contains("jump"), feet = loops && low != "driving";
            (clip.lockRootHeightY, clip.heightFromFeet, clip.keepOriginalPositionY) = (!jump, feet, !feet);
            // Only the part in the air: the game jumps at once, without bending the knees first.
            if (jump && group == "Male") (clip.firstFrame, clip.lastFrame) = (22f, 39f);
            if (jump && group == "Female") (clip.firstFrame, clip.lastFrame) = (17f, 33f);
            importer.clipAnimations = new[] { clip };
            importer.SaveAndReimport();
        }

        /// <summary>The pictures of one material, as they were connected in the files from Mixamo.</summary>
        public static (Texture2D colour, Texture2D bumps, Texture2D holes, bool cut) PicturesOf(string body, string material)
        {
            string m = material.ToLowerInvariant();
            bool cut = m.Contains("hair") || m.Contains("lash");
            string start, holes = null;
            if (body == "Remy")
            {
                string part = m.StartsWith("shoes") ? "Shoes" : m.StartsWith("top") ? "Top" : m.StartsWith("bottom") ? "Bottom" : m.StartsWith("hair") ? "Hair" : "Body";
                start = $"Remy_{part}_";
                if (cut) holes = start + "Opacity";
            }
            else if (body == "Swat") start = m.Contains("head") ? "Soldier_head_" : "Soldier_Body_";
            else start = $"{body}_100{(m.EndsWith("body1") ? 2 : !cut || body is "Ch01" or "Ch06" or "Ch12" or "Ch16" ? 1 : body == "Ch08" ? 3 : 2)}_";
            Texture2D Get(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Pictures}{body}/{name}.png");
            Texture2D colour = Get(start + "Diffuse") ?? throw new FileNotFoundException($"{body} {material}");
            return (colour, cut ? null : Get(start + "Normal"), holes == null ? null : Get(holes), cut);
        }

        public static AnimationClip ClipAt(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        public static AnimationClip ClipOf(string group, string name) => ClipAt($"{Clips}{group}/{name}.fbx") ?? throw new FileNotFoundException($"{group}/{name}");
    }
}
