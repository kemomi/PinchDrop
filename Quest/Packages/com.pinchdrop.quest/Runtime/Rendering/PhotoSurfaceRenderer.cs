using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Diagnostic Unity quad that follows the tracked phone pose and receives the upstream peel/settle/visibility
    /// parameters from <see cref="Choreography.PhotoSurface"/>. The production photo shader should replace this
    /// quad's material while keeping this transform/scale binding.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PhotoSurfaceRenderer : MonoBehaviour
    {
        [SerializeField] private Choreography.RevealController revealController;
        [SerializeField] private Material photoMaterial;

        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _properties;
        private Texture2D _photo;

        private static readonly int MainTextureId = Shader.PropertyToID("_MainTex");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int PeelId = Shader.PropertyToID("_Peel");
        private static readonly int VisibilityId = Shader.PropertyToID("_Visibility");

        private void Awake()
        {
            _filter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
            revealController = revealController ?? GetComponentInParent<Choreography.RevealController>();
            _properties = new MaterialPropertyBlock();

            _filter.mesh = BuildQuad();
            if (photoMaterial != null)
                _renderer.sharedMaterial = photoMaterial;
            _renderer.enabled = false;
        }

        public void SetPhoto(Texture2D photo)
        {
            _photo = photo;
            if (_renderer == null)
                return;
            _properties ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_properties);
            _properties.SetTexture(MainTextureId, photo);
            _renderer.SetPropertyBlock(_properties);
        }

        private void Update()
        {
            var surface = revealController?.ActiveSurface;
            if (!surface.HasValue || photoMaterial == null || _photo == null)
            {
                _renderer.enabled = false;
                return;
            }

            _renderer.enabled = true;
            var data = surface.Value;
            Vector3 center = new Vector3(data.Center.x, data.Center.y, data.Center.z);
            Vector3 right = new Vector3(data.HalfRight.x, data.HalfRight.y, data.HalfRight.z);
            Vector3 up = new Vector3(data.HalfUp.x, data.HalfUp.y, data.HalfUp.z);
            Vector3 normal = Vector3.Cross(right, up).normalized;

            transform.position = center;
            transform.rotation = Quaternion.LookRotation(normal, up.normalized);
            transform.localScale = new Vector3(right.magnitude * 2f, up.magnitude * 2f, 1f);

            _renderer.GetPropertyBlock(_properties);
            _properties.SetTexture(MainTextureId, _photo);
            _properties.SetFloat(PeelId, data.Peel.x);
            _properties.SetFloat(VisibilityId, data.Peel.w);
            Color tint = Color.white;
            tint.a = data.Peel.w;
            _properties.SetColor(ColorId, tint);
            _renderer.SetPropertyBlock(_properties);
        }

        private static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "PinchDrop photo surface" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
