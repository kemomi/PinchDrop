using UnityEngine;

namespace PinchDrop.Choreography
{
    /// <summary>One visible particle/glow sample produced by the reveal choreography.</summary>
    public struct Glow
    {
        public Vector4 Center; // xyz world position, w opacity.
        public float Radius;   // meters.
        public Color32 Color;
        public float Softness;
        public float Lift;
        public Vector3 Motion; // Normalized world-space travel direction for trails/streaks.
    }
}
