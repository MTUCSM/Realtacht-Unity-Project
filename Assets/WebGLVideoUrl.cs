using System;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// WebGL can't play VideoClip assets, so for WebGL builds the video files are
/// copied next to the build in StreamingAssets and streamed by URL instead.
///
/// This component is added to each VideoPlayer automatically at build time by
/// WebGLVideoBuildProcessor (Editor). You don't need to add it to the scene.
/// </summary>
[RequireComponent(typeof(VideoPlayer))]
public class WebGLVideoUrl : MonoBehaviour
{
    [Tooltip("File name of the video inside StreamingAssets.")]
    public string fileName;

    private void Awake()
    {
        if (string.IsNullOrEmpty(fileName))
            return;

        var player = GetComponent<VideoPlayer>();
        player.source = VideoSource.Url;
        player.url = Application.streamingAssetsPath + "/" + Uri.EscapeDataString(fileName);
    }
}
