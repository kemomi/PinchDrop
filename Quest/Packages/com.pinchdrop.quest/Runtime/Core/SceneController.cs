using System.Collections;
using System.Collections.Generic;
using PinchDrop.Choreography;
using PinchDrop.Rendering;
using UnityEngine;

namespace PinchDrop.Core
{
    /// <summary>
    /// Loads the selected scene: photo texture, world splats, prop splats, placement settings.
    /// Kept engine-facing; choreography and rendering subscribe to the loaded scene.
    /// </summary>
    [RequireComponent(typeof(AppBootstrap))]
    public class SceneController : MonoBehaviour
    {
        [SerializeField] private AppBootstrap bootstrap;
        [SerializeField] private PropModelManager props;
        [SerializeField] private RevealController reveal;
        [SerializeField] private SplatRendererBridge splatRenderer;
        [SerializeField] private PhotoSurfaceRenderer photoSurface;
        [SerializeField] private LeafLayout leafLayout = LeafLayout.Both;
        [SerializeField] private bool projectSceneOnSelect = true;

        private PhotoColorSampler _sampler;
        private Coroutine _loadRoutine;
        private int _sceneVersion;

        public SplatScene ActiveScene { get; private set; }
        public Texture2D LoadedPhoto { get; private set; }
        public SceneEntry SelectedEntry { get; private set; }
        public bool DirectProjectionActive => projectSceneOnSelect;

        private void Awake()
        {
            bootstrap = bootstrap ?? GetComponent<AppBootstrap>();
            reveal = reveal ?? GetComponent<RevealController>();
            props = props ?? GetComponent<PropModelManager>();
            splatRenderer = splatRenderer ?? GetComponent<SplatRendererBridge>();
            photoSurface = photoSurface ?? GetComponentInChildren<PhotoSurfaceRenderer>(true);
            bootstrap.LibraryReady += OnLibraryReady;
        }

        private void OnDestroy()
        {
            if (bootstrap != null)
                bootstrap.LibraryReady -= OnLibraryReady;
            if (bootstrap?.Library != null)
                bootstrap.Library.SceneSelected -= OnSceneSelected;
        }

        private void OnLibraryReady()
        {
            bootstrap.Library.SceneSelected += OnSceneSelected;
            SceneEntry firstScene = bootstrap.Library.FirstUsableScene;
            if (firstScene == null && bootstrap.Library.Scenes.Count > 0)
                firstScene = bootstrap.Library.Scenes[0];
            if (firstScene != null)
                bootstrap.Library.Select(firstScene);
        }

        private void OnSceneSelected(SceneEntry entry)
        {
            if (entry == null) return;

            SelectedEntry = entry;
            int version = ++_sceneVersion;
            ReleaseLoadedPhoto();
            ActiveScene = null;
            bootstrap.ImageAdapter?.Clear();
            reveal?.ResetExperience();
            if (splatRenderer != null)
                splatRenderer.Clear();
            if (_loadRoutine != null)
                StopCoroutine(_loadRoutine);

            _loadRoutine = StartCoroutine(LoadScene(entry, version));
        }

        private IEnumerator LoadScene(SceneEntry entry, int version)
        {
            Texture2D photo = null;
            byte[] worldBytes = null;
            byte[] propBytes = null;
            byte[] presetBytes = null;
            byte[] sampleBytes = null;

            yield return StreamingAssetLoader.LoadTexture(bootstrap.Library.PhotoPath(entry), texture => photo = texture);
            if (version != _sceneVersion || photo == null) yield break;

            yield return StreamingAssetLoader.LoadBytes(bootstrap.Library.ModelPath(entry), data => worldBytes = data);
            if (version != _sceneVersion) yield break;

            if (!string.IsNullOrEmpty(entry.prop))
                yield return StreamingAssetLoader.LoadBytes(bootstrap.Library.PropPath(entry), data => propBytes = data);

            if (entry.UsesLeafBed)
            {
                string presetPath = System.IO.Path.Combine(Application.streamingAssetsPath, SceneLibrary.SceneFolder, "LeafPreset.json");
                string samplePath = System.IO.Path.Combine(Application.streamingAssetsPath, SceneLibrary.SceneFolder, "LeafSamples.json");
                yield return StreamingAssetLoader.LoadBytes(presetPath, data => presetBytes = data);
                yield return StreamingAssetLoader.LoadBytes(samplePath, data => sampleBytes = data);
            }

            if (version != _sceneVersion) yield break;

            LoadedPhoto = photo;
            _sampler = new PhotoColorSampler(photo);
            ActiveScene = SplatScene.Load(entry, photo, worldBytes, propBytes, ChoreographyConfig.WorldPointBudget);
            ActiveScene.HeightCm = 0f;
            ActiveScene.DepthCm = 0f;

            if (entry.UsesLeafBed)
                ActiveScene.SetLeafPoints(LeafBed.Build(presetBytes, sampleBytes, _sampler, leafLayout, 1.0, 1.0));

            if (props != null)
            {
                props.SetPropPoints(ActiveScene.PropPoints);
                props.IncludeProps = !string.IsNullOrEmpty(entry.prop) || entry.UsesLeafBed;
            }

            if (splatRenderer != null)
            {
                splatRenderer.LoadWorld(ActiveScene.WorldPoints);
                splatRenderer.LoadProp(ActiveScene.PropPoints);
                splatRenderer.Place(Matrix4x4.identity);
                splatRenderer.SetWorldVisible(projectSceneOnSelect);
            }

            photoSurface?.SetPhoto(LoadedPhoto);

            bootstrap.ImageAdapter.RegisterReference(LoadedPhoto,
                ChoreographyConfig.ScreenWidthMM / 1000f, entry.id);

            if (reveal != null)
                reveal.Prepare(LoadedPhoto, SeedPoints());
        }

