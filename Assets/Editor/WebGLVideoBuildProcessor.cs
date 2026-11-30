using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

/// <summary>
/// For WebGL builds, replaces VideoClip references with streamed URLs.
///
/// WebGL can't play VideoClip assets, and including the 360° videos in the
/// build's data file would make it several gigabytes. So, during a WebGL build only:
///  1. each VideoPlayer's clip is removed from the built scene and a
///     WebGLVideoUrl component is added that points at the file by name;
///  2. after the build, the video files are copied into the build's
///     StreamingAssets folder.
/// The scene file on disk is not changed.
///
/// WebBuild sets the static options below for the GitHub Pages build.
/// </summary>
public class WebGLVideoBuildProcessor : IProcessSceneWithReport, IPostprocessBuildWithReport
{
    /// <summary>
    /// If set, videos are copied from this folder (matched by file name) instead of
    /// from Assets, e.g. the smaller re-encodes made by Tools/encode_web_videos.sh.
    /// </summary>
    public static string VideoSourceDirectory;

    /// <summary>
    /// If true, VR-only objects (Quest controller and hand models) are removed from
    /// the built scene so their large textures and meshes aren't included.
    /// </summary>
    public static bool StripVROnlyObjects;

    // Video files to copy, keyed by file name -> asset path.
    private static readonly Dictionary<string, string> s_Videos = new Dictionary<string, string>();

    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        // report is null when entering Play mode in the editor.
        if (report == null || report.summary.platform != BuildTarget.WebGL)
            return;

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var player in root.GetComponentsInChildren<VideoPlayer>(true))
            {
                if (player.source != VideoSource.VideoClip || player.clip == null)
                    continue;

                string assetPath = AssetDatabase.GetAssetPath(player.clip);
                string fileName = Path.GetFileName(assetPath);
                s_Videos[fileName] = assetPath;

                player.clip = null;
                player.source = VideoSource.Url;

                var urlComponent = player.GetComponent<WebGLVideoUrl>();
                if (urlComponent == null)
                    urlComponent = player.gameObject.AddComponent<WebGLVideoUrl>();
                urlComponent.fileName = fileName;

                Debug.Log($"[WebGL] {player.name}: streaming '{fileName}' from StreamingAssets");
            }
        }

        if (StripVROnlyObjects)
            StripVROnly(scene);
    }

    private static void StripVROnly(Scene scene)
    {
        var toRemove = new List<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var controller in root.GetComponentsInChildren<OVRControllerHelper>(true))
                toRemove.Add(controller.gameObject);
            foreach (var hand in root.GetComponentsInChildren<OVRHand>(true))
                toRemove.Add(hand.gameObject);
        }

        foreach (var go in toRemove)
        {
            if (go == null)
                continue;
            Debug.Log($"[WebGL] Stripping VR-only object '{go.name}'");

            // Unity won't destroy an object nested inside a prefab instance, so unpack it first.
            if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go))
            {
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(go),
                    PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            Object.DestroyImmediate(go);
        }
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.WebGL)
            return;

        string streamingAssets = Path.Combine(report.summary.outputPath, "StreamingAssets");
        Directory.CreateDirectory(streamingAssets);

        foreach (var video in s_Videos)
        {
            string source = video.Value;
            if (!string.IsNullOrEmpty(VideoSourceDirectory))
            {
                source = Path.Combine(VideoSourceDirectory, video.Key);
                if (!File.Exists(source))
                    throw new BuildFailedException($"Web video not found: {source}. Run Tools/encode_web_videos.sh first.");
            }

            string destination = Path.Combine(streamingAssets, video.Key);
            File.Copy(source, destination, true);
            Debug.Log($"[WebGL] Copied {source} -> {destination}");
        }

        s_Videos.Clear();
    }
}
