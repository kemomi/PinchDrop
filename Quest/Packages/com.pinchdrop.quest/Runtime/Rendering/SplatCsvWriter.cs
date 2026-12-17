using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Writes the on-device CSV format consumed by the SplatXR BaseRenderer. The SplatXR editor
    /// converter normally turns a PLY file into this CSV; writing it from the ported point list
    /// lets the runtime bridge hand a TextAsset-ready buffer to an installed SplatXR component.
    /// Columns: position, opacity, RGB color, six upper-triangular covariance entries.
    /// </summary>
    public static class SplatCsvWriter
    {
        private const string Header =
            "x,y,z,opacity,f_dc_0,f_dc_1,f_dc_2,cov6_0,cov6_1,cov6_2,cov6_3,cov6_4,cov6_5";

        public static byte[] Write(List<SplatPoint> points)
        {
            if (points == null || points.Count == 0)
                return System.Array.Empty<byte>();

            var builder = new StringBuilder();
            builder.AppendLine(Header);

            foreach (var point in points)
            {
                float[] covariance = ComputeCovariance6(point.Scale, point.Rotation);
                string[] fields =
                {
                    Format(point.Position.x),
                    Format(point.Position.y),
                    Format(point.Position.z),
                    Format(Mathf.Clamp01(point.Opacity)),
                    Format(point.Color.r / 255f),
                    Format(point.Color.g / 255f),
                    Format(point.Color.b / 255f),
                    Format(covariance[0]),
                    Format(covariance[1]),
                    Format(covariance[2]),
                    Format(covariance[3]),
                    Format(covariance[4]),
                    Format(covariance[5])
                };
                builder.AppendLine(string.Join(",", fields));
            }

            return Encoding.UTF8.GetBytes(builder.ToString());
        }

        public static string WriteTempFile(List<SplatPoint> points, string filePrefix)
        {
            byte[] bytes = Write(points);
            if (bytes.Length == 0)
                return null;

            string directory = Path.Combine(Application.persistentDataPath, "PinchDrop", "Splats");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, $"{Sanitize(filePrefix)}.csv");
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static float[] ComputeCovariance6(Vector3 scale, Quaternion rotation)
        {
            Matrix4x4 rotationMatrix = Matrix4x4.Rotate(rotation);
            Matrix4x4 scaleMatrix = Matrix4x4.zero;
            scaleMatrix.m00 = scale.x * scale.x;
            scaleMatrix.m11 = scale.y * scale.y;
            scaleMatrix.m22 = scale.z * scale.z;
            scaleMatrix.m33 = 1f;

            Matrix4x4 covariance = rotationMatrix * scaleMatrix * rotationMatrix.transpose;
            return new[]
            {
                covariance.m00,
                covariance.m01,
                covariance.m02,
                covariance.m11,
                covariance.m12,
                covariance.m22
            };
        }

        private static string Format(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string Sanitize(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "splat" : value.Replace('/', '_').Replace('\\', '_');
        }
    }
}
