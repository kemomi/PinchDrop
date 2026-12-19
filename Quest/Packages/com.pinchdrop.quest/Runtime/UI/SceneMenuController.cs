using System.Collections.Generic;
using PinchDrop.Core;
using PinchDrop.Rendering;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using PinchDrop.XR;

namespace PinchDrop.UI
{
    /// <summary>
    /// Minimal in-headset scene menu: auto-loads the first usable scene, previous/next scene
    /// buttons, zoom slider and optional advanced placement sliders. Bind buttons/sliders in the
    /// Unity scene through <c>MainSceneBuilder</c>.
    /// </summary>
    public class SceneMenuController : MonoBehaviour
    {
        [SerializeField] private AppBootstrap bootstrap;
        [SerializeField] private SceneController sceneController;
        [SerializeField] private SplatRendererBridge splatRenderer;
        [SerializeField] private GalleryPhotoImporter galleryImporter;
        [SerializeField] private Dropdown sceneDropdown;
        [SerializeField] private Button galleryButton;
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Text previousLabel;
        [SerializeField] private Text nextLabel;
        [SerializeField] private Slider heightSlider;
        [SerializeField] private Slider depthSlider;
        [SerializeField] private Slider zoomSlider;
        [SerializeField] private Text zoomLabel;
        [SerializeField] private Text galleryLabel;
        [SerializeField] private Text statusLabel;
        [SerializeField] private Text languageLabel;
        [SerializeField] private List<LocalizedText> localizedTexts = new List<LocalizedText>();

        private AppLanguage _language = AppLanguage.Chinese;
        private bool _suppressSelection;
        [SerializeField] Button zoomOut, zoomReset, zoomIn;
        int sampleIndex = -1;
        Text percent;
        private readonly GripZoomGesture _gripZoom = new GripZoomGesture();
        private XRNode _zoomHand = XRNode.RightHand;
        private bool _rightGripDown, _leftGripDown;
        private SplatScene _zoomScene;

        public float CurrentZoom => splatRenderer ? splatRenderer.UserScale : 1f;
        public void Zoom(float scale)
        {
            if (splatRenderer == null) return;
            scale = Mathf.Clamp(scale, GripZoomGesture.MinimumScale, GripZoomGesture.MaximumScale);
            if (Mathf.Abs(splatRenderer.UserScale - scale) < .0005f) return;
            splatRenderer.SetUserScale(scale);
            if (zoomSlider != null) zoomSlider.SetValueWithoutNotify(scale);
            if (percent != null)
            {
                string value = Mathf.RoundToInt(scale * 100f) + "%";
                if (percent.text != value) percent.text = value;
            }
        }

        private void LateUpdate()
        {
            Camera camera = bootstrap != null ? bootstrap.CameraReference : null;
            var scene = sceneController != null ? sceneController.ActiveScene : null;
            bool right = ReadController(XRNode.RightHand, _rightGripDown, out Vector3 rightPosition, out bool rightTracked);
            bool left = ReadController(XRNode.LeftHand, _leftGripDown, out Vector3 leftPosition, out bool leftTracked);
            // Preserve the held state across temporary loss so reacquiring tracking is not a new press.
            bool rightPressed = rightTracked && right && !_rightGripDown;
            bool leftPressed = leftTracked && left && !_leftGripDown;
            if (rightTracked) _rightGripDown = right;
            if (leftTracked) _leftGripDown = left;

            if (!Application.isFocused || scene == null || scene != _zoomScene ||
                (galleryImporter != null && galleryImporter.Busy) || camera == null || splatRenderer == null)
            {
                _zoomScene = scene;
                _gripZoom.End();
                return;
            }

            Transform head = camera.transform;
            if (_gripZoom.Active)
            {
                bool isRight = _zoomHand == XRNode.RightHand;
                if (!(isRight ? right && rightTracked : left && leftTracked))
                {
                    _gripZoom.End();
                    Debug.Log($"[PinchDrop] Grip zoom end {_zoomHand} {splatRenderer.UserScale:F2}");
                    return;
                }

                Vector3 offset = HandOffset(head, isRight ? rightPosition : leftPosition);
                if (_gripZoom.TryScale(offset, out float scale))
                    Zoom(scale);
                return;
            }

            if (!rightPressed && !leftPressed)
            {
                float y = rightTracked ? StickY(XRNode.RightHand) : 0;
                if (leftTracked && Mathf.Abs(y)<0.25f) y = StickY(XRNode.LeftHand);
                if (Mathf.Abs(y)>0.25f)
                    Zoom(splatRenderer.UserScale*Mathf.Exp(y*Mathf.Min(Time.unscaledDeltaTime,0.05f)));
                return;
            }
            _zoomHand = rightPressed ? XRNode.RightHand : XRNode.LeftHand;
            Vector3 start = HandOffset(head, rightPressed ? rightPosition : leftPosition);
            if (_gripZoom.Begin(start, head.forward, splatRenderer.UserScale))
                Debug.Log($"[PinchDrop] Grip zoom start {_zoomHand} {splatRenderer.UserScale:F2}");
        }

