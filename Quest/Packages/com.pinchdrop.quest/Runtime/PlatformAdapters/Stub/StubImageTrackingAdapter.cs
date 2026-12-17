using UnityEngine;
using PinchDrop.XR;

namespace PinchDrop.PlatformAdapters.Stub
{
    /// <summary>No-op image adapter. Manual placement is the supported fallback on this path.</summary>
    public class StubImageTrackingAdapter : IImageTrackingAdapter
    {
        private string _sceneId;

        public bool IsTracked { get; private set; }
        public Pose TrackedPose { get; private set; }
        public float TrackedWidth { get; private set; }
        public string AnchorId => _sceneId;

        public void RegisterReference(Texture2D photo, float physicalWidthMeters, string sceneId)
        {
            _sceneId = sceneId;
            TrackedWidth = physicalWidthMeters;
        }

        public void Clear() => IsTracked = false;

        public void Tick() { }

        public void PlaceManually(Pose pose, float width)
        {
            IsTracked = true;
            TrackedPose = pose;
            TrackedWidth = width;
        }
    }
}
