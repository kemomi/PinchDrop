using System;
using UnityEngine;

namespace PinchDrop.XR
{
    /// <summary>
    /// Reference-image tracking for the phone photo. Replaces upstream ARKit image anchoring.
    /// When the runtime cannot track images, implementations fall back to manual placement.
    /// </summary>
    public interface IImageTrackingAdapter
    {
        bool IsTracked { get; }

        Pose TrackedPose { get; }

        /// <summary>Measured photo width in meters.</summary>
        float TrackedWidth { get; }

        /// <summary>Scene/reference id supplied by the active scene manifest.</summary>
        string AnchorId { get; }

        void RegisterReference(Texture2D photo, float physicalWidthMeters, string sceneId);
        void Clear();
        void Tick();
    }
}
