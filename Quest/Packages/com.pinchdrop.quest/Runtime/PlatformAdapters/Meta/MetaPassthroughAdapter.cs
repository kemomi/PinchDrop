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

        private void ApplyCameraState()
        {
            if (_camera == null)
                return;

            Color background = _camera.backgroundColor;
            if (_enabled)
            {
                _camera.clearFlags = CameraClearFlags.SolidColor;
                background.a = 0f;
            }
            else
            {
                _camera.clearFlags = CameraClearFlags.SolidColor;
                background.a = 1f;
            }
            _camera.backgroundColor = background;

            Type managerType = Type.GetType("UnityEngine.XR.ARFoundation.ARCameraManager, Unity.XR.ARFoundation");
            if (managerType == null)
                return;

            var manager = _camera.GetComponent(managerType);
            if (manager == null)
                return;

            managerType.GetProperty("enabled")?.SetValue(manager, _enabled);
        }
    }
}