        /// <summary>Projects one runtime-selected photo as a depth-shaped splat surface.</summary>
        public int ProjectPhoto(Texture2D photo, string id, string title, string titleEnglish)
        {
            if (photo == null)
                return 0;

            ++_sceneVersion;
            if (_loadRoutine != null)
            {
                StopCoroutine(_loadRoutine);
                _loadRoutine = null;
            }

            bootstrap.ImageAdapter?.Clear();
            reveal?.ResetExperience();
            ReleaseLoadedPhoto();
            splatRenderer?.Clear();

            List<SplatPoint> points = SinglePhotoSplatGenerator.Generate(photo);
            if (points.Count == 0)
                return 0;

            var entry = new SceneEntry
            {
                id = string.IsNullOrWhiteSpace(id) ? "gallery-photo" : id,
                title = string.IsNullOrWhiteSpace(title) ? "图库照片" : title,
                titleEN = string.IsNullOrWhiteSpace(titleEnglish) ? "Gallery Photo" : titleEnglish
            };

            SelectedEntry = entry;
            LoadedPhoto = photo;
            _sampler = new PhotoColorSampler(photo);
            ActiveScene = SplatScene.CreateGenerated(entry, photo, points);
            ActiveScene.HeightCm = 0f;
            ActiveScene.DepthCm = 0f;

            if (props != null)
            {
                props.SetPropPoints(ActiveScene.PropPoints);
                props.IncludeProps = false;
            }

            if (splatRenderer != null)
            {
                splatRenderer.LoadWorld(points);
                splatRenderer.LoadProp(ActiveScene.PropPoints);
                splatRenderer.Place(GalleryPlacementMatrix(bootstrap.CameraReference));
                splatRenderer.SetRevealProgress(1f);
                splatRenderer.SetWorldVisible(true);
            }

            photoSurface?.SetPhoto(photo);
            bootstrap.ImageAdapter?.RegisterReference(
                photo, ChoreographyConfig.ScreenWidthMM / 1000f, entry.id);
            reveal?.Prepare(photo, SeedPoints());
            bootstrap.SetState(RuntimeState.Revealed);
            return points.Count;
        }

        public static Matrix4x4 GalleryPlacementMatrix(Camera camera)
        {
            if (camera == null)
                return Matrix4x4.TRS(new Vector3(0f, 0f, 1.65f), Quaternion.identity, Vector3.one);

            Transform cameraTransform = camera.transform;
            Vector3 position = cameraTransform.position + cameraTransform.forward * 1.65f - cameraTransform.up * 0.05f;
            Quaternion rotation = Quaternion.LookRotation(cameraTransform.forward, cameraTransform.up);
            return Matrix4x4.TRS(position, rotation, Vector3.one);
        }

        public List<Vector3> SeedPoints()
        {
            var seeds = new List<Vector3>();
            if (ActiveScene == null) return seeds;
            foreach (var point in ActiveScene.WorldPoints)
                seeds.Add(point.Position);
            return seeds;
        }

        public void ResetExperience()
        {
            if (_loadRoutine != null)
                StopCoroutine(_loadRoutine);

            ActiveScene = null;
            ReleaseLoadedPhoto();
            SelectedEntry = null;
            splatRenderer?.Clear();
            photoSurface?.SetPhoto(null);
            reveal?.ResetExperience();
        }

        private void ReleaseLoadedPhoto()
        {
            if (LoadedPhoto != null)
                Destroy(LoadedPhoto);
            LoadedPhoto = null;
        }
    }
}
