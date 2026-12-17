using System.Collections.Generic;
using UnityEngine;

namespace PinchDrop.Choreography
{
    /// <summary>
    /// Final scene placement after opening the hand. Port of upstream Reveal.
    /// Model faces the release-time viewing direction; scale grows with a critically-damped curve.
    /// </summary>
    public struct Reveal
    {
        public Vector3 Seed;
        public Matrix4x4 FinalModel;
        public Vector3 LocalSeed;
        public float Radius;
        public double Time;

        public static Reveal Create(Vector3 seed, Quaternion headRotation, Vector3 headPosition,
                                   IReadOnlyList<Vector3> points, double now)
        {
            Vector3 forward = headRotation * Vector3.back;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.back;
            forward.Normalize();

            Quaternion yaw = Quaternion.Euler(0f, Mathf.Atan2(-forward.x, -forward.z) * Mathf.Rad2Deg, 0f);
            Quaternion flipRdf = Quaternion.Euler(180f, 0f, 0f);
            Matrix4x4 model = Matrix4x4.TRS(
                headPosition + forward * ChoreographyConfig.FinalDistance,
                yaw * flipRdf,
                Vector3.one * ChoreographyConfig.FinalScale);

            Vector3 localSeed = model.inverse.MultiplyPoint(seed);
            float radius = 8f;
            if (points.Count > 0)
            {
                var distances = new List<float>(points.Count);
                foreach (var p in points) distances.Add(Vector3.Distance(p, localSeed));
                distances.Sort();
                int index = Mathf.FloorToInt((points.Count - 1) * 0.985f);
                radius = Mathf.Max(0.35f, distances[Mathf.Clamp(index, 0, distances.Count - 1)]);
            }

            return new Reveal
            {
                Seed = seed,
                FinalModel = model,
                LocalSeed = localSeed,
                Radius = radius,
                Time = now
            };
        }

        public float Progress(double now)
        {
            return Mathf.Clamp01((float)(now - Time) / ChoreographyConfig.RevealSeconds);
        }

        public Vector3 PlacementOffset(float heightCm, float depthCm)
        {
            Vector3 forward = FinalModel.GetColumn(2).normalized;
            return forward * (depthCm * 0.01f) + new Vector3(0f, heightCm * 0.01f, 0f);
        }

        public Matrix4x4 Model(double now, Vector3 offset = default)
        {
            float t = Progress(now);
            float grown = (1f - (1f + 5f * t) * Mathf.Exp(-5f * t)) / (1f - 6f * Mathf.Exp(-5f));
            float scale = 0.027f + 0.973f * grown;

            Matrix4x4 model = FinalModel;
            Vector3 scaledRight = model.GetColumn(0) * scale;
            Vector3 scaledUp = model.GetColumn(1) * scale;
            Vector3 scaledForward = model.GetColumn(2) * scale;
            Vector3 destination = (Vector3)model.GetColumn(3) + offset;
            Vector3 position = Seed + (destination - Seed) * scale;
            Matrix4x4 scaled = Matrix4x4.TRS(position, model.rotation, new Vector3(scale, scale, scale));
            scaled.SetColumn(0, scaledRight);
            scaled.SetColumn(1, scaledUp);
            scaled.SetColumn(2, scaledForward);
            return scaled;
        }
    }
}
