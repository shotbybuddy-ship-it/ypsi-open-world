using System.IO;
using LilYpsi.Sound;
using UnityEditor;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Menu: Lil Ypsi > Set Up The Recorded Sounds. Gives every recording the settings that work in a browser and
    /// puts them in the list the game reads. Run it after adding or changing a file in Assets/Audio/Real.
    /// </summary>
    static class SoundSetup
    {
        const string From = "Assets/Audio/Real/", List = "Assets/_Project/Resources/RealSounds.asset";

        [MenuItem("Lil Ypsi/Set Up The Recorded Sounds")]
        public static void Run()
        {
            var sounds = ScriptableObject.CreateInstance<RealSounds>();
            (sounds.idle, sounds.rev, sounds.road, sounds.screech) = (Clip("EngineIdle"), Clip("EngineRev"), Clip("RoadNoise"), Clip("TyreScreech"));
            (sounds.wail, sounds.yelp, sounds.alarm) = (Clip("SirenWail"), Clip("SirenYelp"), Clip("HouseAlarm"));
            sounds.crashes = new[] { Clip("CrashHeavy"), Clip("CrashGlass") };
            MapFiles.Save(sounds, List);
            AssetDatabase.SaveAssets();
            Debug.Log("[Sound] Recorded sounds are ready");
        }

        // Whole in memory before the game starts, never streamed. Unpacked, so a loop has no gap at its end.
        static AudioClip Clip(string name)
        {
            string path = From + name + ".wav";
            AssetDatabase.ImportAsset(path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = false; // they are already, and Unity would change how loud they are
            importer.loadInBackground = false;
            var settings = new AudioImporterSampleSettings { loadType = AudioClipLoadType.DecompressOnLoad, compressionFormat = AudioCompressionFormat.PCM, sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate, preloadAudioData = true, quality = 1f };
            importer.defaultSampleSettings = settings;
            importer.SetOverrideSampleSettings("WebGL", settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path) ?? throw new FileNotFoundException(path);
        }
    }
}
