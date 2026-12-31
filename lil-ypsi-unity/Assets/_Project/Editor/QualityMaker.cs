using System;
using System.Linq;
using LilYpsi.Core;
using UnityEditor;
using UnityEngine;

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

        [MenuItem("Lil Ypsi/Set Up The Graphics Presets")]
        public static void Build()
        {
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
            values.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(file);
            return file;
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
            level.FindPropertyRelative("excludedTargetPlatforms").ClearArray();
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
