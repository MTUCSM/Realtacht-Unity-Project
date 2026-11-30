# Réaltacht VR

A Unity project for watching live music performances in 360° video with ambisonic (spatial) audio. It has recordings from three Irish venues:

- **Siamsa Tíre**
- **Triskel**
- **Cornerhouse Bar**

The music is performed by the **Bruach Traditional Irish Music Ensemble** of **MTU Cork School of Music**.

The app runs on Meta Quest headsets. It also runs on Desktop and Web, using the mouse or touch.

**▶ [Try it in your browser](https://mtucsm.github.io/Realtacht-Unity-Project/)**

## Requirements

- **Unity 6000.6.11f1** (Unity 6.6)
- **Git LFS**: the 360° videos (`*.mp4`) are stored with Git LFS. Install Git LFS before cloning, or run `git lfs pull` after cloning.
- To build for Quest: Unity's Android Build Support module and a Meta Quest headset.

## Getting started

```sh
git lfs install
git clone <repo-url>
```

1. Open the project folder in Unity Hub with Unity 6000.6.11f1.
2. Open the main scene, `Assets/Scenes/SiamsaTire.unity`.
3. Press **Play**.

## Controls

### VR (Meta Quest)

- Look around by moving your head.
- Point the controller's laser at a button and pull the trigger to press it.
- Use the venue buttons to switch between Siamsa Tíre, Triskel and Cornerhouse Bar.

### Desktop and Web

When no headset is connected, `DesktopMouseSupport` turns on by itself. You don't need to add anything to the scene.

| Action | Input |
| --- | --- |
| Look around | Click and drag (on touch screens, drag with a finger) |
| Look around | Arrow keys |
| Zoom | Mouse scroll wheel |
| Press buttons | Click |

To change the settings, add the `DesktopMouseSupport` component to a GameObject in the scene. You can then change drag speed, drag direction and zoom limits in the Inspector. Turn on **Force Desktop Mode** to test the mouse controls while a headset is connected.

## Building

| Platform | Build target | Notes |
| --- | --- | --- |
| Meta Quest | Android | Turn on the Oculus XR loader under *Project Settings → XR Plug-in Management → Android*. Build with **Build → Meta Quest (APK)**. |
| Desktop | Windows / macOS / Linux | Uses the mouse controls when no headset is detected. |
| Web | WebGL | Uses the mouse or touch controls. Build with **Build → WebGL**. |

### Web builds

Web and Quest builds stream the 360° videos from `StreamingAssets` instead of building them in as Unity video clips. WebGL can't play video clips, and on Quest the headset plays the `.mp4` directly with hardware decoding. This happens automatically at build time and doesn't change the scene.

**Build → WebGL** writes a full-quality build to `Builds/WebGL`, with the original 4K videos (about 2.5 GB). Its files are gzip-compressed, so the server must send `Content-Encoding: gzip` for `.gz` files.

**Build → WebGL (GitHub Pages)** writes a smaller build to `Builds/GitHubPages` (about 265 MB) that GitHub Pages can host:

1. Run `Tools/encode_videos.sh web` (needs `ffmpeg`). It re-encodes the videos to 2048×1024 at about 80 MB each, into `Builds/WebVideos`. GitHub Pages rejects files over 100 MB and doesn't serve Git LFS files.
2. Run **Build → WebGL (GitHub Pages)**. This build:
   - uses the re-encoded videos;
   - turns on Decompression Fallback, so it works on any static host;
   - caps textures at 1024 px;
   - leaves out the Quest controller and hand models.

   Project settings are restored after the build.
3. Publish the contents of `Builds/GitHubPages` (including `.nojekyll`) to the branch GitHub Pages serves, for example `gh-pages`.

Command-line builds:

```sh
Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod WebBuild.Build
Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod WebBuild.BuildGitHubPages
Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod QuestBuild.Build
```

### Releases

Publishing a GitHub release runs `.github/workflows/release.yml`. It does these builds in parallel:

- **Meta Quest APK**, attached to the release as `RealtachtVR-Quest-<version>.apk`. The version comes from the release tag; a leading `v` is dropped. To keep the APK under GitHub's 2 GB limit for release files, CI re-encodes the videos at 4K, about 15 Mbps (`Tools/encode_videos.sh quest`).
- **Web build**, published to [GitHub Pages](https://mtucsm.github.io/Realtacht-Unity-Project/) and attached to the release as a zip.

You can also run the workflow from the **Actions** tab. A manual run publishes the web build and keeps the APK as a workflow artifact for 14 days.

The workflow uses [GameCI](https://game.ci) and needs three repository secrets for a Unity Personal licence:

| Secret | Value |
| --- | --- |
| `UNITY_LICENSE` | Contents of `Unity_lic.ulf`. Create it in Unity Hub under *Preferences → Licenses → Add → Get a free personal license*. On macOS it's saved to `/Library/Application Support/Unity/Unity_lic.ulf`. |
| `UNITY_EMAIL` | Unity account email |
| `UNITY_PASSWORD` | Unity account password |

The APK is signed with a debug key that changes on every CI run. When installing a new release over an old one, uninstall the old one first.

## Project layout

| Path | Contents |
| --- | --- |
| `Assets/Scenes/SiamsaTire.unity` | Main scene |
| `Assets/AudioHandler.cs` | Switches between venues: the skybox, the video and which audio track is muted |
| `Assets/DesktopMouseSupport.cs` | Mouse, keyboard and touch controls for Desktop and Web |
| `Assets/StreamingVideoUrl.cs`, `Assets/Editor/` | Build scripts: video streaming, web, GitHub Pages and Quest builds |
| `Tools/encode_videos.sh` | Re-encodes the videos to smaller sizes for the web and Quest builds |
| `.github/workflows/release.yml` | Builds the Quest APK and web version when a release is published |
| `Assets/FaceCamera.cs` | Turns quads to face the camera |
| `Assets/Ambisonic Tracks/` | Mastered ambisonic audio for each venue |
| `Assets/*_360_GreenScreen_No_Audio.mp4` | 360° video for each venue (Git LFS) |
| `Assets/ChromaKeyer0*.shader` | Chroma-key shaders for the green-screen footage |
| `Assets/Oculus/` | Meta / Oculus SDK (third party) |

## Licence

### Source code: GPL-3.0

The source code in this project is licensed under the **GNU General Public License v3.0**. See [`LICENSE`](LICENSE).

### Music: CC BY-NC-ND 4.0

The music and audio recordings are licensed under **[Creative Commons Attribution-NonCommercial-NoDerivatives 4.0 International](https://creativecommons.org/licenses/by-nc-nd/4.0/)** (CC BY-NC-ND 4.0). See [`LICENSE-MUSIC`](LICENSE-MUSIC). This covers the files in `Assets/Ambisonic Tracks/`.

**Music performed by the Bruach Traditional Irish Music Ensemble of MTU Cork School of Music.**

Under this licence you may share the recordings if you:

- **give credit** to the Bruach Traditional Irish Music Ensemble of MTU Cork School of Music,
- **don't use them commercially**, and
- **don't share modified versions**: no remixes, edits or derivative works.

The GPL does **not** cover the music.

### Third-party components

Third-party components keep their own licences, and the GPL does not cover them:

- **Meta / Oculus SDK** (`Assets/Oculus/`): Oculus SDK License
- **TextMesh Pro** and Unity packages: Unity Companion License
- **UnityChromakey** (`Assets/UnityChromakey-master/`): MIT License, © 2020 Oliver Davies
