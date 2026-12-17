using System.Collections.Generic;
using PinchDrop.Choreography;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Additive energy-particle renderer for the reveal choreography's <see cref="Glow"/> samples.
    /// The pure state machine produces glow positions/colors; this component copies them into a
    /// point mesh and a short line-trail mesh so particles read as motion streaks on Quest 3.
    /// This remains a fallback preview; a full particle system can replace it behind the same wiring.
    /// </summary>
    [DisallowMultipleComponent]
    public class GlowPointRenderer : MonoBehaviour
    {
        [SerializeField] private RevealController reveal;
        [SerializeField] private MeshFilter glowFilter;

        private Mesh _glowMesh;
        private Mesh _trailMesh;
        private MeshFilter _trailFilter;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<Vector3> _trailVertices = new List<Vector3>();
        private readonly List<Color32> _trailColors = new List<Color32>();
        private readonly List<Vector3> _previousPositions = new List<Vector3>();

        private void Awake()
        {
            reveal = reveal ?? GetComponent<RevealController>();
            _glowMesh = new Mesh { name = "PinchDrop glow points" };
            _trailMesh = new Mesh { name = "PinchDrop glow trails" };

            Material material = CreateMaterial();
            EnsureTrailFilter();

            if (glowFilter != null)
            {
                var glowRenderer = glowFilter.GetComponent<MeshRenderer>();
                if (glowRenderer == null)
                    glowRenderer = glowFilter.gameObject.AddComponent<MeshRenderer>();
                glowRenderer.sharedMaterial = material;
            }

            if (_trailFilter != null)
            {
                var trailRenderer = _trailFilter.GetComponent<MeshRenderer>();
                if (trailRenderer == null)
                    trailRenderer = _trailFilter.gameObject.AddComponent<MeshRenderer>();
                trailRenderer.sharedMaterial = material;
            }
        }

        private void Update()
        {
            if (glowFilter == null || reveal == null)
                return;

            _vertices.Clear();
            _colors.Clear();
            _trailVertices.Clear();
            _trailColors.Clear();

            AppendGlows(reveal.Glows, _vertices, _colors);
            AppendTrails(_vertices, _colors, _trailVertices, _trailColors);

            _glowMesh.Clear();
            _glowMesh.SetVertices(_vertices);
            _glowMesh.SetColors(_colors);
            _glowMesh.SetIndices(BuildPointIndices(_vertices.Count), MeshTopology.Points, 0);
            glowFilter.mesh = _glowMesh;

            _trailMesh.Clear();
            _trailMesh.SetVertices(_trailVertices);
            _trailMesh.SetColors(_trailColors);
            _trailMesh.SetIndices(BuildLineIndices(_trailVertices.Count), MeshTopology.Lines, 0);
            if (_trailFilter != null)
                _trailFilter.mesh = _trailMesh;
        }

        public static void AppendGlows(IReadOnlyList<Glow> glows, List<Vector3> vertices, List<Color32> colors)
        {
            if (glows == null || vertices == null || colors == null)
                return;

            foreach (var glow in glows)
            {
                if (!float.IsFinite(glow.Center.x) || !float.IsFinite(glow.Center.y) || !float.IsFinite(glow.Center.z))
                    continue;

                vertices.Add(new Vector3(glow.Center.x, glow.Center.y, glow.Center.z));

                Color32 color = glow.Color;
                if (glow.Lift > 0f)
                {
                    color.r = (byte)Mathf.RoundToInt(Mathf.Lerp(color.r, 255f, glow.Lift));
                    color.g = (byte)Mathf.RoundToInt(Mathf.Lerp(color.g, 255f, glow.Lift));
                    color.b = (byte)Mathf.RoundToInt(Mathf.Lerp(color.b, 255f, glow.Lift));
                }

                color.a = (byte)Mathf.Clamp((int)(glow.Center.w * 255f), 0, 255);
                colors.Add(color);
            }
        }

        private void AppendTrails(List<Vector3> currentPositions, List<Color32> currentColors,
            List<Vector3> trailVertices, List<Color32> trailColors)
        {
            if (_previousPositions.Count != currentPositions.Count)
            {
                _previousPositions.Clear();
                _previousPositions.AddRange(currentPositions);
                return;
            }

            for (int i = 0; i < currentPositions.Count; i++)
            {
                Vector3 previous = _previousPositions[i];
                Vector3 current = currentPositions[i];
                trailVertices.Add(previous);
                trailVertices.Add(current);

                Color32 trailColor = currentColors[i];
                trailColor.a = (byte)(trailColor.a * 0.35f);
                trailColors.Add(trailColor);
                trailColors.Add(trailColor);
            }

            _previousPositions.Clear();
            _previousPositions.AddRange(currentPositions);
        }

        private void EnsureTrailFilter()
        {
            if (_trailFilter != null)
                return;

            var trailGameObject = new GameObject("Glow Trails");
            trailGameObject.transform.SetParent(transform);
            _trailFilter = trailGameObject.AddComponent<MeshFilter>();
        }

        private static Material CreateMaterial()
        {
            Shader shader = Shader.Find("PinchDrop/GlowParticle");
            Material material = shader != null
                ? new Material(shader)
                : new Material(Shader.Find("Sprites/Default"));
            material.name = "PinchDrop Glow Particle Material";
            return material;
        }

        private static int[] BuildPointIndices(int count)
        {
            var indices = new int[count];
            for (int i = 0; i < count; i++)
                indices[i] = i;
            return indices;
        }

        private static int[] BuildLineIndices(int vertexCount)
        {
            int lineCount = vertexCount / 2;
            var indices = new int[lineCount * 2];
            for (int i = 0; i < lineCount; i++)
            {
                indices[i * 2] = i * 2;
                indices[i * 2 + 1] = i * 2 + 1;
            }
            return indices;
        }

        public void Clear()
        {
            _vertices.Clear();
            _colors.Clear();
            _trailVertices.Clear();
            _trailColors.Clear();
            _previousPositions.Clear();
            _glowMesh?.Clear();
            _trailMesh?.Clear();
            if (glowFilter != null)
                glowFilter.mesh = null;
            if (_trailFilter != null)
                _trailFilter.mesh = null;
        }
    }
}
