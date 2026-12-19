using UnityEngine;

namespace PinchDrop.XR
{
    /// <summary>One continuous grip zoom. Inputs are in world axes relative to the tracked head.</summary>
    public sealed class GripZoomGesture
    {
        public const float MinimumScale = .45f;
        public const float MaximumScale = 2.25f;
        public const float DeadZone = .015f;
        public const float MetresPerDoubling = .25f;

        private Vector3 _origin, _forward;
        private float _initialScale;
        public bool Active { get; private set; }

        public bool Begin(Vector3 handFromHead, Vector3 viewForward, float currentScale)
        {
            End();
            Vector3 horizontal = Vector3.ProjectOnPlane(viewForward, Vector3.up);
            if (!Finite(handFromHead) || !Finite(horizontal) ||
                !float.IsFinite(currentScale) || horizontal.sqrMagnitude < .01f) return false;
            _origin = handFromHead;
            _forward = horizontal.normalized;
            _initialScale = Mathf.Clamp(currentScale, MinimumScale, MaximumScale);
            Active = true;
            return true;
        }

        public bool TryScale(Vector3 handFromHead, out float scale)
        {
            scale = _initialScale;
            if (!Active || !Finite(handFromHead)) return false;
            float movement = Vector3.Dot(handFromHead - _origin, _forward);
            float usable = Mathf.Sign(movement) * Mathf.Max(0f, Mathf.Abs(movement) - DeadZone);
            scale = Mathf.Clamp(_initialScale * Mathf.Pow(2f, usable / MetresPerDoubling),
                MinimumScale, MaximumScale);
            return true;
        }

        public void End() => Active = false;

        private static bool Finite(Vector3 p) =>
            float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);
    }
}
