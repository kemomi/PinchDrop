using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SubsystemsImplementation;
using UnityEngine.XR.Hands;
using PinchDrop.Choreography;
using PinchDrop.XR;

namespace PinchDrop.PlatformAdapters.Meta
{
    /// <summary>
    /// Quest hand adapter backed by Unity XR Hands. Thumb-index distance supplies <see cref="PinchGap"/>;
    /// the tracked palm joints supply palm center and normal. A small stable-frame debounce prevents
    /// fingertip jitter from firing repeated pinch/release events.
    /// </summary>
    public class MetaHandTrackingAdapter : IHandTrackingAdapter, IBimanualInput
    {
        private readonly List<XRHandSubsystem> _subsystems = new List<XRHandSubsystem>();
        private XRHandSubsystem _subsystem;
        private Transform _origin;
        private bool _wasPinched;
        private int _pinchStableFrames;
        private int _openStableFrames;
        private bool _preferRight = true;

        public bool IsTracked { get; private set; }
        public PinchHandSide ActiveHandSide { get; private set; } = PinchHandSide.None;
        public bool IsGestureSuppressed { get; private set; }
        public Vector3 PalmCenter { get; private set; }
        public Vector3 PalmNormal { get; private set; } = Vector3.up;
        public float? PinchGap { get; private set; }

        public event Action OnPinch;
        public event Action OnRelease;

        public void BindOrigin(Transform origin) => _origin = origin;

        /// <summary>
        /// External suppression seam for a Meta system gesture or headset menu. The adapter retains its
        /// latest pose but stops feeding application reveal input while suppressed.
        /// </summary>
        public void SetGestureSuppressed(bool suppressed) => IsGestureSuppressed = suppressed;

        public bool Tip(bool right, out Vector3 position, out float gap)
        {
            position = default;
            gap = float.PositiveInfinity;
            if (_subsystem == null || !_subsystem.running || IsGestureSuppressed) return false;
            var hand = right ? _subsystem.rightHand : _subsystem.leftHand;
            if (!hand.isTracked || !TryGetJoint(hand,XRHandJointID.IndexTip,out var index) ||
                !TryGetJoint(hand,XRHandJointID.ThumbTip,out var thumb)) return false;
            gap = Vector3.Distance(index.position,thumb.position);
            position = _origin ? _origin.TransformPoint(index.position) : index.position;
            return true;
        }

        public void Tick()
        {
            RefreshSubsystem();
            IsTracked = false;
            ActiveHandSide = PinchHandSide.None;
            PinchGap = null;

            if (_subsystem == null || !_subsystem.running || IsGestureSuppressed)
                return;

            XRHand hand = ChooseHand(_subsystem.rightHand, _subsystem.leftHand);
            if (!hand.isTracked)
                return;

            IsTracked = true;
            ActiveHandSide = hand.handedness == Handedness.Right ? PinchHandSide.Right : PinchHandSide.Left;
            bool hasThumb = TryGetJoint(hand, XRHandJointID.ThumbTip, out Pose thumbPose);
            bool hasIndex = TryGetJoint(hand, XRHandJointID.IndexTip, out Pose indexPose);
            bool hasPalm = TryBuildPalm(hand, out Vector3 palmCenterLocal, out Vector3 palmNormalLocal);

            Vector3 rootPosition = hand.rootPose.position;
            PalmCenter = _origin != null ? _origin.TransformPoint(hasPalm ? palmCenterLocal : rootPosition) : rootPosition;
            PalmNormal = hasPalm
                ? (_origin != null ? _origin.TransformDirection(palmNormalLocal) : palmNormalLocal)
                : Vector3.up;

            if (!hasThumb || !hasIndex)
                return;

            float gap = Vector3.Distance(thumbPose.position, indexPose.position);
            PinchGap = gap;
            UpdatePinchState(gap);
        }

        private void UpdatePinchState(float gap)
        {
            if (gap <= ChoreographyConfig.PinchIn)
            {
                _openStableFrames = 0;
                _pinchStableFrames++;
                if (!_wasPinched && _pinchStableFrames >= ChoreographyConfig.PinchStableFrames)
                {
                    _wasPinched = true;
                    OnPinch?.Invoke();
                }
                return;
            }

            if (gap >= ChoreographyConfig.PinchOut)
            {
                _pinchStableFrames = 0;
                _openStableFrames++;
                if (_wasPinched && _openStableFrames >= ChoreographyConfig.OpenHandFrames)
                {
                    _wasPinched = false;
                    OnRelease?.Invoke();
                }
                return;
            }

            _pinchStableFrames = 0;
            _openStableFrames = 0;
        }

        private bool TryBuildPalm(XRHand hand, out Vector3 centerLocal, out Vector3 normalLocal)
        {
            centerLocal = Vector3.zero;
            normalLocal = Vector3.up;

            if (!TryGetJoint(hand, XRHandJointID.Wrist, out Pose wristPose)) return false;
            if (!TryGetJoint(hand, XRHandJointID.MiddleProximal, out Pose middlePose)) return false;
            if (!TryGetJoint(hand, XRHandJointID.IndexProximal, out Pose indexPose)) return false;
            if (!TryGetJoint(hand, XRHandJointID.LittleProximal, out Pose littlePose)) return false;

            Vector3 along = middlePose.position - wristPose.position;
            Vector3 radialToUlnar = indexPose.position - littlePose.position;
            Vector3 normal = Vector3.Cross(radialToUlnar, along);
            if (normal.sqrMagnitude < 1e-8f) return false;

            normal.Normalize();
            centerLocal = wristPose.position + along * 0.57f + normal * 0.021f;
            normalLocal = normal;
            return true;
        }

        private void RefreshSubsystem()
        {
            if (_subsystem != null && _subsystem.running)
                return;

            _subsystems.Clear();
            SubsystemManager.GetSubsystems(_subsystems);
            foreach (var candidate in _subsystems)
            {
                if (candidate.running)
                {
                    _subsystem = candidate;
                    return;
                }
            }

            _subsystem = null;
        }

        private XRHand ChooseHand(XRHand right, XRHand left)
        {
            if (_preferRight)
            {
                if (right.isTracked) return right;
                _preferRight = false;
                return left;
            }

            if (left.isTracked) return left;
            _preferRight = true;
            return right;
        }

        private static bool TryGetJoint(XRHand hand, XRHandJointID jointId, out Pose pose)
        {
            XRHandJoint joint = hand.GetJoint(jointId);
            return joint.TryGetPose(out pose);
        }
    }
}
