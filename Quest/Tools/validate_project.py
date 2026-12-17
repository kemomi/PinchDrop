#!/usr/bin/env python3
"""Offline static validation for the PinchDrop Unity/Quest port.

This script does not run Unity or compile C#; it checks manifest JSON, asset path references,
XML manifest, Python compilation and C# source balance/namespace coverage.
"""
from __future__ import annotations

import ast
import json
import py_compile
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ERRORS: list[str] = []
WARNINGS: list[str] = []

SUPPORTED_MODELS = {".sog", ".splat", ".ply", ".spz"}


def fail(message: str) -> None:
    ERRORS.append(message)


def warn(message: str) -> None:
    WARNINGS.append(message)


def strip_csharp(source: str) -> str:
    source = re.sub(r"//[^\n]*", "", source)
    source = re.sub(r"/\*.*?\*/", "", source, flags=re.S)
    source = re.sub(r'"(?:\\.|[^"\\])*"', '""', source)
    return source


def require_file(relative: str) -> Path:
    path = ROOT / relative
    if not path.is_file():
        fail(f"Missing required file: {relative}")
    return path


def check_scenes() -> None:
    manifest = require_file("Assets/StreamingAssets/SceneAssets/Scenes.json")
    scenes = json.loads(manifest.read_text(encoding="utf-8"))
    if not isinstance(scenes, list) or not scenes:
        fail("Scenes.json must contain a nonempty array.")
        return

    ids: set[str] = set()
    for entry in scenes:
        scene_id = entry.get("id", "<missing>")
        if scene_id in ids:
            fail(f"Duplicate scene ID: {scene_id}")
        ids.add(scene_id)

        for key in ("title", "photo", "model"):
            if not entry.get(key):
                fail(f"Scene {scene_id} is missing field: {key}")

    assets = ROOT / "Assets/StreamingAssets/SceneAssets"
    for entry in scenes:
        scene_id = entry["id"]
        photo = assets / entry["photo"]
        if not photo.is_file():
            warn(f"Scene photo not present locally; fetch_assets.sh downloads it: {photo.relative_to(ROOT)}")

        model_suffix = Path(entry["model"]).suffix.lower()
        if model_suffix not in SUPPORTED_MODELS:
            fail(f"Unsupported model format for {scene_id}: {model_suffix}")
        if not (assets / entry["model"]).is_file():
            warn(f"Model binary not present locally; fetch_assets.sh must download it: {entry['model']}")

        if entry.get("prop"):
            prop_suffix = Path(entry["prop"]).suffix.lower()
            if prop_suffix not in SUPPORTED_MODELS:
                fail(f"Unsupported prop format for {scene_id}: {prop_suffix}")
            if not (assets / entry["prop"]).is_file():
                warn(f"Prop binary not present locally; fetch_assets.sh must download it: {entry['prop']}")


def check_csharp() -> None:
    scripts = ROOT / "Packages/com.pinchdrop.quest/Runtime"
    csharp_files = sorted(scripts.rglob("*.cs"))
    if not csharp_files:
        fail("No C# scripts found under Packages/com.pinchdrop.quest/Runtime.")
        return

    for path in csharp_files:
        source = path.read_text(encoding="utf-8")
        stripped = strip_csharp(source)
        for open_ch, close_ch in (("{", "}"), ("(", ")"), ("[", "]")):
            if stripped.count(open_ch) != stripped.count(close_ch):
                fail(f"Unbalanced {open_ch}{close_ch} in {path.relative_to(ROOT)}")
        if "namespace PinchDrop." not in source:
            fail(f"Missing PinchDrop namespace in {path.relative_to(ROOT)}")


