using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

/// <summary>
/// For WebGL and Android (Quest) builds, streams the 360° videos from
/// StreamingAssets instead of building them in as VideoClips.
///
///  - WebGL can't play VideoClips, and building them in would make the
///    download several gigabytes.
///  - On Quest, the headset plays the .mp4 directly with hardware decoding,
///    and Unity's slow Android re-encode is skipped.
///  - It also works where Unity can't import H.264 at all, such as the Linux
///    editor used in CI, because the video references are read from the scene
///    file rather than from imported clips.
///
/// During the build only:
///  1. each VideoPlayer's clip is removed from the built scene and a
///     StreamingVideoUrl component is added that points at the file by name;
///  2. the video files are copied into StreamingAssets: into the build output
///     for WebGL, or into Assets/StreamingAssets (removed again afterwards)
///     for Android, so they're packed into the APK.
/// The scene file on disk is not changed.
///
/// WebBuild and QuestBuild set the static options below.
/// </summary>
public class VideoStreamingBuildProcessor : IPreprocessBuildWithReport, IProcessSceneWithReport, IPostprocessBuildWithReport
{
    /// <summary>
    /// If set, videos are copied from this folder (matched by original file name)
    /// instead of from Assets, e.g. the smaller re-encodes made by Tools/encode_videos.sh.
    /// </summary>
    public static string VideoSourceDirectory;

    /// <summary>
    /// If true, VR-only objects (Quest controller and hand models) are removed from
    /// the built scene so their large textures and meshes aren't included.
    /// </summary>
    public static bool StripVROnlyObjects;

    private const string AndroidStreamingAssets = "Assets/StreamingAssets";

    private class VideoRef
    {
        public long ComponentFileId;
        public string GameObjectName;
        public string AssetPath;
        public string StreamingName;
    }

    // Videos referenced by the scenes being built, keyed by scene path.
    private static readonly Dictionary<string, List<VideoRef>> s_SceneVideos = new Dictionary<string, List<VideoRef>>();
    // Files copied into Assets/StreamingAssets for an Android build, to remove afterwards.
    private static readonly List<string> s_AndroidCopies = new List<string>();

    public int callbackOrder => 0;

    private static bool AppliesTo(BuildTarget target) =>
        target == BuildTarget.WebGL || target == BuildTarget.Android;

