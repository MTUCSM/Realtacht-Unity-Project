#!/usr/bin/env bash
# Re-encodes the 360° videos to smaller files. File names are kept so the
# builds can match them.
#
#   web    2048x1024, ~3.6 Mbps two-pass  -> ~80 MB each   (default out: Builds/WebVideos)
#          GitHub Pages rejects files over 100 MB and doesn't serve Git LFS files.
#   quest  3840x1920, <=15 Mbps           -> <=345 MB each (default out: Builds/QuestVideos)
#          Keeps the Quest APK under GitHub's 2 GB release-file limit.
#
# Usage: Tools/encode_videos.sh web|quest [output-dir]
# Requires ffmpeg with libx264.
set -euo pipefail

cd "$(dirname "$0")/.."

PROFILE="${1:-}"
case "$PROFILE" in
    web)   OUT="${2:-Builds/WebVideos}" ;;
    quest) OUT="${2:-Builds/QuestVideos}" ;;
    *) echo "Usage: $0 web|quest [output-dir]" >&2; exit 1 ;;
esac
mkdir -p "$OUT"

encode_web() {
    local src="$1" dst="$2" passlog
    passlog="$(mktemp -d)/pass"
    local args=(-vf "scale=2048:1024:flags=lanczos" -an
        -c:v libx264 -preset slow -profile:v high -pix_fmt yuv420p
        -b:v 3600k -maxrate 5000k -bufsize 8000k -passlogfile "$passlog")
    ffmpeg -hide_banner -loglevel error -y -i "$src" "${args[@]}" -pass 1 -f mp4 /dev/null
    ffmpeg -hide_banner -loglevel error -y -i "$src" "${args[@]}" -pass 2 -movflags +faststart "$dst"
    rm -rf "$(dirname "$passlog")"
}

encode_quest() {
    local src="$1" dst="$2"
    ffmpeg -hide_banner -loglevel error -y -i "$src" -an \
        -c:v libx264 -preset medium -profile:v high -level:v 5.1 -pix_fmt yuv420p \
        -crf 20 -maxrate 15M -bufsize 30M -movflags +faststart "$dst"
}

for src in Assets/*_360_GreenScreen_No_Audio*.mp4; do
    (
        name="$(basename "$src")"
        echo "Encoding $name ($PROFILE) ..."
        "encode_$PROFILE" "$src" "$OUT/$name"
        echo "Done: $OUT/$name ($(du -h "$OUT/$name" | cut -f1))"
    ) &
done
wait
