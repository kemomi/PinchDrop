using System.Collections.Generic;
using PinchDrop.Core;
using PinchDrop.Rendering;
using UnityEngine;
using UnityEngine.UI;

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

        private void Awake()
        {
            bootstrap = bootstrap ?? GetComponent<AppBootstrap>();
            sceneController = sceneController ?? GetComponent<SceneController>();
            splatRenderer = splatRenderer ?? GetComponent<SplatRendererBridge>();
            galleryImporter = galleryImporter ?? GetComponent<GalleryPhotoImporter>();
            bootstrap.LibraryReady += InitializeMenu;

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
            bootstrap.Library.Select(bootstrap.Library.Scenes[index]);
        }

        private void SelectPreviousScene()
        {
            int count = bootstrap.Library.Scenes.Count;
            if (count == 0) return;
            int index = (CurrentIndex() - 1 + count) % count;
            SelectIndex(index);
        }

        private void SelectNextScene()
        {
            int count = bootstrap.Library.Scenes.Count;
            if (count == 0) return;
            int index = (CurrentIndex() + 1) % count;
            SelectIndex(index);
        }

        private int CurrentIndex()
        {
            SceneEntry active = sceneController?.SelectedEntry;
            if (active != null)
            {
                for (int index = 0; index < bootstrap.Library.Scenes.Count; index++)
                {
                    if (bootstrap.Library.Scenes[index].id == active.id)
                        return index;
                }
            }
            return sceneDropdown != null ? sceneDropdown.value : 0;
        }

        private void SelectIndex(int index)
        {
            if (bootstrap.Library == null || index < 0 || index >= bootstrap.Library.Scenes.Count)
                return;

            if (sceneDropdown != null)
                sceneDropdown.value = index;
            else
                bootstrap.Library.Select(bootstrap.Library.Scenes[index]);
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
            if (splatRenderer != null)
                splatRenderer.SetUserScale(scale);
        }

        private void OpenGallery()
        {
            galleryImporter?.OpenGallery();
        }

        private void OnGalleryStatusChanged(GalleryImportState state, string detail)
        {
            if (statusLabel == null)
                return;

            statusLabel.text = state switch
            {
                GalleryImportState.OpeningPicker => _language.Text("正在打开图库…", "Opening gallery…"),
                GalleryImportState.LoadingImage => _language.Text("正在读取照片…", "Loading photo…"),
                GalleryImportState.BuildingProjection => _language.Text("正在生成 3D 高斯投影…", "Building 3D Gaussian projection…"),
                GalleryImportState.Ready => _language.Text($"已生成 {detail} 个高斯点", $"Generated {detail} splats"),
                GalleryImportState.Cancelled => _language.Text("已取消", "Cancelled"),
                GalleryImportState.Failed => _language.Text("导入失败，请换一张照片", "Import failed; choose another photo"),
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
                zoomLabel.text = _language.Text("缩放", "Zoom");
            if (galleryLabel != null)
                galleryLabel.text = _language.Text("从图库选择照片", "Choose Photo");
            if (languageLabel != null)
                languageLabel.text = _language.Text("语言", "Language");
            OnGalleryStatusChanged(
                galleryImporter != null ? galleryImporter.State : GalleryImportState.Idle,
                null);
        }
    }
}
