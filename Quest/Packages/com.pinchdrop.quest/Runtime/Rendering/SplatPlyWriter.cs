using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Serializes the ported in-memory splat points into a standard Gaussian PLY file.
    /// This lets a standalone XR renderer such as SplatXR consume a scene without a direct
    /// dependency on the preview mesh renderer.
    /// </summary>
    public static class SplatPlyWriter
    {
        private const float ShColorNormalizer = 0.28318f;

        public static byte[] Write(List<SplatPoint> points)
        {
            if (points == null || points.Count == 0)
                return System.Array.Empty<byte>();

            string header = BuildHeader(points.Count);
            using var memory = new MemoryStream();
            using (var writer = new BinaryWriter(memory, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(System.Text.Encoding.UTF8.GetBytes(header));
                foreach (var point in points)
                    WritePoint(writer, point);
            }

            return memory.ToArray();
        }

        public static string WriteTempFile(List<SplatPoint> points, string filePrefix)
        {
            byte[] bytes = Write(points);
            if (bytes.Length == 0)
                return null;

            string directory = Path.Combine(Application.persistentDataPath, "PinchDrop", "Splats");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, $"{Sanitize(filePrefix)}.ply");
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static string BuildHeader(int count)
        {
            return string.Join("\n",
                "ply",
                "format binary_little_endian 1.0",
                "element vertex " + count,
                "property float x",
                "property float y",
                "property float z",
                "property float f_dc_0",
                "property float f_dc_1",
                "property float f_dc_2",
                "property float opacity",
                "property float scale_0",
                "property float scale_1",
                "property float scale_2",
                "property float rot_0",
                "property float rot_1",
                "property float rot_2",
                "property float rot_3",
                "end_header") + "\n";
        }

        private static void WritePoint(BinaryWriter writer, SplatPoint point)
        {
            writer.Write(point.Position.x);
            writer.Write(point.Position.y);
            writer.Write(point.Position.z);

            writer.Write(ColorToDirectCoefficient(point.Color.r));
            writer.Write(ColorToDirectCoefficient(point.Color.g));
            writer.Write(ColorToDirectCoefficient(point.Color.b));
            // Standard Gaussian PLY stores opacity as logit; GaussianSplatLoader sigmoids it back.
            // Writing raw opacity would make the roundtrip and SplatXR consumption wrong.
            float logit = Mathf.Log(Mathf.Max(point.Opacity, 1e-6f) / Mathf.Max(1f - point.Opacity, 1e-6f));
            writer.Write(Mathf.Clamp(logit, -20f, 20f));

            writer.Write(Mathf.Log(Mathf.Max(point.Scale.x, 1e-6f)));
            writer.Write(Mathf.Log(Mathf.Max(point.Scale.y, 1e-6f)));
            writer.Write(Mathf.Log(Mathf.Max(point.Scale.z, 1e-6f)));

            writer.Write(point.Rotation.x);
            writer.Write(point.Rotation.y);
            writer.Write(point.Rotation.z);
            writer.Write(point.Rotation.w);
        }

        private static float ColorToDirectCoefficient(byte color)
        {
            return (color / 255f - 0.5f) / ShColorNormalizer;
        }

        private static string Sanitize(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "splat" : string.Concat(value.Replace('/', '_').Replace('\\', '_'));
        }
    }
}
