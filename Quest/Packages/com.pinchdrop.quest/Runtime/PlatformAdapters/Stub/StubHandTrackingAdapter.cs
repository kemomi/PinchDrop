using System;
using UnityEngine;
using PinchDrop.XR;

namespace PinchDrop.PlatformAdapters.Stub
{
    /// <summary>No-op hand adapter used when hand tracking is unavailable or in desktop preview.</summary>
    public class StubHandTrackingAdapter : IHandTrackingAdapter
    {
        public bool IsTracked { get; private set; }
        public PinchHandSide ActiveHandSide { get; private set; } = PinchHandSide.None;
        public bool IsGestureSuppressed { get; private set; }
        public Vector3 PalmCenter { get; private set; }
        public Vector3 PalmNormal { get; private set; } = Vector3.up;
        public float? PinchGap { get; private set; }

        public event Action OnPinch;
        public event Action OnRelease;

        public void Tick() { }

        public void SimulatePinch(Vector3 center, Vector3 normal, float gap)
        {
            IsTracked = true;
            ActiveHandSide = PinchHandSide.Right;
            PalmCenter = center;
            PalmNormal = normal;
            PinchGap = gap;
        }

        public void SetGestureSuppressed(bool suppressed) => IsGestureSuppressed = suppressed;

        public void RaisePinch() => OnPinch?.Invoke();
        public void RaiseRelease() => OnRelease?.Invoke();
    }
}