        static float StickY(XRNode node) =>
            InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 axis)
                ? axis.y : 0f;

        private static Vector3 HandOffset(Transform head, Vector3 trackingSpacePosition)
        {
            Vector3 handWorld = head.parent != null ? head.parent.TransformPoint(trackingSpacePosition) : trackingSpacePosition;
            return handWorld - head.position;
        }

        private static bool ReadController(XRNode node, bool wasHeld, out Vector3 position, out bool tracked)
        {
            position = default;
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            tracked = device.isValid && (device.characteristics & InputDeviceCharacteristics.Controller) != 0 &&
                (!device.TryGetFeatureValue(CommonUsages.isTracked, out bool isTracked) || isTracked) &&
                device.TryGetFeatureValue(CommonUsages.devicePosition, out position);
            if (!tracked) return false;

            bool pressed = device.TryGetFeatureValue(CommonUsages.gripButton, out bool gripButton) && gripButton;
            return pressed || (device.TryGetFeatureValue(CommonUsages.grip, out float grip) &&
                grip >= (wasHeld ? .55f : .70f));
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) return;
            _gripZoom.End();
            _rightGripDown = _leftGripDown = true;
        }

        [UnityEngine.Scripting.Preserve]
        public void PhotoShortcut(string key)
        {
            switch (key)
            {
                case "next": nextButton?.onClick.Invoke(); break;
                case "previous": previousButton?.onClick.Invoke(); break;
                case "plus": Zoom((splatRenderer?.UserScale ?? 1f) * 1.2f); break;
                case "minus": Zoom((splatRenderer?.UserScale ?? 1f) / 1.2f); break;
                case "reset": Zoom(1f); break;
            }
            Debug.Log($"[PinchDrop] Shortcut {key} scale={splatRenderer?.UserScale:F2}");
        }

        private void Awake()
        {
            bootstrap = bootstrap ?? GetComponent<AppBootstrap>();
            sceneController = sceneController ?? GetComponent<SceneController>();
            splatRenderer = splatRenderer ?? GetComponent<SplatRendererBridge>();
            galleryImporter = galleryImporter ?? GetComponent<GalleryPhotoImporter>();
            bootstrap.LibraryReady += InitializeMenu;
            percent = zoomReset != null ? zoomReset.GetComponentInChildren<Text>() : null;
            zoomOut?.onClick.AddListener(() => PhotoShortcut("minus"));
            zoomIn?.onClick.AddListener(() => PhotoShortcut("plus"));
            zoomReset?.onClick.AddListener(() => PhotoShortcut("reset"));

            if (galleryButton != null)
                galleryButton.onClick.AddListener(OpenGallery);
            if (previousButton != null)
                previousButton.onClick.AddListener(SelectPreviousScene);
            if (nextButton != null)
                nextButton.onClick.AddListener(SelectNextScene);
            if (heightSlider != null)
                heightSlider.onValueChanged.AddListener(OnHeightChanged);
            if (depthSlider != null)
                depthSlider.onValueChanged.AddListener(OnDepthChanged);
            if (zoomSlider != null)
                zoomSlider.onValueChanged.AddListener(OnZoomChanged);
            if (galleryImporter != null)
                galleryImporter.StatusChanged += OnGalleryStatusChanged;
#if UNITY_ANDROID && !UNITY_EDITOR
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Noto Sans CJK SC", "NotoSansCJK-Regular", "Arial" }, 22);
            if (font != null && font.HasCharacter('图'))
            {
                foreach (var label in galleryButton.GetComponentInParent<Canvas>().GetComponentsInChildren<Text>())
                    label.font = font;
            }
            else _language = AppLanguage.English;
#endif
            RefreshLabels();
        }

        private void OnDestroy()
        {
            if (bootstrap != null)
                bootstrap.LibraryReady -= InitializeMenu;
            if (sceneDropdown != null)
                sceneDropdown.onValueChanged.RemoveListener(OnScenePicked);
            if (galleryButton != null)
                galleryButton.onClick.RemoveListener(OpenGallery);
            if (previousButton != null)
                previousButton.onClick.RemoveListener(SelectPreviousScene);
            if (nextButton != null)
                nextButton.onClick.RemoveListener(SelectNextScene);
            if (heightSlider != null)
                heightSlider.onValueChanged.RemoveListener(OnHeightChanged);
            if (depthSlider != null)
                depthSlider.onValueChanged.RemoveListener(OnDepthChanged);
            if (zoomSlider != null)
                zoomSlider.onValueChanged.RemoveListener(OnZoomChanged);
            if (galleryImporter != null)
                galleryImporter.StatusChanged -= OnGalleryStatusChanged;
        }

        private void InitializeMenu()
        {
            if (bootstrap?.Library == null || sceneDropdown == null)
                return;

            _suppressSelection = true;
            sceneDropdown.ClearOptions();
            var options = new List<Dropdown.OptionData>();
            foreach (var scene in bootstrap.Library.Scenes)
                options.Add(new Dropdown.OptionData(scene.DisplayTitle(_language)));
            sceneDropdown.AddOptions(options);

            int activeIndex = FindActiveIndex();
            if (activeIndex >= 0)
                sceneDropdown.value = activeIndex;
            sceneDropdown.onValueChanged.AddListener(OnScenePicked);
            _suppressSelection = false;
        }

        private int FindActiveIndex()
        {
            SceneEntry active = sceneController?.SelectedEntry;
            if (active == null) return sceneDropdown != null ? sceneDropdown.value : 0;

            for (int index = 0; index < bootstrap.Library.Scenes.Count; index++)
            {
                if (bootstrap.Library.Scenes[index].id == active.id)
                    return index;
            }
            return 0;
        }

        private void OnScenePicked(int index)
        {
            if (_suppressSelection) return;
            if (index < 0 || index >= bootstrap.Library.Scenes.Count) return;
            SelectIndex(index);
        }

        private void SelectPreviousScene() => Step(-1);
        private void SelectNextScene() => Step(1);

        private void Step(int delta)
        {
            int count = bootstrap.Library.Scenes.Count;
            if (count == 0) return;
            int start = sampleIndex < 0 ? (delta > 0 ? -1 : 0) : sampleIndex;
            SelectIndex((start+delta+count)%count);
        }

        private void SelectIndex(int index)
        {
            if (galleryImporter.Busy) return;
            var entry = bootstrap.Library.Scenes[index];
            sampleIndex = index;
            sceneDropdown.SetValueWithoutNotify(index);
            Debug.Log("[PinchDrop] Sample " + entry.id);
            galleryImporter.LoadSample(bootstrap.Library.PhotoPath(entry),entry);
        }

        private void OnHeightChanged(float cm)
        {
            if (sceneController?.ActiveScene != null) sceneController.ActiveScene.HeightCm = cm;
        }

        private void OnDepthChanged(float cm)
        {
            if (sceneController?.ActiveScene != null) sceneController.ActiveScene.DepthCm = cm;
        }

        private void OnZoomChanged(float scale)
        {
            Zoom(scale);
        }

        private void OpenGallery()
        {
            galleryImporter?.OpenGallery();
        }

        private void OnGalleryStatusChanged(GalleryImportState state, string detail)
        {
            previousButton.interactable = nextButton.interactable = galleryButton.interactable = !galleryImporter.Busy;
            if (statusLabel == null)
                return;

            statusLabel.text = state switch
            {
                GalleryImportState.OpeningPicker => _language.Text("正在打开图库…", "Opening gallery…"),
                GalleryImportState.LoadingImage => _language.Text("正在读取照片…", "Loading photo…"),
                GalleryImportState.BuildingProjection => _language.Text("AI 深度估计 · 生成三维高斯…", "AI depth · Building 3D Gaussians…"),
                GalleryImportState.Inpainting => _language.Text("AI 正在补全遮挡背景…","AI background completion…"),
                GalleryImportState.Ready => _language.Text($"已生成 {detail} 个高斯点", $"Generated {detail} splats"),
                GalleryImportState.Cancelled => _language.Text("已取消", "Cancelled"),
                GalleryImportState.Failed => _language.Text("照片读取或 AI 深度估计失败", "Import failed; choose another photo"),
                _ => _language.Text("选择一张照片开始", "Choose a photo to begin")
            };
        }

        public void ToggleLanguage()
        {
            _language = _language == AppLanguage.Chinese ? AppLanguage.English : AppLanguage.Chinese;
            RefreshLabels();
            foreach (var label in localizedTexts)
            {
                if (label != null)
                    label.SetLanguage(_language);
            }
        }

        private void RefreshLabels()
        {
            if (previousLabel != null)
                previousLabel.text = _language.Text("‹ 上一张", "‹ Previous");
            if (nextLabel != null)
                nextLabel.text = _language.Text("下一张 ›", "Next ›");
            if (zoomLabel != null)
                zoomLabel.text = _language.Text("示例场景", "Samples");
            if (galleryLabel != null)
                galleryLabel.text = _language.Text("从图库选择照片", "Choose Photo");
            if (languageLabel != null)
                languageLabel.text = _language.Text("A/X 菜单 · 按住握把键前推放大、后拉缩小", "A/X menu · Hold grip, push or pull to zoom");
            OnGalleryStatusChanged(
                galleryImporter != null ? galleryImporter.State : GalleryImportState.Idle,
                null);
        }
    }
}
