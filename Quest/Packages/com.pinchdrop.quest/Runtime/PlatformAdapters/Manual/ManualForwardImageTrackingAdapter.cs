using UnityEngine;
using PinchDrop.XR;

namespace PinchDrop.PlatformAdapters.Manual
{
    /// <summary>
    /// Development fallback for headsets without a confirmed reference-image provider. It keeps a
    /// phone-photo pose in front of the Main Camera so the pinch/reveal state machine can run.
    /// Replace this with the platform image-tracking polling bridge when a tracked reference pose
    /// is available; the choreography seam in `PinchDrop.Choreography` does not change.
    /// </summary>
    public class ManualForwardImageTrackingAdapter : IImageTrackingAdapter
    {
        private const float PhoneDistanceMeters = 0.35f;

        private string _anchorId;
        private float _physicalWidthMeters;
        private Camera _camera;

        public bool IsTracked { get; private set; }
        public Pose TrackedPose { get; private set; }
        public float TrackedWidth { get; private set; }
        public string AnchorId => _anchorId;
        public Camera CameraReference { set => _camera = value; }

        public void RegisterReference(Texture2D photo, float physicalWidthMeters, string sceneId)
        {
            _anchorId = sceneId;
            _physicalWidthMeters = physicalWidthMeters;
            TrackedWidth = physicalWidthMeters;
            Clear();
        }

        public void Tick()
        {
            _camera ??= Camera.main;
            if (_camera == null)
            {
                Clear();
                return;
            }

            Transform camera = _camera.transform;
            Vector3 forward = camera.rotation * Vector3.forward;
            Vector3 position = camera.position + forward * PhoneDistanceMeters;
            TrackedPose = new Pose(position, camera.rotation);
            TrackedWidth = _physicalWidthMeters;
            IsTracked = true;
        }

        public void Clear()
        {
            IsTracked = false;
            TrackedPose = Pose.identity;
            TrackedWidth = _physicalWidthMeters;
        }
    }
}
