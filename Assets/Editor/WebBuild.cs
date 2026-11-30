using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the WebGL version of the app.
///
/// From the editor: Build > WebGL, or Build > WebGL (GitHub Pages).
/// From the command line:
///   Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod WebBuild.Build
///   Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod WebBuild.BuildGitHubPages
/// A -customBuildPath argument (passed by GameCI in CI) overrides the output folder.
/// </summary>
public static class WebBuild
{
    private const string OutputPath = "Builds/WebGL";
    private const string GitHubPagesOutputPath = "Builds/GitHubPages";
    private const string WebVideosPath = "Builds/WebVideos";

    // GitHub Pages rejects files larger than this.
    private const long GitHubFileLimitBytes = 100L * 1024 * 1024;

    [MenuItem("Build/WebGL")]
    public static void Build()
    {
        RunBuild(GetArg("-customBuildPath") ?? OutputPath);
        ReportSuccess();
    }

    /// <summary>
    /// A smaller build that GitHub Pages can host:
    ///  - uses the re-encoded videos from Tools/encode_videos.sh web (each under 100 MB);
    ///  - turns on Decompression Fallback, because GitHub Pages can't be configured
    ///    to send the Content-Encoding header Unity's compressed files need;
    ///  - caps textures at 1024 px and strips the Quest controller and hand models.
    /// Project settings are restored afterwards.
    /// </summary>
    [MenuItem("Build/WebGL (GitHub Pages)")]
    public static void BuildGitHubPages()
    {
        string outputPath = GetArg("-customBuildPath") ?? GitHubPagesOutputPath;

        bool oldFallback = PlayerSettings.WebGL.decompressionFallback;
        var oldCompression = PlayerSettings.WebGL.compressionFormat;
        int oldMaxTextureSize = EditorUserBuildSettings.overrideMaxTextureSize;

        try
        {
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            EditorUserBuildSettings.overrideMaxTextureSize = 1024;
            VideoStreamingBuildProcessor.VideoSourceDirectory = WebVideosPath;
            VideoStreamingBuildProcessor.StripVROnlyObjects = true;

            RunBuild(outputPath);
        }
        finally
        {
            PlayerSettings.WebGL.decompressionFallback = oldFallback;
            PlayerSettings.WebGL.compressionFormat = oldCompression;
            EditorUserBuildSettings.overrideMaxTextureSize = oldMaxTextureSize;
            VideoStreamingBuildProcessor.VideoSourceDirectory = null;
            VideoStreamingBuildProcessor.StripVROnlyObjects = false;
        }

        // Stops GitHub Pages running the site through Jekyll.
        File.WriteAllText(Path.Combine(outputPath, ".nojekyll"), "");

        var tooBig = Directory.GetFiles(outputPath, "*", SearchOption.AllDirectories)
            .Where(f => new FileInfo(f).Length > GitHubFileLimitBytes)
            .ToArray();
        if (tooBig.Length > 0)
            throw new BuildFailedException("Files over GitHub's 100 MB limit: " + string.Join(", ", tooBig));

        if (!Directory.Exists(Path.Combine(outputPath, "StreamingAssets")) ||
            !Directory.GetFiles(Path.Combine(outputPath, "StreamingAssets"), "*.mp4").Any())
            throw new BuildFailedException("No videos were copied into the build's StreamingAssets folder.");

        ReportSuccess();
    }

    /// <summary>
    /// GameCI (CI builds) only treats a custom build method as successful if the log
    /// contains this exact text, which its own default build method prints.
    /// </summary>
    internal static void ReportSuccess()
    {
        Debug.Log("Build succeeded!");
    }

    private static void RunBuild(string outputPath)
    {
        var scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"WebGL build succeeded: {summary.outputPath} ({summary.totalSize / (1024 * 1024)} MB)");
        }
        else
        {
            // Throwing makes a batch-mode build exit with a non-zero code.
            throw new BuildFailedException($"WebGL build failed: {summary.result}, {summary.totalErrors} errors");
        }
    }

    internal static string GetArg(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length && !string.IsNullOrWhiteSpace(args[index + 1])
            ? args[index + 1]
            : null;
    }
}
