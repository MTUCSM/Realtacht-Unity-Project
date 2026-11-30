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
///         [-releaseVersion 1.2.0] [-androidVersionCode 42] [-customBuildPath out/RealtachtVR.apk]
/// The optional arguments set the app version and output file (used by the release workflow).
///
/// The 360° videos are streamed from StreamingAssets (see VideoStreamingBuildProcessor).
/// If Builds/QuestVideos exists (Tools/encode_videos.sh quest), those smaller
/// re-encodes are used; otherwise the original videos are.
/// </summary>
public static class QuestBuild
{
    public const string OutputPath = "Builds/Android/RealtachtVR.apk";
    private const string QuestVideosPath = "Builds/QuestVideos";

    [MenuItem("Build/Meta Quest (APK)")]
    public static void Build()
    {
        string outputPath = WebBuild.GetArg("-customBuildPath") ?? OutputPath;

        string version = WebBuild.GetArg("-releaseVersion");
        if (!string.IsNullOrEmpty(version))
            PlayerSettings.bundleVersion = version;

        if (int.TryParse(WebBuild.GetArg("-androidVersionCode"), out int code) && code > 0)
            PlayerSettings.Android.bundleVersionCode = code;

        EditorUserBuildSettings.buildAppBundle = false;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));

        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = outputPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        };

        BuildSummary summary;
        try
        {
            if (Directory.Exists(QuestVideosPath))
            {
                VideoStreamingBuildProcessor.VideoSourceDirectory = QuestVideosPath;
                Debug.Log($"Using re-encoded Quest videos from {QuestVideosPath}");
            }

            summary = BuildPipeline.BuildPlayer(options).summary;
        }
        finally
        {
            VideoStreamingBuildProcessor.VideoSourceDirectory = null;
            VideoStreamingBuildProcessor.CleanUpAndroidCopies();
        }

        if (summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Quest build failed: {summary.result}, {summary.totalErrors} errors");

        Debug.Log($"Quest build succeeded: {outputPath} ({new FileInfo(outputPath).Length / (1024 * 1024)} MB), " +
                  $"version {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode})");
        WebBuild.ReportSuccess();
    }
}
