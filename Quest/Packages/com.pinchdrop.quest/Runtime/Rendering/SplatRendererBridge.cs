using System.Collections.Generic;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Backend-neutral splat renderer seam. The preview mesh always works in Editor/PlayMode;
    /// when SplatXR or another external renderer is installed, the bridge exposes its converted
    /// PLY paths, placement matrix and reveal progress for a small vendor-side adapter to bind.
    /// Keeping this wrapper here avoids a hard compile dependency on an external package.
    /// </summary>
    [DisallowMultipleComponent]
    public class SplatRendererBridge : MonoBehaviour, ISplatRenderer
    {
        [SerializeField] private SplatRendererBackend backend = SplatRendererBackend.Preview;
        [SerializeField] private DefaultSplatPreviewRenderer previewRenderer;
        [SerializeField] private Object externalRenderer;

        private const int RecommendedSplatxrSplatCount = 200000;
        public const float MinimumUserScale = 0.25f;
        public const float MaximumUserScale = 3f;

        private readonly List<SplatPoint> _world = new List<SplatPoint>();
        private readonly List<SplatPoint> _prop = new List<SplatPoint>();
        private Matrix4x4 _sceneMatrix = Matrix4x4.identity;
        private float _userScale = 1f;

        public string WorldPlyPath { get; private set; }
        public string PropPlyPath { get; private set; }
        public string WorldCsvPath { get; private set; }
        public string PropCsvPath { get; private set; }
        public byte[] WorldPlyBytes { get; private set; }
        public byte[] PropPlyBytes { get; private set; }
        public byte[] WorldCsvBytes { get; private set; }
        public byte[] PropCsvBytes { get; private set; }
        public SplatRendererBackend Backend => backend;
        public Object ExternalRenderer => externalRenderer;
        public IReadOnlyList<SplatPoint> WorldPoints => _world;
        public IReadOnlyList<SplatPoint> PropPoints => _prop;
        public Matrix4x4 SceneMatrix => _sceneMatrix;
        public float UserScale => _userScale;

        public void SetUserScale(float scale)
        {
            _userScale = Mathf.Clamp(scale, MinimumUserScale, MaximumUserScale);
            Place(_sceneMatrix);
        }

        public void LoadGaussians(List<SplatPoint> points, Texture2D photo)
        {
            if (backend != SplatRendererBackend.Preview) { LoadWorld(points); return; }
            _world.Clear();
            _world.AddRange(points);
            previewRenderer.LoadGaussians(points,photo);
        }

        public void LoadWorld(List<SplatPoint> worldPoints)
        {
            _world.Clear();
            if (worldPoints != null)
                _world.AddRange(worldPoints);

            WorldPlyBytes = SplatPlyWriter.Write(_world);
            WorldCsvBytes = SplatCsvWriter.Write(_world);
            WarnIfOverRecommendedSplatCount(_world.Count, "world");
            WorldPlyPath = SplatPlyWriter.WriteTempFile(_world, $"{gameObject.name}-world");
            WorldCsvPath = SplatCsvWriter.WriteTempFile(_world, $"{gameObject.name}-world");
            if (previewRenderer != null)
                previewRenderer.LoadWorld(_world);
        }

        public void LoadProp(List<SplatPoint> propPoints)
        {
            _prop.Clear();
            if (propPoints != null)
                _prop.AddRange(propPoints);

            PropPlyBytes = SplatPlyWriter.Write(_prop);
            PropCsvBytes = SplatCsvWriter.Write(_prop);
            WarnIfOverRecommendedSplatCount(_prop.Count, "prop");
            PropPlyPath = SplatPlyWriter.WriteTempFile(_prop, $"{gameObject.name}-prop");
            PropCsvPath = SplatCsvWriter.WriteTempFile(_prop, $"{gameObject.name}-prop");
            if (previewRenderer != null)
                previewRenderer.LoadProp(_prop);
        }

        public void Place(Matrix4x4 sceneMatrix)
        {
            _sceneMatrix = sceneMatrix;
            Matrix4x4 scaledMatrix = ApplyUserScale(sceneMatrix, _userScale);

            if (previewRenderer != null)
                previewRenderer.Place(scaledMatrix);

            var externalGameObject = GetExternalGameObject();
            if (externalGameObject != null && scaledMatrix != Matrix4x4.identity)
            {
                DecomposeMatrix(scaledMatrix, out Vector3 position, out Quaternion rotation, out Vector3 scale);
                externalGameObject.transform.SetLocalPositionAndRotation(position, rotation);
                externalGameObject.transform.localScale = scale;
            }
        }

        public static Matrix4x4 ApplyUserScale(Matrix4x4 source, float userScale)
        {
            DecomposeMatrix(source, out Vector3 position, out Quaternion rotation, out Vector3 sourceScale);
            float clamped = Mathf.Clamp(userScale, MinimumUserScale, MaximumUserScale);
            Vector3 scaledScale = sourceScale * clamped;
            return Matrix4x4.TRS(position, rotation, scaledScale);
        }

        public static void DecomposeMatrix(Matrix4x4 matrix, out Vector3 position, out Quaternion rotation, out Vector3 scale)
        {
            position = matrix.GetPosition();
            Vector3 col0 = matrix.GetColumn(0);
            Vector3 col1 = matrix.GetColumn(1);
            Vector3 col2 = matrix.GetColumn(2);
            scale = new Vector3(col0.magnitude, col1.magnitude, col2.magnitude);
            if (Vector3.Dot(Vector3.Cross(col0, col1), col2) < 0f)
                scale.z = -scale.z;

            Vector3 forward = scale.z != 0f ? col2 / scale.z : Vector3.forward;
            Vector3 up = scale.y != 0f ? col1 / scale.y : Vector3.up;
            rotation = (forward.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f)
                ? Quaternion.LookRotation(forward, up)
                : Quaternion.identity;
        }

        public void SetRevealProgress(float progress)
        {
            if (previewRenderer != null)
                previewRenderer.SetRevealProgress(progress);
        }

        public void SetWorldVisible(bool visible)
        {
            if (previewRenderer != null)
                previewRenderer.SetWorldVisible(visible);
            var externalGameObject = GetExternalGameObject();
            if (externalGameObject != null)
                externalGameObject.SetActive(visible);
        }

        private static void WarnIfOverRecommendedSplatCount(int count, string label)
        {
            if (count > RecommendedSplatxrSplatCount)
                Debug.LogWarning($"[PinchDrop] SplatXR {label} scene has {count:N0} splats; the recommended maximum is {RecommendedSplatxrSplatCount:N0}.");
        }

        private GameObject GetExternalGameObject()
        {
            if (externalRenderer == null) return null;
            return externalRenderer is Component component ? component.gameObject : externalRenderer as GameObject;
        }

        public void Clear()
        {
            _world.Clear();
            _prop.Clear();
            WorldPlyPath = null;
            PropPlyPath = null;
            WorldCsvPath = null;
            PropCsvPath = null;
            WorldPlyBytes = null;
            PropPlyBytes = null;
            WorldCsvBytes = null;
            PropCsvBytes = null;
            if (previewRenderer != null)
                previewRenderer.Clear();
        }
    }
}
