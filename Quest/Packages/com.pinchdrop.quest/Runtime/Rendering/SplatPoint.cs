using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>One Gaussian splat in Unity space. Port of upstream SplatPoint layout.</summary>
    public struct SplatPoint
    {
        public Vector3 Position;
        public Color32 Color;
        public float Opacity;
        public Vector2 PhotoUV; // zero for generated background or external scenes
        public Vector3 Scale;
        public Quaternion Rotation;

        public static SplatPoint Create(Vector3 position, Color32 color, float opacity, Vector3 scale, Quaternion rotation)
        {
            return new SplatPoint
            {
                Position = position,
                Color = color,
                Opacity = opacity,
                Scale = scale,
                Rotation = rotation
            };
        }
    }
}