    public void OnPreprocessBuild(BuildReport report)
    {
        s_SceneVideos.Clear();
        if (!AppliesTo(report.summary.platform))
            return;

        foreach (var scene in EditorBuildSettings.scenes.Where(s => s.enabled))
            s_SceneVideos[scene.path] = FindVideos(scene.path);

        if (report.summary.platform == BuildTarget.Android)
        {
            CleanUpAndroidCopies();
            Directory.CreateDirectory(AndroidStreamingAssets);
            foreach (var video in AllVideos())
            {
                string destination = Path.Combine(AndroidStreamingAssets, video.StreamingName);
                CopyVideo(video, destination);
                s_AndroidCopies.Add(destination);
            }
        }
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        // report is null when entering Play mode in the editor.
        if (report == null || !AppliesTo(report.summary.platform))
            return;

        if (s_SceneVideos.TryGetValue(scene.path, out var videos) && videos.Count > 0)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var player in root.GetComponentsInChildren<VideoPlayer>(true))
                {
                    VideoRef video = Match(player, videos);
                    if (video == null)
                        continue;

                    player.clip = null;
                    player.source = VideoSource.Url;

                    var url = player.GetComponent<StreamingVideoUrl>();
                    if (url == null)
                        url = player.gameObject.AddComponent<StreamingVideoUrl>();
                    url.fileName = video.StreamingName;

                    Debug.Log($"[Video] {player.name}: streaming '{video.StreamingName}' from StreamingAssets");
                }
            }
        }

        if (StripVROnlyObjects)
            StripVROnly(scene);
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform == BuildTarget.WebGL)
        {
            string streamingAssets = Path.Combine(report.summary.outputPath, "StreamingAssets");
            Directory.CreateDirectory(streamingAssets);
            foreach (var video in AllVideos())
                CopyVideo(video, Path.Combine(streamingAssets, video.StreamingName));
        }

        CleanUpAndroidCopies();
        s_SceneVideos.Clear();
    }

    /// <summary>
    /// Removes videos copied into Assets/StreamingAssets for an Android build.
    /// QuestBuild also calls this, because OnPostprocessBuild doesn't run when a build fails.
    /// </summary>
    public static void CleanUpAndroidCopies()
    {
        foreach (var path in s_AndroidCopies)
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
        }
        s_AndroidCopies.Clear();
    }

    private static IEnumerable<VideoRef> AllVideos() =>
        s_SceneVideos.Values.SelectMany(v => v)
            .GroupBy(v => v.StreamingName)
            .Select(g => g.First());

    private static void CopyVideo(VideoRef video, string destination)
    {
        string source = video.AssetPath;
        if (!string.IsNullOrEmpty(VideoSourceDirectory))
        {
            source = Path.Combine(VideoSourceDirectory, Path.GetFileName(video.AssetPath));
            if (!File.Exists(source))
                throw new BuildFailedException($"Video not found: {source}. Run Tools/encode_videos.sh first.");
        }

        File.Copy(source, destination, true);
        Debug.Log($"[Video] Copied {source} -> {destination}");
    }

    private static VideoRef Match(VideoPlayer player, List<VideoRef> videos)
    {
        // Match by the component's file ID in the scene, falling back to the GameObject name.
        long fileId = (long)GlobalObjectId.GetGlobalObjectIdSlow(player).targetObjectId;
        return videos.FirstOrDefault(v => v.ComponentFileId == fileId)
            ?? videos.FirstOrDefault(v => v.GameObjectName == player.gameObject.name);
    }

    /// <summary>
    /// Reads VideoPlayer clip references straight from the scene file, so this works
    /// even when the clips themselves failed to import.
    /// </summary>
    private static List<VideoRef> FindVideos(string scenePath)
    {
        var result = new List<VideoRef>();
        string text = File.ReadAllText(scenePath);
        var blocks = Regex.Split(text, @"^--- !u!", RegexOptions.Multiline);

        var gameObjectNames = new Dictionary<long, string>();
        var players = new List<(long fileId, long gameObject, string guid)>();

        foreach (string block in blocks)
        {
            var header = Regex.Match(block, @"^(\d+) &(-?\d+)");
            if (!header.Success)
                continue;

            int classId = int.Parse(header.Groups[1].Value);
            long fileId = long.Parse(header.Groups[2].Value);

            if (classId == 1) // GameObject
            {
                var name = Regex.Match(block, @"^\s*m_Name: (.*)$", RegexOptions.Multiline);
                if (name.Success)
                    gameObjectNames[fileId] = name.Groups[1].Value.Trim();
            }
            else if (classId == 328) // VideoPlayer
            {
                var go = Regex.Match(block, @"m_GameObject: \{fileID: (-?\d+)\}");
                var clip = Regex.Match(block, @"m_VideoClip: \{fileID: \d+, guid: ([0-9a-f]{32})");
                if (go.Success && clip.Success)
                    players.Add((fileId, long.Parse(go.Groups[1].Value), clip.Groups[1].Value));
            }
        }

        foreach (var (fileId, gameObject, guid) in players)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
                continue; // Missing clip: leave this VideoPlayer as it is.

            result.Add(new VideoRef
            {
                ComponentFileId = fileId,
                GameObjectName = gameObjectNames.TryGetValue(gameObject, out var n) ? n : null,
                AssetPath = assetPath,
                StreamingName = SafeFileName(Path.GetFileName(assetPath)),
            });
        }

        return result;
    }

    // Avoids spaces and brackets, which need escaping in URLs (including Android jar: URLs).
    private static string SafeFileName(string name) =>
        Regex.Replace(Path.GetFileNameWithoutExtension(name), @"[^A-Za-z0-9_\-]+", "_").Trim('_')
        + Path.GetExtension(name).ToLowerInvariant();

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
            Debug.Log($"[Video] Stripping VR-only object '{go.name}'");

            // Unity won't destroy an object nested inside a prefab instance, so unpack it first.
            if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go))
            {
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(go),
                    PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            Object.DestroyImmediate(go);
        }
    }
}
