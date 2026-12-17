# PinchDrop Quest — Unity / C# OpenXR Port

[中文 README](README.zh-CN.md)

> Upstream: [xibihe/PinchDrop](https://github.com/xibihe/PinchDrop) (visionOS / Swift / Metal).
> This repository ports the interaction and scene-loading logic to Unity C# for Meta Quest 3 and other OpenXR headsets. It does **not** reuse the upstream Metal renderer.

## 1. Status and target devices

Primary target: **Meta Quest 3**.

Compatibility-first design:

| Priority | Device / runtime | Status in this port |
| --- | --- | --- |
| 1 | Quest 3, Quest 3S, Quest 2, Quest Pro | OpenXR + XR Hands joint polling; Meta passthrough camera bridge; image observation seam retained |
| 2 | PICO Android headsets | Same hand-tracking interface; PICO adapter skeleton |
| 3 | Other OpenXR Android / Android XR devices | Core state machine and scene loading run through stub fallback |
| 4 | PC OpenXR / SteamVR preview | Supported only as editor preview where OpenXR runtime exposes the input |

The MacBook builds the Android APK; the Quest headset runs the installed app. Rust/C++ was not used, per the selected Route A: Unity + C#.

## 2. What was ported

- Scene manifest and Android/Editor-compatible StreamingAssets async photo/model loading.
- Bilingual Chinese/English scene metadata.
- Upstream pinch → palm → open-hand reveal state machine.
- Photo color sampling, particle glow choreography, reveal placement matrix and damping growth curve.
- Legacy binary SPLAT reader plus common ASCII/binary Gaussian PLY reader with RDF-to-Unity coordinate conversion.
- Standard Gaussian PLY writer, SplatXR-compatible CSV writer and backend-neutral renderer bridge for an external Quest splat renderer.
- Prop points and autumn ginkgo leaf bed generation.
- XR adapter interfaces for hand tracking, reference-image tracking and passthrough; Meta XR Hands polling and camera bindings.
- Android VR manifest, hand-tracking permission and placeholder passthrough permission metadata.
- Editor-side pure-logic tests and an offline validation script.

## 3. Repository layout

```text
Assets/
  Plugins/Android/
    AndroidManifest.xml
    res/mipmap-*/    Square and circular Quest/Android launcher icons
  StreamingAssets/
    SceneAssets/     Scenes.json, photos, leaf data, fetched Gaussian binaries
    Phone/           Static phone photo gallery
Packages/
  manifest.json
  com.pinchdrop.quest/
    package.json      UPM package identity, version and XR dependencies
    Runtime/          Core, XR, vendor adapters, choreography, rendering and UI
    Editor/           Quest APK and main-scene build automation
    Shaders/          Glass UI, glow particle and photo-surface shaders
    Tests/            NUnit editor tests run from Unity Test Runner
ProjectSettings/    Unity 6000.0 project and build scene reference
Tools/
  add_scene.py       Pair a photo and Gaussian model for a new scene
  fetch_assets.sh    Download upstream large Gaussian binaries excluded from Git
  validate_project.py  Offline JSON/package/path/C# balance/config validation
```

## 4. Milestone map

| Milestone | Scope | Files |
| --- | --- | --- |
| M0 Foundation | Unity package manifest, runtime state, scene library, app bootstrap | `Core/AppBootstrap.cs`, `Core/SceneLibrary.cs`, `Packages/manifest.json` |
| M1 XR abstraction | Vendor-neutral interfaces and stub/Meta/PICO probe wiring | `XR/IHandTrackingAdapter.cs`, `XR/IImageTrackingAdapter.cs`, `XR/IPassthroughAdapter.cs`, `XR/PlatformProbe.cs` |
| M2 Choreography | Config thresholds, phone pose, photo sampler, pure controller, reveal curve and glow output | `Choreography/ChoreographyConfig.cs`, `Choreography/ChoreographyController.cs`, `Choreography/Reveal.cs`, `Choreography/PhotoColorSampler.cs` |
| M3 Scene and splat loading | Splat point model, scene loader, prop manager, leaf bed, PLY/CSV writers, renderer bridge, optional SplatXR binding adapter, splat preview mesh, glow point renderer and diagnostic photo-surface quad | `Rendering/GaussianSplatLoader.cs`, `Rendering/SplatPlyWriter.cs`, `Rendering/SplatCsvWriter.cs`, `Rendering/SplatRendererBridge.cs`, `Rendering/SplatXRBindingAdapter.cs`, `Rendering/SplatScene.cs`, `Rendering/LeafBed.cs`, `Rendering/DefaultSplatPreviewRenderer.cs`, `Rendering/GlowPointRenderer.cs`, `Rendering/PhotoSurfaceRenderer.cs` |
| M4 UI | Scene picker, placement height/depth controls, language label | `UI/SceneMenuController.cs`, `UI/LocalizedText.cs` |
| M5 Platform hooks | Meta XR Hands joint polling, image pose observation bridge, passthrough camera toggle; Android VR manifest | `PlatformAdapters/Meta/*`, `XR/AdapterBindings.cs`, `Plugins/Android/AndroidManifest.xml` |
| M6 Validation and packaging source | Offline validator, NUnit test assembly, asset fetch script, Quest APK Editor builder and device-test checklist in this README | `Tools/validate_project.py`, `Tools/fetch_assets.sh`, `Packages/com.pinchdrop.quest/Tests/*`, `Packages/com.pinchdrop.quest/Editor/QuestApkBuilder.cs` |

## 5. MacBook setup

### 5.1 Required Unity and Android tools

1. Install Unity Hub and **Unity 6000.0.x**.
2. Add the Android Build Support module, including Android SDK, NDK and OpenJDK components used by Unity.
3. Clone this repository on the MacBook.
4. Download the excluded Gaussian binaries:

```sh
cd PinchDropQuest
bash Tools/fetch_assets.sh
```

The Git repository excludes large `.splat` and `.sog` binaries; `fetch_assets.sh` keeps an existing local file and downloads any missing upstream asset.

### 5.2 Create the Main scene

Unity generates `Assets/Scenes/Main.unity` when saved; it is not committed as a hand-written text file.

1. Open the project in Unity 6000.0 and let package resolution finish.
2. Run the Editor menu **PinchDrop → Create Main Scene**. `Packages/com.pinchdrop.quest/Editor/MainSceneBuilder.cs` creates the Main Camera, bootstrap GameObject, controller/renderer components, preview MeshFilters, photo-surface material and Build Settings scene entry, then wires the serialized references.
3. Replace the `XR Origin placeholder` with the project's XR Origin/XR Rig prefab if you are using the XR Interaction Toolkit rig.
4. Add an AR Foundation `ARTrackedImageManager` and reference-image library only when a tracked image provider is available. Without that provider, `QuestImageTrackingAdapter` keeps the Manual camera-forward fallback pose so the pinch and reveal sequence can still run.
5. In **Project Settings → XR Plug-in Management → OpenXR**, enable the OpenXR loader and the Meta Quest feature group; enable Hand Tracking and Camera (Passthrough).
6. Verify **Build Profiles → Scenes** lists `Assets/Scenes/Main.unity`.
7. Optional: install SplatXR from its on-disk package, add separate world and prop SplatXR renderer GameObjects, and connect them to `SplatXRBindingAdapter`.

### 5.3 Liquid-glass UI for Quest 3

`Packages/com.pinchdrop.quest/Shaders/GlassUI.shader` implements a Quest-friendly translucent glass panel: a rounded-corner SDF mask, inner edge highlight, top sheen and adjustable tint. `MainSceneBuilder` creates the overlay canvas, glass panel, scene dropdown, height/depth sliders and language label, then wires them to `SceneMenuController`.

This port does **not** run a real-time background refraction or camera blur pass on Quest 3; those passes add render-texture and blur-compositing cost. The shader approximates the liquid-glass appearance with translucency, edge light and sheen. If a later build needs true refraction, add a dedicated background render-texture blur pass behind the canvas and keep it disabled by default. Hand or controller ray interaction with the panel still uses the XR Interaction Toolkit input setup; this shader changes the panel appearance only.

### 5.4 Scene selection, energy particles and free zoom

The headset dropdown has two paths to the same scene:

- **Direct selection:** choose a photo/scene in the menu; `SceneController` loads the world and prop splats and projects the scene immediately without requiring a pinch gesture.
- **Gesture reveal:** look at the phone photo, pinch, collect light particles in the palm, then open the hand to expand the Gaussian scene.

`GlowParticle.shader` renders additive radial halos with a bright core. `GlowPointRenderer` keeps a short line trail between each particle's previous and current frame position, and particle lift brightens the core toward white. The existing Bezier arc, ripple and palm-offset motion in `ChoreographyController` remain the particle movement source.

The zoom slider maps a 0.25×–3× scale through `SplatRendererBridge.SetUserScale`. The scale multiplies the reveal placement matrix for both the preview renderer and any bound external SplatXR renderer. Two-handed hand-pinch zoom can be added later through the hand adapter seam; the current Quest-safe control is the menu slider.

### 5.5 Quest feasibility and minimized operation flow

The offline sandbox can run static source validation only; it has no Unity Editor, Android SDK/NDK, C# compiler, ADB or Quest headset. The current feasibility check therefore covers code wiring, manifest/asset paths and pure logic, not an on-device build.

| Area | Current status | Required MacBook / Quest action |
| --- | --- | --- |
| Cold-start scene | `SceneController` auto-selects the first usable `.splat`/`.ply` scene. The Autumn `.sog` scene is skipped at startup because SOG decoding is still a decoder seam; this avoids an empty point cloud. | Verify the first loaded scene in the Test Runner and on the headset. |
| Scene switching | Previous/next buttons switch scenes with one tap; the dropdown remains a fallback control. | Add the XR Ray Interactor/rig in the Editor so hand or controller rays can press the buttons. |
| Direct projection | The loaded scene is shown immediately. `RevealController` no longer hides the world point cloud every frame while direct projection is enabled. | Confirm direct selection and gesture reveal do not fight over visibility on Quest 3. |
| Production Gaussian renderer | `DefaultSplatPreviewRenderer` is a diagnostic point cloud, not a depth-sorted Gaussian splat renderer. | Install SplatXR, add separate world and prop renderer GameObjects, and bind them to `SplatXRBindingAdapter`. |
| Phone image anchoring | The Manual camera-forward fallback keeps the pinch/reveal state machine running when no tracked-image provider is available. | Choose and wire a real image-tracking provider if physical phone anchoring is required; the current Meta OpenXR/AR Foundation combination still uses the fallback in this port. |
| SOG / SPZ decoding | Legacy 32-byte SPLAT and PLY parsing are implemented; SOG v2 and SPZ remain hooks. | Convert SOG to PLY/SPLAT offline or add a Unity-compatible decoder before relying on the Autumn scene. |
| Passthrough composition | `MetaPassthroughAdapter` switches the AR camera manager through reflection. | Enable the OpenXR Meta Camera (Passthrough) feature and place an AR Camera Manager on the Main Camera in the Editor scene. |
| Runtime assets | Large `.splat`, `.ply`, photo and leaf binaries are excluded from Git. | Run `bash Tools/fetch_assets.sh` on the MacBook before building the APK. |

Minimal headset flow after the Editor scene has been created:

1. Launch the app; the first usable scene appears without opening a menu dropdown.
2. Tap `‹ 上一张` / `下一张 ›` to switch scenes; drag the zoom slider between 0.25× and 3×.
3. The pinch gesture remains optional: look at the phone photo, pinch to collect light particles in the palm, then open the hand to expand the Gaussian scene.

Height and depth placement sliders are retained as optional advanced controls; they are not required for the basic Quest experience.

## 6. Build the Quest APK

1. Switch the active platform to **Android**.
2. Set target architecture to **ARM64**.
3. Select Quest-compatible OpenXR/XR Plug-in settings.
4. Either open **File → Build Profiles → Build**, or run the Editor menu **PinchDrop → Build Quest APK**. `Packages/com.pinchdrop.quest/Editor/QuestApkBuilder.cs` selects Android ARM64 and writes the APK to `Builds/Quest/PinchDropQuest.apk`.
5. Install from Unity or with ADB:

```sh
adb devices
adb install -r PinchDrop.apk
```

Enable Quest developer mode and connect the headset over USB or WiFi ADB before installation.

## 7. Device test checklist

Run these on Quest 3 after installation:

- Cold start loads the scene manifest and opens the first usable legacy SPLAT/PLY scene; the SOG scene remains pending decoder support.
- The XR Origin/rig and XR Ray Interactor can operate the previous/next buttons and zoom slider.
- Selecting a scene in the headset menu projects its Gaussian scene directly.
- Headset scene name and phone photo match for the selected scene.
- Hand tracking appears; thumb-index gap follows the pinch thresholds in `ChoreographyConfig`.
- Phone/reference pose replacement or tracking fallback loads without crashing.
- Photo particles move from the tracked photo to the palm with visible additive halos and short trails.
- Opening the hand starts the reveal placement and damping scale growth.
- Height, distance and zoom sliders move or scale the reveal scene.
- Language switch updates Chinese/English labels.
- Prop splats and autumn leaves are visible when the scene includes them.
- Reset returns the experience to Idle; a new open-to-pinch gesture starts the next experience.

## 8. Offline validation

This sandbox does not contain Unity Editor, Android SDK/NDK, C# compiler or ADB, so APK compilation and real-headset verification must be run on the MacBook. Before that, the source tree can be checked with:

```sh
python3 Tools/validate_project.py
```

The script validates:

- `Scenes.json` schema, unique IDs and referenced local photos.
- Supported model/prop extensions; missing binaries are warnings because they are fetched separately.
- C# file brace/parenthesis/bracket balance and `PinchDrop` namespace coverage.
- Unity package manifest and runtime asmdef JSON.
- Android XML manifest parse and launcher icon resource presence.
- `add_scene.py` Python syntax and compilation.

Run NUnit checks in Unity through **Window → General → Test Runner → EditMode**.

## 9. Known implementation seams

These areas are isolated interfaces or explicit TODOs for Unity Editor integration:

- **SOG v2 and SPZ decoding**: legacy 32-byte SPLAT and common Gaussian PLY parsing are implemented. SOG v2 stores quantized position, scale, quaternion and SH0 data inside WebP archive images, so a Unity/WebP decoder or an offline archive-to-PLY/SPLAT conversion step is still required; SPZ depends on the separate SPZ codec and likewise remains a decoder seam.
- **Final Gaussian renderer**: `DefaultSplatPreviewRenderer` draws a Unity point-cloud mesh for verification only. It does not perform depth-sorted alpha-blended Gaussian splatting. `SplatRendererBridge` keeps this preview as the fallback while exposing converted PLY paths, placement matrix and reveal progress to an installed external renderer.

### Recommended Quest splat renderer: SplatXR

| Option | Fit for this Quest 3 port | Key constraints |
| --- | --- | --- |
| [SplatXR](https://github.com/splatxr/splatxr) | Recommended: MIT Unity toolkit, Quest 3 fully supported in its project README, on-headset rendering and passthrough blending; its BaseRenderer consumes a CSV TextAsset after PLY-to-CSV conversion | Keep a visible scene around roughly 200k splats; install the package from its release/disk `package.json` rather than vendoring it here |
| Gracia 3DGS/4DGS SDK | Alternative only if native `.sog` decoding is required and the project can accept its URP pipeline | Unity 6+, URP 17+, Render Graph; Android ARM64 renders Vulkan only; loads local `.mint`, `.ply` and `.sog` |
| Aras UnityGaussianSplatting | Desktop/editor fallback candidate; not the primary Quest renderer | MIT, PLY/SPZ; supported desktop graphics APIs are D3D12/Vulkan/Metal/Linux Vulkan, while Android/Quest support remains untested in its package notes |

Runtime asset path: legacy 32-byte `.splat` files are parsed in `GaussianSplatLoader`; `SplatPlyWriter` exports standard Gaussian PLY for interchange, and `SplatCsvWriter` exports the SplatXR BaseRenderer CSV format through `SplatRendererBridge`. `.sog` and `.spz` still need a Unity-compatible decoder or an offline conversion step before SplatXR can load them.
- **Photo plane overlay**: `PhotoSurfaceRenderer` follows the tracked phone pose and receives peel phase, settle and visibility from the pure choreography. It is a diagnostic quad; the final implementation should use a Unity material/shader that displays the selected photo texture with the peel progress.
- **Reference-image tracking**: `TrackedImagePoller` reads an AR Foundation `ARTrackedImageManager` by reflection and forwards pose, physical width and reference name to `MetaImageTrackingAdapter`, which keeps the upstream confirmation delay and smoothing. When no tracked provider exists, `ManualForwardImageTrackingAdapter` keeps a phone pose in front of the Main Camera so the state machine can run.
- **Passthrough composition layers**: `MetaPassthroughAdapter` keeps the camera background transparent and toggles the AR camera manager; custom Meta composition-layer blending can be added through the same adapter seam.

Do not replace these adapter interfaces with vendor-specific code in the `Core` or `Choreography` namespaces.

## 10. Add a custom scene

From the repository root:

```sh
python3 Tools/add_scene.py "my-photo.jpg" "World.sog" --id my-trip --title "我的旅行" --title-en "My Trip"
```

The script writes under `Assets/StreamingAssets/SceneAssets` and `Assets/StreamingAssets/Phone`, matching Unity StreamingAssets loading. Use a unique scene ID and keep the phone image pixel-identical to the registered reference.

## 11. Licensing and assets

- Original code and documentation: PolyForm Noncommercial 1.0.0; see `LICENSE`.
- The four included photographic works, paired models and props are for noncommercial demonstration with PinchDrop; separate reuse or commercial use requires agreement with the upstream author.
- Third-party notices remain in `NOTICE` and `Assets/StreamingAssets/SceneAssets/SPZ-LICENSE.txt`.
- This port does not include Apple ML-SHARP code or pretrained weights.
