using UnityEngine;
using PinchDrop.PlatformAdapters.Meta;

namespace PinchDrop.XR
{
    /// <summary>
    /// Optional scene-object bindings for vendor adapters. Core choreography keeps using the interfaces;
    /// these helpers only cast to the concrete Meta implementation when it is active.
    /// </summary>
    public static class AdapterBindings
    {
        public static void BindHandOrigin(IHandTrackingAdapter adapter, Transform origin)
        {
            if (adapter is MetaHandTrackingAdapter meta)
                meta.BindOrigin(origin);
        }

        public static void BindPassthroughCamera(IPassthroughAdapter adapter, Camera camera)
        {
            if (adapter is MetaPassthroughAdapter meta)
                meta.CameraReference = camera;
        }
    }
}
