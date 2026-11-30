#!/usr/bin/env bash
# Re-encodes the 360° videos to a smaller size for the web build (GitHub Pages).
#
# GitHub Pages rejects files over 100 MB and doesn't serve Git LFS files, so
# each video is scaled to 2048x1024 and two-pass encoded at a fixed bitrate
# to land at roughly 80 MB. File names are kept so the build can match them.
#
# Usage: Tools/encode_web_videos.sh [output-dir]   (default: Builds/WebVideos)
# Requires ffmpeg with libx264.
set -euo pipefail

cd "$(dirname "$0")/.."
OUT="${1:-Builds/WebVideos}"
mkdir -p "$OUT"

WIDTH=2048
HEIGHT=1024
BITRATE=3600k   # ~81 MB for a 3-minute video
MAXRATE=5000k
BUFSIZE=8000k

encode() {
    local src="$1"
    local name
    name="$(basename "$src")"
    local dst="$OUT/$name"
    local passlog
    passlog="$(mktemp -d)/pass"

    echo "Encoding $name ..."
    local common=(-vf "scale=${WIDTH}:${HEIGHT}:flags=lanczos" -an
        -c:v libx264 -preset slow -profile:v high -pix_fmt yuv420p
        -b:v "$BITRATE" -maxrate "$MAXRATE" -bufsize "$BUFSIZE"
        -passlogfile "$passlog")

    ffmpeg -hide_banner -loglevel error -y -i "$src" "${common[@]}" -pass 1 -f mp4 /dev/null
    ffmpeg -hide_banner -loglevel error -y -i "$src" "${common[@]}" -pass 2 -movflags +faststart "$dst"
    rm -rf "$(dirname "$passlog")"
    echo "Done: $dst ($(du -h "$dst" | cut -f1))"
}

for src in Assets/*_360_GreenScreen_No_Audio*.mp4; do
    encode "$src" &
done
wait
