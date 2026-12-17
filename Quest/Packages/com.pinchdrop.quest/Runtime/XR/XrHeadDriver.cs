using UnityEngine;
using UnityEngine.XR;

namespace PinchDrop.XR
{
    /// <summary>
    /// Minimal head-tracking driver for the OpenXR/Quest camera.
    ///
    /// The XR Interaction Toolkit rig normally drives the camera through TrackedPoseDriver and the
    /// Input System actions asset, which requires a hand-authored asset in the Editor. This component
    /// uses the legacy <see cref="InputTracking"/> node poses instead, so the generated Main scene
    /// gets working head tracking on Quest without extra scene wiring or input actions.
    ///
    /// It is intentionally additive: when a TrackedPoseDriver (or an XR Origin rig) already moves the
    /// camera, disable this component; nothing in PinchDrop depends on it.
    /// </summary>
    [DisallowMultipleComponent]
    public class XrHeadDriver : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [SerializeField] private bool applyPosition = true;
        [SerializeField] private bool applyRotation = true;
        [SerializeField] private bool recenterOnStart = true;

        private bool _recentered;

        private void Awake()
        {
            if (head == null)
            {
                Camera main = GetComponent<Camera>();
                if (main == null)
                    main = GetComponentInChildren<Camera>();
                head = main != null ? main.transform : transform;
            }
        }

        private void OnEnable()
        {
            _recentered = false;
            if (recenterOnStart)
                TryRecenter();
        }

        private void Update()
        {
            if (head == null)
                return;

            if (!_recentered && recenterOnStart)
                TryRecenter();

            InputDevice headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!headDevice.isValid)
                return;

            if (applyPosition && headDevice.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 position))
                head.localPosition = position;

            if (applyRotation && headDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation))
                head.localRotation = rotation;
        }

        private void TryRecenter()
        {
            bool recentered = false;

            var subsystems = new System.Collections.Generic.List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (XRInputSubsystem subsystem in subsystems)
            {
                if (subsystem != null && subsystem.running)
                {
                    subsystem.TryRecenter();
                    recentered = true;
                }
            }

            _recentered = recentered || XRSettings.isDeviceActive;
        }
    }
}
