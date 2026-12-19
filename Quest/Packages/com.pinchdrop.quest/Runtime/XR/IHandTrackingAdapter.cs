using System;
using UnityEngine;

namespace PinchDrop.XR
{
    public interface IBimanualInput
    {
        bool Tip(bool right, out UnityEngine.Vector3 position, out float gap);
    }
    public enum PinchHandSide
    {
        None,
        Right,
        Left
    }

    /// <summary>
    /// Abstraction over hand joints and the pinch gesture. Vendor implementations live under
    /// Runtime/PlatformAdapters; core choreography only depends on this interface.
    /// </summary>
    public interface IHandTrackingAdapter
    {
        bool IsTracked { get; }

        /// <summary>Which tracked hand currently drives the reveal gesture.</summary>
        PinchHandSide ActiveHandSide { get; }

        /// <summary>True when a headset/system gesture should temporarily suppress application input.</summary>
        bool IsGestureSuppressed { get; }

        /// <summary>Palm center in world space.</summary>
        Vector3 PalmCenter { get; }

        /// <summary>Palm normal in world space.</summary>
        Vector3 PalmNormal { get; }

        /// <summary>Thumb-index gap in meters; null when briefly occluded.</summary>
        float? PinchGap { get; }

        event Action OnPinch;
        event Action OnRelease;

        void Tick();
    }
}
