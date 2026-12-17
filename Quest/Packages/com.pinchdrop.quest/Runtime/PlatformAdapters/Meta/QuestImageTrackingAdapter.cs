using UnityEngine;
using PinchDrop.PlatformAdapters.Manual;
using PinchDrop.XR;

namespace PinchDrop.PlatformAdapters.Meta
{
    /// <summary>
    /// Quest image-tracking composition. The Meta adapter receives AR Foundation/OpenXR observations
    /// through <see cref="TrackedImagePoller"/>; the manual adapter keeps a camera-forward fallback
    /// pose while no tracked reference provider has supplied an observation.
    /// </summary>
    public class QuestImageTrackingAdapter : IImageTrackingAdapter
    {
        private readonly MetaImageTrackingAdapter _meta = new MetaImageTrackingAdapter();
        private readonly ManualForwardImageTrackingAdapter _manual = new ManualForwardImageTrackingAdapter();

        public MetaImageTrackingAdapter Meta => _meta;

        public bool IsTracked => _meta.IsTracked || _manual.IsTracked;

        public Pose TrackedPose => _meta.IsTracked ? _meta.TrackedPose : _manual.TrackedPose;

        public float TrackedWidth => _meta.IsTracked ? _meta.TrackedWidth : _manual.TrackedWidth;

        public string AnchorId => _meta.IsTracked ? _meta.AnchorId : _manual.AnchorId;

        public void BindCamera(Camera camera) => _manual.CameraReference = camera;

        public void RegisterReference(Texture2D photo, float physicalWidthMeters, string sceneId)
        {
            _meta.RegisterReference(photo, physicalWidthMeters, sceneId);
            _manual.RegisterReference(photo, physicalWidthMeters, sceneId);
        }

        public void Clear()
        {
            _meta.Clear();
            _manual.Clear();
        }

        public void Tick()
        {
            _meta.Tick();
            _manual.Tick();
        }
    }
}
