using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Loads Gaussian assets for a scene. Format coverage matches the upstream manifest:
    /// SOG v2, standard SPLAT, compatible Gaussian PLY and SPZ.
    ///
    /// The legacy binary SPLAT and standard ASCII/binary Gaussian PLY readers are implemented here.
    /// SOG v2 and SPZ are compressed custom formats; their decoder hooks are marked where a Unity-side
    /// splat decoder package should be wired in. The original MetalSplatter/SplatIO stack is Metal-only
    /// and cannot run on Quest.
    /// </summary>
    public static class GaussianSplatLoader
    {
        private enum PlySemantic
        {
            Unknown,
            PositionX,
            PositionY,
            PositionZ,
            ColorR,
            ColorG,
            ColorB,
            Opacity,
            ScaleX,
            ScaleY,
            ScaleZ,
            RotationX,
            RotationY,
            RotationZ,
            RotationW
        }

        private struct PlyProperty
        {
            public int Index;
            public PlySemantic Semantic;
            public string Type;
        }

        public static List<SplatPoint> Load(byte[] bytes, string extension, int pointBudget)
        {
            if (bytes == null || bytes.Length == 0)
                return new List<SplatPoint>();

    List<SplatPoint> points;
            switch (extension.ToLowerInvariant())
            {
                case ".splat":
                    points = ReadLegacySplat(bytes);
                    break;
                case ".ply":
                    points = ParsePly(bytes);
                    break;
                case ".spz":
                    Debug.LogError("[PinchDrop] SPZ decoder hook: wire a Unity/OpenXR SPZ decompressor here.");
                    points = new List<SplatPoint>();
                    break;
                case ".sog":
                    Debug.LogError("[PinchDrop] SOG v2 decoder hook: wire a Unity/OpenXR SOG decompressor here.");
                    points = new List<SplatPoint>();
                    break;
                default:
                    Debug.LogError($"[PinchDrop] Unsupported splat extension: {extension}");
                    points = new List<SplatPoint>();
                    break;
            }

            return ApplyBudget(FilterView(points), Mathf.Max(1, pointBudget));
        }

        private static List<SplatPoint> FilterView(List<SplatPoint> points)
        {
            var kept = new List<SplatPoint>();
            foreach (var point in points)
            {
                Vector3 p = point.Position;
                if (float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z) && p.z > 0.32f)
                    kept.Add(point);
            }

            return kept.Count == 0 ? points : kept;
        }

        /// <summary>Legacy SPLAT: xyz f32, scale xyz f32, rgba u8, compressed rotation u8x4 (32 bytes).</summary>
        private static List<SplatPoint> ReadLegacySplat(byte[] bytes)
        {
            var points = new List<SplatPoint>();
            const int record = 32;
            int count = bytes.Length / record;
            if (count == 0) return points;

            int offset = 0;
            for (int i = 0; i < count; i++, offset += record)
            {
                float x = BitConverter.ToSingle(bytes, offset);
                float y = BitConverter.ToSingle(bytes, offset + 4);
                float z = BitConverter.ToSingle(bytes, offset + 8);
                byte r = bytes[offset + 12];
                byte g = bytes[offset + 13];
                byte b = bytes[offset + 14];
                byte a = bytes[offset + 15];
                float sx = BitConverter.ToSingle(bytes, offset + 16);
                float sy = BitConverter.ToSingle(bytes, offset + 20);
                float sz = BitConverter.ToSingle(bytes, offset + 24);

                // Rotation is four signed-byte components (real, imag x/y/z), matching upstream
                // DotSplatEncodedPoint; each component is stored as value + 128.
                Quaternion rotation = DecodeCompressedQuaternion(
                    bytes[offset + 28], bytes[offset + 29], bytes[offset + 30], bytes[offset + 31]);

                // Source camera axes: X right, Y down, Z forward -> Unity Y up.
                Vector3 position = new Vector3(x, -y, z);
                points.Add(new SplatPoint
                {
                    Position = position,
                    Color = new Color32(r, g, b, a),
                    Opacity = a / 255f,
                    Scale = new Vector3(sx, sy, sz),
                    Rotation = rotation
                });
            }
            return points;
        }

        /// <summary>Parses a Gaussian PLY with the common dc-color, opacity, scale and rotation fields.</summary>
        public static List<SplatPoint> ParsePly(byte[] bytes)
        {
            if (!TryReadPlyHeader(bytes, out bool ascii, out int vertexCount, out List<PlyProperty> properties, out long dataOffset))
                return new List<SplatPoint>();

            var points = new List<SplatPoint>(Mathf.Max(1, vertexCount));
            if (ascii)
            {
                string body = Encoding.UTF8.GetString(bytes, (int)dataOffset, bytes.Length - (int)dataOffset);
                string[] rows = body.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string row in rows)
                {
                    string[] parts = row.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    var values = new float[properties.Count];
                    for (int i = 0; i < Mathf.Min(parts.Length, values.Length); i++)
                        values[i] = float.Parse(parts[i], System.Globalization.CultureInfo.InvariantCulture);
                    AddPlyPoint(points, values, properties);
                }
                return points;
            }

            using var memory = new MemoryStream(bytes);
            memory.Position = dataOffset;
            using var reader = new BinaryReader(memory);

            for (int vertex = 0; vertex < vertexCount; vertex++)
            {
                var values = new float[properties.Count];
                foreach (var property in properties)
                    values[property.Index] = ReadPlyValue(reader, property.Type);

                AddPlyPoint(points, values, properties);
            }

            return points;
        }

        private static void AddPlyPoint(List<SplatPoint> points, float[] values, List<PlyProperty> properties)
        {
            float x = GetValue(values, properties, PlySemantic.PositionX);
            float y = GetValue(values, properties, PlySemantic.PositionY);
            float z = GetValue(values, properties, PlySemantic.PositionZ);
            float opacity = Sigmoid(GetValue(values, properties, PlySemantic.Opacity));
            float scaleX = Mathf.Exp(GetValue(values, properties, PlySemantic.ScaleX));
            float scaleY = Mathf.Exp(GetValue(values, properties, PlySemantic.ScaleY));
            float scaleZ = Mathf.Exp(GetValue(values, properties, PlySemantic.ScaleZ));
            Quaternion rotation = NormalizeQuaternion(
                GetValue(values, properties, PlySemantic.RotationX),
                GetValue(values, properties, PlySemantic.RotationY),
                GetValue(values, properties, PlySemantic.RotationZ),
                GetValue(values, properties, PlySemantic.RotationW));

            Color32 color = PlyColor(values, properties);
            points.Add(SplatPoint.Create(
                new Vector3(x, -y, z),
                color,
                opacity,
                new Vector3(Mathf.Max(1e-6f, scaleX), Mathf.Max(1e-6f, scaleY), Mathf.Max(1e-6f, scaleZ)),
                rotation));
        }

        private static bool TryReadPlyHeader(byte[] bytes, out bool ascii, out int vertexCount, out List<PlyProperty> properties, out long dataOffset)
        {
            properties = new List<PlyProperty>();
            ascii = false;
            vertexCount = 0;
            dataOffset = 0;

            int start = 0;
            for (int i = 0; i <= bytes.Length; i++)
            {
                if (i != bytes.Length && bytes[i] != '\n') continue;

                string line = Encoding.UTF8.GetString(bytes, start, i - start).TrimEnd('\r');
                if (line == "end_header")
                {
                    dataOffset = i + 1;
                    return true;
                }

                if (line.StartsWith("format", StringComparison.Ordinal))
                    ascii = line.Contains("ascii", StringComparison.Ordinal);
                else if (line.StartsWith("element vertex", StringComparison.Ordinal))
                    int.TryParse(line.Split(' ')[2], out vertexCount);
                else if (line.StartsWith("property", StringComparison.Ordinal))
                    AddPlyProperty(line, properties);

                start = i + 1;
            }

            return false;
        }

        private static void AddPlyProperty(string line, List<PlyProperty> properties)
        {
            string[] parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return;

            string type = parts[1];
            string name = parts[2];
            properties.Add(new PlyProperty
            {
                Index = properties.Count,
                Semantic = MapPlySemantic(name),
                Type = type
            });
        }

        private static PlySemantic MapPlySemantic(string name)
        {
            switch (name)
            {
                case "x": return PlySemantic.PositionX;
                case "y": return PlySemantic.PositionY;
                case "z": return PlySemantic.PositionZ;
                case "f_dc_0":
                case "r":
                case "red": return PlySemantic.ColorR;
                case "f_dc_1":
                case "g":
                case "green": return PlySemantic.ColorG;
                case "f_dc_2":
                case "b":
                case "blue": return PlySemantic.ColorB;
                case "opacity": return PlySemantic.Opacity;
                case "scale_0":
                case "scaling_0": return PlySemantic.ScaleX;
                case "scale_1":
                case "scaling_1": return PlySemantic.ScaleY;
                case "scale_2":
                case "scaling_2": return PlySemantic.ScaleZ;
                case "rot_0": return PlySemantic.RotationX;
                case "rot_1": return PlySemantic.RotationY;
                case "rot_2": return PlySemantic.RotationZ;
                case "rot_3": return PlySemantic.RotationW;
                default: return PlySemantic.Unknown;
            }
        }

        private static float ReadPlyValue(BinaryReader reader, string type)
        {
            switch (type)
            {
                case "uchar":
                case "uint8":
                    return reader.ReadByte();
                case "int":
                case "int32":
                    return reader.ReadInt32();
                case "uint":
                case "uint32":
                    return reader.ReadUInt32();
                case "double":
                case "float64":
                    return (float)reader.ReadDouble();
                default:
                    return reader.ReadSingle();
            }
        }

        private static float GetValue(float[] values, List<PlyProperty> properties, PlySemantic semantic)
        {
            foreach (var property in properties)
            {
                if (property.Semantic == semantic)
                    return values[property.Index];
            }
            return 0f;
        }

        private static Color32 PlyColor(float[] values, List<PlyProperty> properties)
        {
            float r = GetValue(values, properties, PlySemantic.ColorR);
            float g = GetValue(values, properties, PlySemantic.ColorG);
            float b = GetValue(values, properties, PlySemantic.ColorB);

            bool directColor = HasDirectColor(properties);
            byte rb = directColor ? (byte)Mathf.Clamp(r, 0f, 255f) : (byte)Mathf.Clamp((0.5f + 0.28318f * r) * 255f, 0f, 255f);
            byte gb = directColor ? (byte)Mathf.Clamp(g, 0f, 255f) : (byte)Mathf.Clamp((0.5f + 0.28318f * g) * 255f, 0f, 255f);
            byte bb = directColor ? (byte)Mathf.Clamp(b, 0f, 255f) : (byte)Mathf.Clamp((0.5f + 0.28318f * b) * 255f, 0f, 255f);
            return new Color32(rb, gb, bb, 255);
        }

        private static bool HasDirectColor(List<PlyProperty> properties)
        {
            foreach (var property in properties)
            {
                if ((property.Semantic == PlySemantic.ColorR || property.Semantic == PlySemantic.ColorG || property.Semantic == PlySemantic.ColorB)
                    && property.Type != "float" && property.Type != "float32" && property.Type != "double")
                {
                    return true;
                }
            }
            return false;
        }

        private static List<SplatPoint> ApplyBudget(List<SplatPoint> points, int budget)
        {
            if (points.Count <= budget) return points;
            var kept = new List<SplatPoint>(budget);
            int stride = Mathf.Max(1, points.Count / budget);
            for (int i = 0; i < points.Count; i += stride)
                kept.Add(points[i]);
            return kept;
        }

        private static float Sigmoid(float value) => 1f / (1f + Mathf.Exp(-value));

        private static Quaternion NormalizeQuaternion(float x, float y, float z, float w)
        {
            float length = Mathf.Sqrt(x * x + y * y + z * z + w * w);
            if (length < 1e-6f) return Quaternion.identity;
            return new Quaternion(x / length, y / length, z / length, w / length);
        }

        private static Quaternion DecodeCompressedQuaternion(byte realByte, byte imagX, byte imagY, byte imagZ)
        {
            float real = realByte - 128f;
            float x = imagX - 128f;
            float y = imagY - 128f;
            float z = imagZ - 128f;
            float length = Mathf.Sqrt(real * real + x * x + y * y + z * z);
            if (length < 1e-6f) return Quaternion.identity;
            return new Quaternion(x / length, y / length, z / length, real / length);
        }
    }
}
