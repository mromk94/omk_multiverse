using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace OMK.EditorTools
{
    /// <summary>
    /// Batch-mode Android build entry point.
    ///
    /// Command line / CI:
    ///   Unity -batchmode -projectPath &lt;repo&gt; -buildTarget Android
    ///         -executeMethod OMK.EditorTools.AndroidBuild.BuildApk
    ///         -buildOutput Builds/Android/OMK-Multiverse.apk -quit
    ///
    /// Scenes come from EditorBuildSettings (Bootstrap.unity only in
    /// Alpha 0.1). Player settings — ARM64, portrait, IL2CPP,
    /// com.omk.multiverse, min SDK 26 — live in ProjectSettings.asset and
    /// are intentionally not overridden here so the editor build and the
    /// batch build are identical.
    /// </summary>
    public static class AndroidBuild
    {
        const string DefaultOutputPath = "Builds/Android/OMK-Multiverse.apk";

        [MenuItem("OMK/Build/Android APK")]
        public static void BuildApk()
        {
            var options = new BuildPlayerOptions
            {
                scenes = EnabledScenePaths(),
                locationPathName = ReadOutputArg() ?? DefaultOutputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("Android build failed: " + report.summary.result);
        }

        static string[] EnabledScenePaths()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            var enabled = new List<string>(scenes.Length);
            foreach (EditorBuildSettingsScene scene in scenes)
            {
                if (scene.enabled)
                    enabled.Add(scene.path);
            }
            if (enabled.Count == 0)
                throw new InvalidOperationException("No scenes enabled in EditorBuildSettings");
            return enabled.ToArray();
        }

        static string ReadOutputArg()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-buildOutput")
                    return args[i + 1];
            }
            return null;
        }
    }
}
