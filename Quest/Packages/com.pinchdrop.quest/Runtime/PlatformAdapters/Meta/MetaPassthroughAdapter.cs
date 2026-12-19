using System;
using UnityEngine;
using PinchDrop.XR;

namespace PinchDrop.PlatformAdapters.Meta
{
    /// <summary>
    /// Quest passthrough bridge. Unity OpenXR: Meta exposes passthrough through the AR Foundation camera
    /// subsystem; this adapter keeps the camera background transparent and toggles the AR camera manager
    /// without taking a hard compile dependency on AR Foundation.
    /// </summary>
    public class MetaPassthroughAdapter : IPassthroughAdapter
    {
        private Camera _camera;
        private bool _enabled;

        public bool Supported => true;

        public Camera CameraReference
        {
            set => _camera = value;
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            ApplyCameraState();
        }

        public void Tick()
        {
            if (_camera == null)
                _camera = Camera.main;
            ApplyCameraState();
        }

        readonly System.Collections.Generic.List<UnityEngine.XR.ARSubsystems.XRCameraSubsystem> cameras = new();
        UnityEngine.XR.ARSubsystems.XRCameraSubsystem active;
        private void ApplyCameraState()
        {
            if (!_camera) return;
            if (_enabled && active == null)
            {
                SubsystemManager.GetSubsystems(cameras);
                if (cameras.Count > 0) active = cameras[0];
            }
            if (active != null && active.running != _enabled)
            {
                if (_enabled) active.Start(); else active.Stop();
                Debug.Log("[PinchDrop] Passthrough running=" + active.running);
            }
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = _enabled && active != null && active.running ?
                Color.clear : new Color(.035f,.065f,.14f,1);
        }
    }
}
