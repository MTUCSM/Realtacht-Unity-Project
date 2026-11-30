using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// Plays a VideoPlayer's video from StreamingAssets by URL instead of from an
/// imported VideoClip.
///
/// Web and Quest builds stream the 360° videos this way. WebGL can't play
/// VideoClips at all, and on Quest it lets the headset decode the original
/// .mp4 in hardware without Unity re-encoding it.
///
/// VideoStreamingBuildProcessor (Editor) adds this component to each
/// VideoPlayer at build time. You don't need to add it to the scene.
/// </summary>
[RequireComponent(typeof(VideoPlayer))]
public class StreamingVideoUrl : MonoBehaviour
{
    [Tooltip("File name of the video inside StreamingAssets.")]
    public string fileName;

    private void Awake()
    {
        if (string.IsNullOrEmpty(fileName))
            return;

        var player = GetComponent<VideoPlayer>();
        player.source = VideoSource.Url;
        player.url = Application.streamingAssetsPath + "/" + fileName;
    }
}
