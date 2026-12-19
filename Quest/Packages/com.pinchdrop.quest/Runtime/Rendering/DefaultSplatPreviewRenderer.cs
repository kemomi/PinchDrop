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

        private Vector3[] centers;
        private int[] order, indices;
        private readonly int[] bins = new int[1024];
        private Vector3 lastDirection;
        private Camera viewer;

        public void LoadGaussians(List<SplatPoint> points, Texture2D photo)
        {
            _world.Clear();
            _world.AddRange(points);
            pointMaterial.SetTexture("_Photo",photo);
            pointMaterial.SetVector("_PhotoSpan",new Vector4(DepthGaussians.Distance/1.35f*Mathf.Max(1f,photo.height/(float)photo.width),
                DepthGaussians.Distance/1.35f*Mathf.Max(1f,photo.width/(float)photo.height),0,0));
            centers = new Vector3[points.Count];
            order = new int[points.Count];
            indices = new int[points.Count * 6];
            lastDirection = Vector3.zero;
            viewer = Camera.main;
            _worldRenderer = Rebuild(worldFilter, points, _worldRenderer, true);
            UpdateVisibility();
        }

        // Quantized back-to-front depth sort. Translation adds the same offset to every depth.
        private void LateUpdate() => SortForViewer();

        private void SortForViewer()
        {
            if (centers == null || !_visible || viewer == null) return;
            Vector3 dir = worldFilter.transform.InverseTransformDirection(viewer.transform.forward);
            if (Vector3.Dot(dir,lastDirection) > 0.99999f) return;
            lastDirection = dir;
            System.Array.Clear(bins,0,bins.Length);
            for (int i=0;i<centers.Length;i++)
            {
                int bin = Mathf.Clamp((int)(512f-Vector3.Dot(dir,centers[i])*380f),0,1023);
                order[i] = bin;
                bins[bin]++;
            }
            int total=0;
            for (int i=0;i<bins.Length;i++)
            {
                int count=bins[i];
                bins[i]=total;
                total+=count;
            }
            for (int i=0;i<centers.Length;i++)
            {
                int dst=bins[order[i]]++*6, v=i*4;
                indices[dst]=v; indices[dst+1]=v+1; indices[dst+2]=v+2;
                indices[dst+3]=v; indices[dst+4]=v+2; indices[dst+5]=v+3;
            }
            worldFilter.sharedMesh.SetTriangles(indices,0,false);
        }

        public void LoadWorld(List<SplatPoint> worldPoints)
        {
            centers = null;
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
            if (visible) SortForViewer();
            UpdateVisibility();
        }

        public void Clear()
        {
            _world.Clear();
            centers = null;
            order = indices = null;
            _prop.Clear();
            ReleaseMesh(worldFilter);
            ReleaseMesh(propFilter);
            UpdateVisibility();
        }

        private MeshRenderer Rebuild(
            MeshFilter filter,
            IReadOnlyList<SplatPoint> points,
            MeshRenderer meshRenderer, bool spatial = false)
        {
            if (filter == null)
                return null;

            meshRenderer = meshRenderer != null ? meshRenderer : PrepareFilter(filter);
            ReleaseMesh(filter);
            if (points == null || points.Count == 0)
                return meshRenderer;

            int splatCount = spatial ? points.Count : Mathf.Min(points.Count, MaximumPreviewSplats);
            var vertices = new Vector3[splatCount * 4];
            var colors = new Color32[splatCount * 4];
            var corners = new Vector2[splatCount * 4];
            var sizes = new Vector3[splatCount * 4];
            var uv = new Vector2[splatCount*4];
            var rotations = new Vector4[splatCount * 4];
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
                if (spatial && point.PhotoUV == Vector2.zero)
                    color = ((Color)color).linear;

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
                for (int k=0;k<4;k++) uv[vertex+k] = point.PhotoUV;
                if (spatial) centers[outputIndex] = point.Position;
                Quaternion q = spatial ? point.Rotation : Quaternion.identity;
                for (int k=0;k<4;k++) rotations[vertex+k] = new Vector4(q.x,q.y,q.z,q.w);
                sizes[vertex] = spatial ? point.Scale : new Vector3(width,height,0);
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
            mesh.SetUVs(1,sizes);
            mesh.SetUVs(2,rotations);
            mesh.SetUVs(3,uv);
            if (spatial) mesh.MarkDynamic();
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
