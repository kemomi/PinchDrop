using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Quest-friendly Gaussian billboard renderer used by the built-in rendering path. Each splat
    /// is one camera-facing quad whose fragment alpha follows a 2D Gaussian. It intentionally caps
    /// the preview count to keep the generated mesh practical on mobile XR.
    /// </summary>
    public class DefaultSplatPreviewRenderer : MonoBehaviour, ISplatRenderer
    {
        public const int MaximumPreviewSplats = 24000;

        [SerializeField] private MeshFilter worldFilter;
        [SerializeField] private MeshFilter propFilter;
        [SerializeField] private Material pointMaterial;

        private readonly List<SplatPoint> _world = new List<SplatPoint>();
        private readonly List<SplatPoint> _prop = new List<SplatPoint>();
        private MeshRenderer _worldRenderer;
        private MeshRenderer _propRenderer;
        private bool _visible = true;

        private static readonly int RevealProgressId = Shader.PropertyToID("_RevealProgress");

        private void Awake()
        {
            if (pointMaterial == null)
            {
                Shader shader = Shader.Find("PinchDrop/GaussianSplatPreview");
                if (shader != null)
                    pointMaterial = new Material(shader) { name = "PinchDrop Gaussian Splat Runtime Material" };
            }

            _worldRenderer = PrepareFilter(worldFilter);
            _propRenderer = PrepareFilter(propFilter);
            UpdateVisibility();
        }

        public void LoadWorld(List<SplatPoint> worldPoints)
        {
            _world.Clear();
            if (worldPoints != null)
                _world.AddRange(worldPoints);
            _worldRenderer = Rebuild(worldFilter, _world, _worldRenderer);
            UpdateVisibility();
        }

        public void LoadProp(List<SplatPoint> propPoints)
        {
            _prop.Clear();
            if (propPoints != null)
                _prop.AddRange(propPoints);
            _propRenderer = Rebuild(propFilter, _prop, _propRenderer);
            UpdateVisibility();
        }

        public void Place(Matrix4x4 sceneMatrix)
        {
            SplatRendererBridge.DecomposeMatrix(
                sceneMatrix, out Vector3 position, out Quaternion rotation, out Vector3 scale);
            ApplyPlacement(worldFilter, position, rotation, scale);
            ApplyPlacement(propFilter, position, rotation, scale);
        }

        public void SetRevealProgress(float progress)
        {
            if (pointMaterial != null)
                pointMaterial.SetFloat(RevealProgressId, Mathf.Clamp01(progress));
        }

        public void SetWorldVisible(bool visible)
        {
            _visible = visible;
            UpdateVisibility();
        }

        public void Clear()
        {
            _world.Clear();
            _prop.Clear();
            ReleaseMesh(worldFilter);
            ReleaseMesh(propFilter);
            UpdateVisibility();
        }

        private MeshRenderer Rebuild(
            MeshFilter filter,
            IReadOnlyList<SplatPoint> points,
            MeshRenderer meshRenderer)
        {
            if (filter == null)
                return null;

            meshRenderer = meshRenderer != null ? meshRenderer : PrepareFilter(filter);
            ReleaseMesh(filter);
            if (points == null || points.Count == 0)
                return meshRenderer;

            int splatCount = Mathf.Min(points.Count, MaximumPreviewSplats);
            var vertices = new Vector3[splatCount * 4];
            var colors = new Color32[splatCount * 4];
            var corners = new Vector2[splatCount * 4];
            var sizes = new Vector2[splatCount * 4];
            var triangles = new int[splatCount * 6];
            float sourceStep = points.Count / (float)splatCount;

            for (int outputIndex = 0; outputIndex < splatCount; outputIndex++)
            {
                int sourceIndex = Mathf.Min(points.Count - 1, Mathf.FloorToInt(outputIndex * sourceStep));
                SplatPoint point = points[sourceIndex];
                int vertex = outputIndex * 4;
                int triangle = outputIndex * 6;
                float width = Mathf.Clamp(Mathf.Abs(point.Scale.x), 0.0015f, 0.09f);
                float height = Mathf.Clamp(Mathf.Abs(point.Scale.y), 0.0015f, 0.09f);
                byte alpha = (byte)Mathf.RoundToInt(
                    Mathf.Clamp01(point.Opacity * (point.Color.a / 255f)) * 255f);
                var color = new Color32(point.Color.r, point.Color.g, point.Color.b, alpha);

                vertices[vertex] = point.Position;
                vertices[vertex + 1] = point.Position;
                vertices[vertex + 2] = point.Position;
                vertices[vertex + 3] = point.Position;
                colors[vertex] = color;
                colors[vertex + 1] = color;
                colors[vertex + 2] = color;
                colors[vertex + 3] = color;
                corners[vertex] = new Vector2(-1f, -1f);
                corners[vertex + 1] = new Vector2(1f, -1f);
                corners[vertex + 2] = new Vector2(1f, 1f);
                corners[vertex + 3] = new Vector2(-1f, 1f);
                sizes[vertex] = new Vector2(width, height);
                sizes[vertex + 1] = sizes[vertex];
                sizes[vertex + 2] = sizes[vertex];
                sizes[vertex + 3] = sizes[vertex];
                triangles[triangle] = vertex;
                triangles[triangle + 1] = vertex + 1;
                triangles[triangle + 2] = vertex + 2;
                triangles[triangle + 3] = vertex;
                triangles[triangle + 4] = vertex + 2;
                triangles[triangle + 5] = vertex + 3;
            }

            var mesh = new Mesh
            {
                name = "PinchDrop Gaussian splat mesh",
                indexFormat = IndexFormat.UInt32
            };
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.uv = corners;
            mesh.uv2 = sizes;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            return meshRenderer;
        }

        private MeshRenderer PrepareFilter(MeshFilter filter)
        {
            if (filter == null)
                return null;
            MeshRenderer meshRenderer = filter.GetComponent<MeshRenderer>();
            if (meshRenderer == null)
                meshRenderer = filter.gameObject.AddComponent<MeshRenderer>();
            if (pointMaterial != null)
                meshRenderer.sharedMaterial = pointMaterial;
            return meshRenderer;
        }

        private void UpdateVisibility()
        {
            if (_worldRenderer != null)
                _worldRenderer.enabled = _visible && worldFilter != null && worldFilter.sharedMesh != null;
            if (_propRenderer != null)
                _propRenderer.enabled = _visible && propFilter != null && propFilter.sharedMesh != null;
        }

        private static void ApplyPlacement(
            MeshFilter filter,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale)
        {
            if (filter == null)
                return;
            filter.transform.SetPositionAndRotation(position, rotation);
            filter.transform.localScale = scale;
        }

        private static void ReleaseMesh(MeshFilter filter)
        {
            if (filter == null || filter.sharedMesh == null)
                return;
            Mesh mesh = filter.sharedMesh;
            filter.sharedMesh = null;
            Destroy(mesh);
        }
    }
}
