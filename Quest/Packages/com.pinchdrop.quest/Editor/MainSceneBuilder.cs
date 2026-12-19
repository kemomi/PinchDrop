using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PinchDrop.Choreography;
using PinchDrop.Core;
using PinchDrop.Rendering;
using PinchDrop.UI;
using PinchDrop.XR;

namespace PinchDrop.Editor
{
    /// <summary>
    /// Creates and wires the Main scene on the MacBook. This reduces Inspector drag-and-drop work;
    /// it still runs inside the Unity Editor, not in the offline Linux sandbox.
    /// </summary>
    public static class MainSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("PinchDrop/Create Main Scene")]
        public static void CreateMainScene()
        {
            EnsureSceneFolder();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var origin = new GameObject("XR Origin placeholder");
            var cameraGameObject = new GameObject("Main Camera");
            cameraGameObject.tag = "MainCamera";
            cameraGameObject.transform.SetParent(origin.transform, false);
            Camera camera = cameraGameObject.AddComponent<Camera>();
            cameraGameObject.AddComponent<AudioListener>();
            cameraGameObject.AddComponent<XrHeadDriver>();

            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var eventSystemObject = new GameObject("EventSystem");
                eventSystemObject.AddComponent<UnityEngine.EventSystems.EventSystem>();

            }

            var bootstrapGameObject = new GameObject("PinchDropBootstrap");
            var bootstrap = bootstrapGameObject.AddComponent<AppBootstrap>();
            var sceneController = bootstrapGameObject.AddComponent<SceneController>();
            var reveal = bootstrapGameObject.AddComponent<RevealController>();
            var menu = bootstrapGameObject.AddComponent<SceneMenuController>();
            var galleryImporter = bootstrapGameObject.AddComponent<GalleryPhotoImporter>();
            var props = bootstrapGameObject.AddComponent<PropModelManager>();
            var bridge = bootstrapGameObject.AddComponent<SplatRendererBridge>();
            var glow = bootstrapGameObject.AddComponent<GlowPointRenderer>();
            var splatBinding = bootstrapGameObject.AddComponent<SplatXRBindingAdapter>();
            bootstrapGameObject.AddComponent<TrackedImagePoller>();

            var previewObject = new GameObject("Gaussian Splat Preview");
            previewObject.transform.SetParent(bootstrapGameObject.transform, false);
            var preview = previewObject.AddComponent<DefaultSplatPreviewRenderer>();
            MeshFilter worldFilter = CreateFilterChild(previewObject.transform, "World Splat Preview Filter");
            MeshFilter propFilter = CreateFilterChild(previewObject.transform, "Prop Splat Preview Filter");
            MeshFilter glowFilter = CreateFilterChild(bootstrapGameObject.transform, "Glow Point Filter");

            var photoSurfaceObject = new GameObject("Photo Surface");
            photoSurfaceObject.transform.SetParent(bootstrapGameObject.transform, false);
            var photoSurface = photoSurfaceObject.AddComponent<PhotoSurfaceRenderer>();

            Wire(bootstrap, "xrOrigin", origin.transform);
            Wire(bootstrap, "xrCamera", camera);

            Wire(sceneController, "bootstrap", bootstrap);
            Wire(sceneController, "props", props);
            Wire(sceneController, "reveal", reveal);
            Wire(sceneController, "splatRenderer", bridge);
            Wire(sceneController, "photoSurface", photoSurface);
            Wire(galleryImporter, "sceneController", sceneController);

            Wire(reveal, "bootstrap", bootstrap);
            Wire(reveal, "sceneController", sceneController);
            Wire(reveal, "splatRenderer", bridge);

            Wire(bridge, "previewRenderer", preview);
            Wire(preview, "worldFilter", worldFilter);
            Wire(preview, "propFilter", propFilter);
            Wire(splatBinding, "bridge", bridge);
            Wire(menu, "splatRenderer", bridge);

            Wire(glow, "reveal", reveal);
            Wire(glow, "glowFilter", glowFilter);
            Wire(photoSurface, "revealController", reveal);

            Shader gaussianShader = Shader.Find("PinchDrop/GaussianSplatPreview");
            if (gaussianShader != null)
            {
                var gaussianMaterial = new Material(gaussianShader) { name = "PinchDrop Gaussian Splat Material" };
                Wire(preview, "pointMaterial", gaussianMaterial);
            }

            Shader photoShader = Shader.Find("PinchDrop/PhotoSurface");
            if (photoShader != null)
            {
                var photoMaterial = new Material(photoShader) { name = "PinchDrop Photo Surface Material" };
                Wire(photoSurface, "photoMaterial", photoMaterial);
            }

            CreateGlassMenu(menu, bootstrap, galleryImporter, camera);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.Refresh();
        }

        private static void EnsureSceneFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        private static MeshFilter CreateFilterChild(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(parent, false);
            return child.GetComponent<MeshFilter>();
        }

        private static void CreateGlassMenu(
            SceneMenuController menu,
            AppBootstrap bootstrap,
            GalleryPhotoImporter galleryImporter,
            Camera camera)
        {
            var canvasGameObject = new GameObject("PinchDrop Glass UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGameObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.sortingOrder = 10;

            var scaler = canvasGameObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            var canvasRect = canvasGameObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(640f, 480f);
            canvasRect.localScale = Vector3.one * 0.0012f;

            var menuAnchor = canvasGameObject.AddComponent<WorldSpaceMenuAnchor>();
            Wire(menuAnchor, "xrCamera", camera);

            var gazePointer = canvasGameObject.AddComponent<GazePointer>();
            Wire(gazePointer, "bootstrap", bootstrap);
            Wire(gazePointer, "gazeCamera", camera);
            Wire(gazePointer, "gallery", galleryImporter);

            var panelGameObject = new GameObject("Glass Menu Panel", typeof(RectTransform), typeof(Image));
            panelGameObject.transform.SetParent(canvasGameObject.transform, false);
            var panelRect = panelGameObject.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(440f, 400f);
            panelRect.anchoredPosition = Vector2.zero;

            panelGameObject.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.12f, 0.96f);
            Wire(gazePointer, "panel", panelRect);
            Wire(gazePointer, "rayMaterial", new Material(Shader.Find("Sprites/Default")));

            Dropdown dropdown = CreateControl<Dropdown>(panelGameObject.transform, "Scene Dropdown", new Vector2(0f, 36f), new Vector2(0f, -16f));
            Button previousButton = CreateButton(panelGameObject.transform, "Previous Scene Button", new Vector2(180f, 46f), new Vector2(-96f, -50f), "‹ 上一张");
            Button nextButton = CreateButton(panelGameObject.transform, "Next Scene Button", new Vector2(180f, 46f), new Vector2(96f, -50f), "下一张 ›");
            Text previousLabel = previousButton.GetComponentInChildren<Text>();
            Text nextLabel = nextButton.GetComponentInChildren<Text>();
            Slider zoomSlider = CreateControl<Slider>(panelGameObject.transform, "Zoom Slider", new Vector2(0f, 32f), new Vector2(0f, -112f));
            Text zoomLabel = CreateLabel(panelGameObject.transform, "Zoom Label", new Vector2(120f, 22f), new Vector2(0f, -16f), "缩放");
            zoomSlider.minValue = SplatRendererBridge.MinimumUserScale;
            zoomSlider.maxValue = SplatRendererBridge.MaximumUserScale;
            zoomSlider.value = 1f;

            Button galleryButton = CreateButton(
                panelGameObject.transform,
                "Choose Gallery Photo Button",
                new Vector2(360f, 72f),
                new Vector2(0f, -112f),
                "从图库选择照片");
            Wire(gazePointer, "choose", galleryButton);
            Text galleryLabel = galleryButton.GetComponentInChildren<Text>();
            Text statusLabel = CreateLabel(
                panelGameObject.transform,
                "Gallery Status Label",
                new Vector2(360f, 44f),
                new Vector2(0f, -272f),
                "选择一张照片开始");

            var labelGameObject = new GameObject("Language Label", typeof(RectTransform), typeof(Text));
            labelGameObject.transform.SetParent(panelGameObject.transform, false);
            RectTransform labelRect = labelGameObject.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.sizeDelta = new Vector2(0f, 32f);
            labelRect.anchoredPosition = new Vector2(0f, 12f);

            Text languageLabel = labelGameObject.GetComponent<Text>();
            languageLabel.text = "Language";
            languageLabel.color = Color.white;
            languageLabel.alignment = TextAnchor.MiddleCenter;
            languageLabel.font = DefaultFont();

            Wire(menu, "zoomOut", CreateButton(panelRect, "Zoom Out", new Vector2(110,52), new Vector2(-132,-202), "-"));
            Wire(menu, "zoomReset", CreateButton(panelRect, "Zoom Reset", new Vector2(130,52), new Vector2(0,-202), "100%"));
            Wire(menu, "zoomIn", CreateButton(panelRect, "Zoom In", new Vector2(110,52), new Vector2(132,-202), "+"));
            Wire(menu, "bootstrap", bootstrap);
            Wire(menu, "sceneController", bootstrap.GetComponent<SceneController>());
            Wire(menu, "galleryImporter", galleryImporter);
            Wire(menu, "sceneDropdown", dropdown);
            Wire(menu, "galleryButton", galleryButton);
            Wire(menu, "previousButton", previousButton);
            Wire(menu, "nextButton", nextButton);
            Wire(menu, "previousLabel", previousLabel);
            Wire(menu, "nextLabel", nextLabel);
            Wire(menu, "zoomSlider", zoomSlider);
            Wire(menu, "zoomLabel", zoomLabel);
            Wire(menu, "galleryLabel", galleryLabel);
            Wire(menu, "statusLabel", statusLabel);
            Wire(menu, "languageLabel", languageLabel);
        }

        private static T CreateControl<T>(Transform parent, string name, Vector2 size, Vector2 position) where T : Component
        {
            var control = new GameObject(name, typeof(RectTransform), typeof(T));
            control.transform.SetParent(parent, false);
            RectTransform rect = control.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return control.GetComponent<T>();
        }

        private static Button CreateButton(Transform parent, string name, Vector2 size, Vector2 position, string label)
        {
            Button button = CreateControl<Button>(parent, name, size, position);
            var buttonRect = (RectTransform)button.transform;
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 1f);
            buttonRect.anchoredPosition = position;
            var background = button.gameObject.AddComponent<Image>();
            background.color = new Color(0.12f, 0.18f, 0.24f, 0.88f);
            button.targetGraphic = background;
            var textObject = new GameObject("Button Text", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(button.transform, false);
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textObject.GetComponent<Text>();
            text.fontSize = size.y > 50 ? 25 : 18;
            text.text = label;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.font = DefaultFont();
            return button;
        }

        private static Text CreateLabel(Transform parent, string name, Vector2 size, Vector2 position, string label)
        {
            var labelObject = new GameObject(name, typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(parent, false);
            RectTransform rect = labelObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;

            Text text = labelObject.GetComponent<Text>();
            text.text = label;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.font = DefaultFont();
            return text;
        }

        private static Font DefaultFont()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static void Wire(Object target, string propertyName, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
                property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