def check_project_config() -> None:
    manifest = require_file("Packages/manifest.json")
    json.loads(manifest.read_text(encoding="utf-8"))

    for asmdef_rel in (
        "Packages/com.pinchdrop.quest/Runtime/PinchDrop.Runtime.asmdef",
        "Packages/com.pinchdrop.quest/Editor/PinchDrop.Editor.asmdef",
        "Packages/com.pinchdrop.quest/Tests/PinchDrop.Tests.asmdef",
    ):
        json.loads(require_file(asmdef_rel).read_text(encoding="utf-8"))

    package_metadata = require_file("Packages/com.pinchdrop.quest/package.json")
    json.loads(package_metadata.read_text(encoding="utf-8"))

    headless_builder = require_file(
        "Packages/com.pinchdrop.quest/Editor/HeadlessBuilder.cs"
    ).read_text(encoding="utf-8")
    for token in (
        "FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android)",
        "com.unity.openxr.feature.metaquest",
        "com.unity.openxr.feature.input.handtrackingsubsystem",
        "DisabledOpenXrFeatureIds",
        "AndroidPreferredInstallLocation.ForceInternal",
    ):
        if token not in headless_builder:
            fail(f"Quest build configuration is missing required token: {token}")

    manifest_postprocessor = require_file(
        "Packages/com.pinchdrop.quest/Editor/QuestManifestPostprocessor.cs"
    ).read_text(encoding="utf-8")
    for token in (
        "@style/BaseUnityGameActivityTheme",
        "com.pinchdrop.quest.PinchDropGameActivity",
        "android.hardware.vr.headtracking",
        "com.oculus.permission.HAND_TRACKING",
        "horizonos.permission.HAND_TRACKING",
        "oculus.software.handtracking",
        "com.oculus.feature.PASSTHROUGH",
        "com.oculus.supportedDevices",
        "com.oculus.intent.category.VR",
    ):
        if token not in manifest_postprocessor:
            fail(f"Quest manifest postprocessor is missing required token: {token}")

    gallery_activity = require_file(
        "Assets/Plugins/Android/PinchDropGameActivity.java"
    ).read_text(encoding="utf-8")
    for token in ("ACTION_OPEN_DOCUMENT", "readGalleryImageBytes", "UnitySendMessage", "OnGalleryImagePickFailed"):
        if token not in gallery_activity:
            fail(f"Quest gallery activity is missing required token: {token}")

    require_file("Packages/com.pinchdrop.quest/Shaders/GaussianSplatPreview.shader")

    android = require_file("Assets/Plugins/Android/AndroidManifest.xml")
    ET.parse(android)

    # Launcher icons live outside Assets/Plugins/Android/res (Unity 6 rejects resources there);
    # they are assigned to the player through PlayerSettings by HeadlessBuilder.
    for density in (
        "mipmap-mdpi",
        "mipmap-hdpi",
        "mipmap-xhdpi",
        "mipmap-xxhdpi",
        "mipmap-xxxhdpi",
    ):
        for icon_name in ("ic_launcher.png", "ic_launcher_round.png"):
            require_file(f"Assets/Artwork/launcher/{density}/{icon_name}")
    require_file("Assets/Artwork/app-icon.png")

    tool = require_file("Tools/add_scene.py")
    ast.parse(tool.read_text(encoding="utf-8"))
    py_compile.compile(str(tool), doraise=True)

    icon_tool = require_file("Tools/make_launcher_icons.py")
    ast.parse(icon_tool.read_text(encoding="utf-8"))
    py_compile.compile(str(icon_tool), doraise=True)

    for required in (
        "Tools/fetch_assets.sh",
        "README.md",
        "AGENTS.md",
        "LICENSE",
        "NOTICE",
    ):
        require_file(required)


def main() -> int:
    check_scenes()
    check_csharp()
    check_project_config()

    for warning in WARNINGS:
        print(f"WARN: {warning}")
    if ERRORS:
        for error in ERRORS:
            print(f"FAIL: {error}")
        return 1

    print("PASS: Offline project validation completed.")
    print("Note: Unity Editor compilation, APK packaging and Quest 3 device tests run on the MacBook.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
