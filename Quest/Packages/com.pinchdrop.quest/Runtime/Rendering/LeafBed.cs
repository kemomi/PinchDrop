using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PinchDrop.Choreography;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>Placement areas for the ginkgo leaf bed. Port of upstream LeafLayout enum.</summary>
    public enum LeafLayout
    {
        None,
        Accent,
        Foreground,
        Chair,
        Both
    }

    /// <summary>
    /// Generates the scattered leaf splats for the autumn scene. Port of upstream LeafBed.swift.
    /// Uses the deterministic seed so repeated scene loads keep the same leaf layout.
    /// </summary>
    public static class LeafBed
    {
        [Serializable]
        private class PatchDto
        {
            public string zone;
            public float[] center;
            public float[] radii;
            public int count;
            public float groundOffset;
        }

        [Serializable]
        private class PresetDto
        {
            public float[] groundY;
            public List<PatchDto> patches;
        }

        public static List<SplatPoint> Build(string presetPath, string samplesPath, PhotoColorSampler colors,
            LeafLayout layout, double density, double width)
        {
            if (!File.Exists(presetPath) || !File.Exists(samplesPath)) return new List<SplatPoint>();
            return Build(File.ReadAllBytes(presetPath), File.ReadAllBytes(samplesPath), colors, layout, density, width);
        }

        public static List<SplatPoint> Build(byte[] presetBytes, byte[] sampleBytes, PhotoColorSampler colors,
            LeafLayout layout, double density, double width)
        {
            var points = new List<SplatPoint>();
            if (layout == LeafLayout.None || density <= 0 || colors == null) return points;
            if (presetBytes == null || sampleBytes == null) return points;

            var preset = JsonUtility.FromJson<PresetDto>(Encoding.UTF8.GetString(presetBytes));
            var samples = ParseSampleRows(Encoding.UTF8.GetString(sampleBytes));
            if (preset?.patches == null || samples.Count == 0) return points;

            float groundA = preset.groundY[0];
            float groundSlopeX = preset.groundY[1];
            float groundSlopeZ = preset.groundY[2];
            Vector3 normal = Vector3.Normalize(new Vector3(-groundSlopeX, 1f, -groundSlopeZ));
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, normal);

            ulong seedBase = 0x253D173A;
            for (int patchIndex = 0; patchIndex < preset.patches.Count; patchIndex++)
            {
                var patch = preset.patches[patchIndex];
                if (!Matches(patch.zone, layout)) continue;

                ulong seed = seedBase + (ulong)patchIndex * 0x12D7;
                int baseCount = Mathf.Clamp(patch.count, 0, 160);
                int count = layout == LeafLayout.Accent
                    ? baseCount
                    : (int)Math.Round(baseCount * Math.Min(1.65, density));

                for (int index = 0; index < count; index++)
                {
                    float bearing = Unit(ref seed) * 2f * Mathf.PI;
                    float distance = Mathf.Pow(Unit(ref seed), 0.65f);
                    float x = patch.center[0] + Mathf.Cos(bearing) * distance * patch.radii[0];
                    float z = patch.center[1] + Mathf.Sin(bearing) * distance * patch.radii[1];
                    Quaternion yaw = Quaternion.Euler(0f, Unit(ref seed) * 360f, 0f);
                    float scale = (layout == LeafLayout.Accent ? 0.78f : Mathf.Min(1.6f, Mathf.Max(0.55f, (float)width)))
                                  * (0.65f + 0.62f * Unit(ref seed));
                    float floor = groundA + groundSlopeX * x + groundSlopeZ * z + patch.groundOffset;

                    Vector2 uv = new Vector2(0.5f + 0.91f * x / Mathf.Max(0.001f, z),
                                              0.5f + 0.91f * floor / Mathf.Max(0.001f, z));
                    Color32 ground = colors.Sample(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y));
                    float luma = PhotoColorSampler.Luma(ground);
                    float light = (0.58f + 0.42f * Unit(ref seed)) * Mathf.Min(0.94f, 0.38f + 0.99f * luma);
                    float amber = 0.84f + 0.20f * Unit(ref seed);
                    Vector3 ambient = new Vector3(ground.r, ground.g, ground.b) / 255f * 0.14f;

                    Vector3 origin = new Vector3(x, floor - 0.009f - 0.0035f * (index % 3), z);
                    foreach (var sample in samples)
                    {
                        Vector3 local = new Vector3(sample.position.x, -sample.position.y, sample.position.z);
                        Vector3 albedo = Vector3.Scale(sample.color, new Vector3(light, light * amber, light * 0.78f)) + ambient;
                        var color = new Color32(
                            (byte)Mathf.Clamp(albedo.x * 255f, 0f, 255f),
                            (byte)Mathf.Clamp(albedo.y * 255f, 0f, 255f),
                            (byte)Mathf.Clamp(albedo.z * 255f, 0f, 255f), 255);
                        points.Add(SplatPoint.Create(
                            origin + tilt * (yaw * (local * scale)),
                            color, 0.87f,
                            new Vector3(0.00235f, 0.0008f, 0.00235f) * scale,
                            tilt));
                    }
                }
            }
            return points;
        }

        private static List<LeafSampleRow> ParseSampleRows(string json)
        {
            var rows = new List<LeafSampleRow>();
            var matches = Regex.Matches(json, @"\[([^\]]+)\]");
            foreach (Match match in matches)
            {
                string[] parts = match.Groups[1].Value.Split(',');
                if (parts.Length != 6) continue;
                var row = new LeafSampleRow();
                row.position = new Vector3(
                    Parse(parts[0]), Parse(parts[1]), Parse(parts[2]));
                row.color = new Vector3(
                    Parse(parts[3]), Parse(parts[4]), Parse(parts[5]));
                rows.Add(row);
            }
            return rows;
        }

        private static float Parse(string value)
        {
            return float.Parse(value, CultureInfo.InvariantCulture);
        }

        private static bool Matches(string zone, LeafLayout layout)
        {
            var current = ToLayout(zone);
            return layout == LeafLayout.Both ? current != LeafLayout.Accent : current == layout;
        }

        private static LeafLayout ToLayout(string zone)
        {
            switch (zone)
            {
                case "accent": return LeafLayout.Accent;
                case "foreground": return LeafLayout.Foreground;
                case "chair": return LeafLayout.Chair;
                case "both": return LeafLayout.Both;
                default: return LeafLayout.None;
            }
        }

        private static float Unit(ref ulong state)
        {
            state = state * 2862933555777941757ul + 3037000493ul;
            return (float)((state >> 40) & 0xFFFFFFul) / 16777216f;
        }

        private struct LeafSampleRow
        {
            public Vector3 position;
            public Vector3 color;
        }
    }
}
