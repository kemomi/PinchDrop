using UnityEngine;

namespace PinchDrop.Choreography
{
    /// <summary>Tracked phone photo pose. Port of upstream PhonePose.</summary>
    public struct PhonePose
    {
        public Vector3 Center;
        public Vector3 Right;
        public Vector3 Up;
        public Vector3 Normal;
        public float Width;
        public float Aspect;
        public string AnchorId;

        public static PhonePose FromPose(Pose pose, Vector3 head, float width, string anchorId, bool manual = false, float aspect = 1f)
        {
            Vector3 right = pose.rotation * Vector3.right;
            Vector3 up = manual ? pose.rotation * Vector3.up : Vector3.Cross(right, pose.rotation * Vector3.forward);
            Vector3 outward = Vector3.Normalize(Vector3.Cross(right, up));
            Vector3 normal = Vector3.Dot(outward, head - pose.position) >= 0f ? outward : -outward;
            return new PhonePose
            {
                Center = pose.position,
                Right = right.normalized,
                Up = up.normalized,
                Normal = normal.normalized,
                Width = width,
                Aspect = Mathf.Max(0.001f, aspect),
                AnchorId = anchorId
            };
        }

        public Vector3 SurfacePoint(Vector2 uv)
        {
            float halfHeight = Width * 0.5f / Aspect;
            return Center
                   + Right * ((uv.x - 0.5f) * Width)
                   + Up * ((0.5f - uv.y) * halfHeight)
                   + Normal * ChoreographyConfig.SourceLift;
        }
    }

    public struct PalmPose
    {
        public Vector3 Center;
        public Vector3 Normal;
    }

    public struct PinchSample
    {
        public Vector3 Center;
        public Vector3 Tip;
        public float? Gap;
        public PalmPose? Palm;
    }
}
