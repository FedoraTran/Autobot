using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MechFront
{
    public static class WindowsBuild
    {
        [MenuItem("Mech Front/Build Windows x64")]
        public static void Build()
        {
            const string output = "Build/MechFront/MechFront.exe";
            string outputDirectory = Path.GetDirectoryName(output);
            Directory.CreateDirectory(outputDirectory);
            PlayerSettings.productName = "Mech Front";
            PlayerSettings.bundleVersion = "0.14.0";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            SetIcon();

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MechFront.unity" },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Build Windows: " + report.summary.result);
            File.Copy("PLAY.txt", Path.Combine(outputDirectory,"PLAY.txt"), true);
        }

        // Tools/make_icon.py draws one picture for every size that Windows asks for.
        private static void SetIcon()
        {
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, Array.ConvertAll(sizes, size =>
            {
                string path = $"Assets/Icon/{Math.Min(size, 256)}.png";
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                return icon ? icon : throw new FileNotFoundException("No icon", path);
            }), IconKind.Application);
        }
    }
}
