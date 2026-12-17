using System.Collections;
using UnityEngine;

namespace PinchDrop.UI
{
    /// <summary>Places the generated world-space menu in front of the user after XR tracking starts.</summary>
    [DisallowMultipleComponent]
    public class WorldSpaceMenuAnchor : MonoBehaviour
    {
        [SerializeField] private Camera xrCamera;
        [SerializeField] private float distanceMeters = 1.25f;
        [SerializeField] private float verticalOffsetMeters = -0.08f;

        private IEnumerator Start()
        {
            // Allow OpenXR to publish the first tracked head pose before anchoring the panel.
            yield return null;
            yield return null;
            Recenter();
        }

        public void Recenter()
        {
            xrCamera = xrCamera != null ? xrCamera : Camera.main;
            if (xrCamera == null)
                return;

            Transform head = xrCamera.transform;
            transform.SetPositionAndRotation(
                head.position + head.forward * distanceMeters + head.up * verticalOffsetMeters,
                Quaternion.LookRotation(head.forward, head.up));
        }
    }
}
