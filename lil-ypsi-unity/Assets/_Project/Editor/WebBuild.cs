using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>Menu: Lil Ypsi > Build Web Version. Makes the browser game in Builds/Web.</summary>
    public static class WebBuild
    {
        const string Folder = "Builds/Web";

        [MenuItem("Lil Ypsi/Build Web Version")]
        public static void Build()
        {
            PlayerSettings.WebGL.template = "PROJECT:LilYpsi"; // our own page, Assets/WebGLTemplates: the game fills the window
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Folder,
                target = BuildTarget.WebGL,
            };
            BuildSummary result = BuildPipeline.BuildPlayer(options).summary;
            string message = $"[WebBuild] {result.result}, {result.totalErrors} errors, " +
                             $"{result.totalSize / 1048576f:F1} MB, {result.totalTime.TotalMinutes:F1} min, in {Folder}";
            if (result.result != BuildResult.Succeeded) throw new Exception(message);
            Debug.Log(message);
        }
    }
}
