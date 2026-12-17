using UnityEngine;
using PinchDrop.XR;

namespace PinchDrop.PlatformAdapters.Meta
{
    /// <summary>
    /// Reference-image bridge for Quest. The scene-side AR Foundation/OpenXR polling component calls
    /// <see cref="Observe"/> with the latest tracked pose; this adapter keeps the upstream confirmation
    /// delay and light pose smoothing from PhotoTracking.swift.
    /// </summary>
    public class MetaImageTrackingAdapter : IImageTrackingAdapter
    {
        private const float ConfirmationSeconds = 0.12f;

        private Texture2D _photo;
        private string _sceneId;
        private Vector3 _center;
        private Quaternion _rotation = Quaternion.identity;
        private double _observedAt = double.NegativeInfinity;
        private double _lastSampleTime = double.NegativeInfinity;
        private double _firstObservedAt = double.NegativeInfinity;
        private bool _tracking;

        public bool IsTracked { get; private set; }
        public Pose TrackedPose { get; private set; }
        public float TrackedWidth { get; private set; }
        public string AnchorId => _sceneId;

        public void RegisterReference(Texture2D photo, float physicalWidthMeters, string sceneId)
        {
            _photo = photo;
            _sceneId = sceneId;
            TrackedWidth = physicalWidthMeters;
            Clear();
        }

        /// <summary>Called by the platform polling bridge after a tracked reference image observation.</summary>
        public void Observe(Pose pose, float physicalWidthMeters, string sceneId, double sampleTime, double now)
        {
            if (physicalWidthMeters <= 0f || float.IsInfinity(physicalWidthMeters))
            {
                Clear();
                return;
            }

            bool relocated = _sceneId != sceneId
                             || Vector3.Distance(_center, pose.position) > 0.08f
                             || Quaternion.Angle(_rotation, pose.rotation) > 25f;

            if (relocated || double.IsNegativeInfinity(_lastSampleTime))
            {
                _center = pose.position;
                _rotation = pose.rotation;
                TrackedWidth = physicalWidthMeters;
            }
            else
            {
                float dt = Mathf.Max(0f, (float)(sampleTime - _lastSampleTime));
                float positionAlpha = Vector3.Distance(_center, pose.position) > 0.012f ? 1f : 1f - Mathf.Exp(-dt / 0.035f);
                float widthAlpha = 1f - Mathf.Exp(-dt / 0.10f);
                _center = Vector3.Lerp(_center, pose.position, positionAlpha);
                _rotation = Quaternion.Slerp(_rotation, pose.rotation, positionAlpha);
                TrackedWidth = Mathf.Lerp(TrackedWidth, physicalWidthMeters, widthAlpha);
            }

            if (!_tracking)
            {
                // Start the confirmation window on the first observation of a new tracking session.
                _tracking = true;
                _firstObservedAt = now;
            }

            _sceneId = sceneId;
            _lastSampleTime = sampleTime;
            _observedAt = now;
            TrackedPose = new Pose(_center, _rotation);
            IsTracked = now - _firstObservedAt >= ConfirmationSeconds;
        }

        public void Clear()
        {
            IsTracked = false;
            _tracking = false;
            _firstObservedAt = double.NegativeInfinity;
            TrackedPose = Pose.identity;
            _center = Vector3.zero;
            _rotation = Quaternion.identity;
            _observedAt = double.NegativeInfinity;
            _lastSampleTime = double.NegativeInfinity;
        }

        public void Tick()
        {
            if (double.IsNegativeInfinity(_observedAt))
                return;

            // Drop tracking when observations stop arriving (occluded or scene reference lost).
            if (Time.timeAsDouble - _observedAt > 0.35)
            {
                IsTracked = false;
                _tracking = false;
                _firstObservedAt = double.NegativeInfinity;
                return;
            }

            IsTracked = Time.timeAsDouble - _firstObservedAt >= ConfirmationSeconds;
        }
    }
}
