#!/usr/bin/env bash
# Download upstream Gaussian binaries that are intentionally excluded from this Git repo.
# Run this on the MacBook (or any build machine) before opening the Unity project or building APK.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DEST="$ROOT/Assets/StreamingAssets/SceneAssets"
PHONE_DEST="$ROOT/Assets/StreamingAssets/Phone"
BASE="https://raw.githubusercontent.com/xibihe/PinchDrop/main/Vision/App/SceneAssets"
PHONE_BASE="https://raw.githubusercontent.com/xibihe/PinchDrop/main/Phone"

mkdir -p \
  "$DEST/Gallery/02-waterfall" \
  "$DEST/Gallery/10-snow" \
  "$DEST/Gallery/11-lake" \
  "$PHONE_DEST"

fetch() {
  local remote="$1" local_path="$2"
  if [[ -s "$local_path" ]]; then
    echo "Keep existing: $local_path"
    return
  fi
  echo "Download: $remote"
  curl --fail --location --retry 3 --output "$local_path" "$BASE/$remote"
}

fetch_phone() {
  local file="$1"
  local local_path="$PHONE_DEST/$file"
  if [[ -s "$local_path" ]]; then
    echo "Keep existing: $local_path"
    return
  fi
  echo "Download phone photo: $file"
  curl --fail --location --retry 3 --output "$local_path" "$PHONE_BASE/$file"
}

fetch "Autumn.sog" "$DEST/Autumn.sog"
fetch "LeafSamples.json" "$DEST/LeafSamples.json"
fetch "Phone.jpg" "$DEST/Phone.jpg"
fetch "Gallery/02-waterfall/World.splat" "$DEST/Gallery/02-waterfall/World.splat"
fetch "Gallery/02-waterfall/Prop.splat" "$DEST/Gallery/02-waterfall/Prop.splat"
fetch "Gallery/02-waterfall/Photo.jpg" "$DEST/Gallery/02-waterfall/Photo.jpg"
fetch "Gallery/10-snow/World.splat" "$DEST/Gallery/10-snow/World.splat"
fetch "Gallery/10-snow/Prop.splat" "$DEST/Gallery/10-snow/Prop.splat"
fetch "Gallery/10-snow/Photo.jpg" "$DEST/Gallery/10-snow/Photo.jpg"
fetch "Gallery/11-lake/World.splat" "$DEST/Gallery/11-lake/World.splat"
fetch "Gallery/11-lake/Prop.splat" "$DEST/Gallery/11-lake/Prop.splat"
fetch "Gallery/11-lake/Photo.jpg" "$DEST/Gallery/11-lake/Photo.jpg"

fetch_phone "00-autumn.jpg"
fetch_phone "02-waterfall.jpg"
fetch_phone "10-snow.jpg"
fetch_phone "11-lake.jpg"

echo "Scene and phone assets ready under $DEST and $PHONE_DEST"
