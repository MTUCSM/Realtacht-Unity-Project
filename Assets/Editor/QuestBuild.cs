using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the Meta Quest APK to Builds/Android/RealtachtVR.apk.
///
/// From the editor: Build > Meta Quest (APK).
/// From the command line:
///   Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod QuestBuild.Build
///         [-releaseVersion 1.2.0] [-androidVersionCode 42]
/// The optional arguments set the app version (used by the release workflow).
/// </summary>
public static class QuestBuild
{
    public const string OutputPath = "Builds/Android/RealtachtVR.apk";

    [MenuItem("Build/Meta Quest (APK)")]
    public static void Build()
    {
        string version = GetArg("-releaseVersion");
        if (!string.IsNullOrEmpty(version))
            PlayerSettings.bundleVersion = version;

        string versionCode = GetArg("-androidVersionCode");
        if (int.TryParse(versionCode, out int code))
            PlayerSettings.Android.bundleVersionCode = code;

        EditorUserBuildSettings.buildAppBundle = false;
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = OutputPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        };

        BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
        if (summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Quest build failed: {summary.result}, {summary.totalErrors} errors");

        Debug.Log($"Quest build succeeded: {OutputPath} ({new FileInfo(OutputPath).Length / (1024 * 1024)} MB), " +
                  $"version {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode})");
    }

    private static string GetArg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
