# Agent development notes — PinchDrop Quest

## Scope

This is the Unity C# OpenXR port of upstream [xibihe/PinchDrop](https://github.com/xibihe/PinchDrop). Read the upstream Swift files before changing choreography, colors, timing or reveal placement. The Quest target is primary; keep other OpenXR devices supported through adapter interfaces.

## Code rules

1. `PinchDrop.Core` and `PinchDrop.Choreography` must depend only on the XR adapter interfaces, never directly on Meta/PICO classes.
2. Vendor-specific joint, image-tracking or passthrough code belongs under `Packages/com.pinchdrop.quest/Runtime/PlatformAdapters/<Vendor>/`.
3. Keep `Scenes.json` field names compatible with upstream; `add_scene.py` relies on them.
4. Large Gaussian binaries stay out of Git. `Tools/fetch_assets.sh` downloads them on the build machine.
5. Preserve `LICENSE`, `NOTICE` and `SPZ-LICENSE.txt`; do not remove third-party attribution.
6. Pure choreography should remain testable without a headset: inputs are hand sample, phone pose, head pose and seed points; outputs are glow records.

## Validation commands

Offline source check:

```sh
python3 Tools/validate_project.py
```

Editor tests: Unity **Window → General → Test Runner → EditMode**, using `Packages/com.pinchdrop.quest/Tests/PinchDrop.Tests.asmdef`.

APK build and Quest 3 device tests must run on the MacBook with Unity Android support; this sandbox has no Unity Editor, Android SDK/NDK, C# compiler or ADB.

## Integration TODOs

- `TrackedImagePoller` forwards AR Foundation tracked images to `MetaImageTrackingAdapter.Observe` by reflection; keep `ManualForwardImageTrackingAdapter` as the no-provider preview fallback. Add an `ARTrackedImageManager` and reference image library to the scene only when a tracked provider is available.
- Add custom Meta composition-layer blending to `MetaPassthroughAdapter` only if selective passthrough or layer ordering is required.
- Keep `DefaultSplatPreviewRenderer` as the diagnostic splat fallback through `SplatRendererBridge`; `GlowPointRenderer` previews the choreography glow points from `RevealController`; `PhotoSurfaceRenderer` follows the tracked photo pose with peel/settle/visibility parameters. Bind the selected production renderer (SplatXR recommended for Quest 3) to the bridge's PLY/CSV buffers and paths, placement matrix and reveal progress.
- `MetaHandTrackingAdapter` reads XR Hands joints, records the active hand side, computes palm center/normal, and debounces pinch/release with consecutive stable frames. `SetGestureSuppressed` is the seam for Meta system-gesture suppression; XR Hands itself does not expose the Meta system-menu gesture event, so a later OpenXR/Meta extension or platform callback should drive that flag. UI ray clicks still require the XR Interaction Toolkit hand/controller Ray Interactor wired in the Editor scene.
- Implement SOG v2 decoding in `GaussianSplatLoader`: the archive is a ZIP whose metadata references WebP-encoded quantized position, scale, quaternion and SH0 textures; either add a Unity/WebP image decoder or convert SOG to PLY/legacy SPLAT offline. SPZ still requires the separate SPZ codec. Legacy 32-byte SPLAT and common Gaussian PLY parsing are already implemented.

## Scene wiring reminder

The committed source does not contain a serialized Unity scene binary. On first open, run **PinchDrop → Create Main Scene**; `MainSceneBuilder` creates the camera, bootstrap components, preview filters, photo material and serialized reference wiring. Replace the placeholder origin with the XR Origin prefab and add an XR Ray Interactor so hand/controller rays can operate the previous/next buttons and zoom slider. Add an AR Foundation tracked-image manager and reference library only when a tracked provider is available; otherwise the Manual camera-forward fallback keeps the state machine running.
