using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;
using PinchDrop.Choreography;
using PinchDrop.Core;
using PinchDrop.XR;

namespace PinchDrop.UI
{
    /// <summary>
    /// Head-gaze pointer for the generated scene. A ray from the camera centre is raycast against the
    /// glass panel's <see cref="GraphicRaycaster"/>; clicking is driven by the controller trigger or by
    /// the hand pinch gesture reported by <see cref="AppBootstrap.HandAdapter"/>.
    ///
    /// This exists because the XR Interaction Toolkit ray interactors need an authored input-actions
    /// asset that the generated scene does not have. If an XRI rig with a ray interactor is present,
    /// disable this component and use the rig instead.
    /// </summary>
    [DisallowMultipleComponent]
    public class GazePointer : MonoBehaviour
    {
        [SerializeField] private Camera gazeCamera;
        [SerializeField] private AppBootstrap bootstrap;
        [SerializeField] private GraphicRaycaster raycaster;
        [SerializeField] private float maxDistance = 3f;
        [SerializeField] private bool clickOnTrigger = true;
        [SerializeField] private bool clickOnPinch = true;

        private readonly List<RaycastResult> _hits = new List<RaycastResult>();
        private PointerEventData _eventData;
        private bool _triggerHeld;
        private bool _pinchHeld;

        private void Awake()
        {
            gazeCamera = gazeCamera ?? Camera.main;
            bootstrap = bootstrap ?? GetComponent<AppBootstrap>();
            if (raycaster == null)
                raycaster = FindFirstObjectByType<GraphicRaycaster>();
        }

        private void Update()
        {
            if (gazeCamera == null || raycaster == null)
                return;

            if (EventSystem.current == null)
                return;

            _eventData ??= new PointerEventData(EventSystem.current)
            {
                position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
            };

            _hits.Clear();
            raycaster.Raycast(_eventData, _hits);

            GameObject target = null;
            foreach (RaycastResult hit in _hits)
            {
                if (hit.distance > maxDistance)
                    continue;
                if (IsUnderButton(hit.gameObject))
                {
                    target = hit.gameObject;
                    break;
                }
            }

            if (target == null)
            {
                _triggerHeld = false;
                _pinchHeld = false;
                return;
            }

            bool clicked = false;
            if (clickOnTrigger)
            {
                bool trigger = ReadTrigger();
                if (trigger && !_triggerHeld)
                    clicked = true;
                _triggerHeld = trigger;
            }

            if (!clicked && clickOnPinch)
            {
                bool pinched = IsPinched();
                if (pinched && !_pinchHeld)
                    clicked = true;
                _pinchHeld = pinched;
            }

            if (clicked)
                target.GetComponentInParent<Button>()?.onClick.Invoke();
        }

        private static bool IsUnderButton(GameObject target)
        {
            return target.GetComponentInParent<Button>() != null;
        }

        private static bool ReadTrigger()
        {
            var devices = new List<InputDevice>();
            InputDevices.GetDevicesAtXRNode(XRNode.RightHand, devices);
            InputDevices.GetDevicesAtXRNode(XRNode.LeftHand, devices);

            foreach (InputDevice device in devices)
            {
                if (!device.isValid)
                    continue;
                if (device.TryGetFeatureValue(CommonUsages.triggerButton, out bool pressed) && pressed)
                    return true;
                if (device.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary) && primary)
                    return true;
            }

            return false;
        }

        private bool IsPinched()
        {
            IHandTrackingAdapter hand = bootstrap != null ? bootstrap.HandAdapter : null;
            if (hand == null || !hand.IsTracked || hand.IsGestureSuppressed)
                return false;
            if (!hand.PinchGap.HasValue)
                return false;
            return hand.PinchGap.Value <= ChoreographyConfig.PinchIn;
        }
    }
}
