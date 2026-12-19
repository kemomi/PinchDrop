#!/usr/bin/env bash
# Download upstream Gaussian binaries that are intentionally excluded from this Git repo.
# Run this on the MacBook (or any build machine) before opening the Unity project or building APK.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
fetch_verified() {
  local url="$1" dest="$2" digest="$3" tmp
  if [[ -s "$dest" ]] && echo "$digest  $dest" | shasum -a 256 -c -; then return; fi
  tmp="$(mktemp "$dest.XXXXXX")"
  curl --fail --location --retry 3 --output "$tmp" "$url"
  echo "$digest  $tmp" | shasum -a 256 -c -
  mv "$tmp" "$dest"
}
fetch_verified "https://huggingface.co/andraniksargsyan/migan/resolve/406830d0fa60666da0071c342ad2fbc8f30c5c64/migan.onnx" "$ROOT/Assets/StreamingAssets/migan.onnx" 593eba0b7e04730f1b61c0a3cbca68d97d8d6a7ff5c6a44a7b9d7fcd880fc5ae
fetch_verified "https://huggingface.co/onnx-community/depth-anything-v2-small/resolve/4472b7362082ad9968fee890ca0f1e5aca36b93d/onnx/model_quantized.onnx" "$ROOT/Assets/StreamingAssets/depth-v2.onnx" fcf51f1b230362b28690bb9d1809bf0431f29cad20534e3f589bd7285547f20d
fetch_verified "https://repo.maven.apache.org/maven2/com/microsoft/onnxruntime/onnxruntime-android/1.22.0/onnxruntime-android-1.22.0.aar" "$ROOT/Assets/Plugins/Android/onnxruntime-android-1.22.0.aar" 04a4617a9c797cf49225595e45b5546081cb34c86ac817581141577d3b7dbfe2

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
