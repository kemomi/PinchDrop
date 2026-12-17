using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using PinchDrop.Core;
using PinchDrop.PlatformAdapters.Meta;

namespace PinchDrop.XR
{
    /// <summary>
    /// Reflection bridge from an AR Foundation ARTrackedImageManager to
    /// <see cref="MetaImageTrackingAdapter"/>. The runtime asmdef does not reference the AR Foundation
    /// assembly; the manager component and its trackables are resolved by property names at runtime.
    /// <see cref="ManualForwardImageTrackingAdapter"/> remains the preview fallback when no tracked
    /// reference-image provider is present.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrackedImagePoller : MonoBehaviour
    {
        [SerializeField] private AppBootstrap bootstrap;
        [SerializeField] private Camera sceneCamera;

        private Component _manager;
        private PropertyInfo _trackablesProperty;

        private const string ManagerTypeName =
            "UnityEngine.XR.ARFoundation.ARTrackedImageManager, Unity.XR.ARFoundation";

        private void Awake()
        {
            bootstrap = bootstrap ?? GetComponent<AppBootstrap>();
            sceneCamera = sceneCamera ?? Camera.main;
            ResolveManager();
        }

        private void ResolveManager()
        {
            Type managerType = Type.GetType(ManagerTypeName);
            if (managerType == null)
                return;

            _manager = GetComponent(managerType);
            if (_manager == null && sceneCamera != null)
                _manager = sceneCamera.GetComponent(managerType);

            if (_manager != null)
            {
                _trackablesProperty = managerType.GetProperty("trackedImages")
                    ?? managerType.GetProperty("trackables");
            }
        }

        private void Update()
        {
            if (_manager == null || _trackablesProperty == null || bootstrap == null)
                return;

            MetaImageTrackingAdapter meta = null;
            if (bootstrap.ImageAdapter is QuestImageTrackingAdapter questImage)
                meta = questImage.Meta;
            else if (bootstrap.ImageAdapter is MetaImageTrackingAdapter directMeta)
                meta = directMeta;

            if (meta == null)
                return;

            if (_trackablesProperty.GetValue(_manager) is IEnumerable trackables)
            {
                double now = Time.timeAsDouble;
                foreach (var trackable in trackables)
                {
                    if (trackable == null)
                        continue;

                    Pose pose = ReadPose(trackable);
                    Vector2 size = ReadSize(trackable);
                    string sceneId = ReadReferenceName(trackable);
                    if (size.x > 0f)
                        meta.Observe(pose, size.x, sceneId, now, now);
                }
            }
        }

        private static Pose ReadPose(object trackable)
        {
            PropertyInfo property = trackable.GetType().GetProperty("pose");
            return property != null && property.GetValue(trackable) is Pose pose ? pose : Pose.identity;
        }

        private static Vector2 ReadSize(object trackable)
        {
            PropertyInfo property = trackable.GetType().GetProperty("size");
            return property != null && property.GetValue(trackable) is Vector2 size ? size : Vector2.zero;
        }

        private static string ReadReferenceName(object trackable)
        {
            PropertyInfo referenceProperty = trackable.GetType().GetProperty("referenceImage");
            if (referenceProperty?.GetValue(trackable) is object reference)
            {
                PropertyInfo nameProperty = reference.GetType().GetProperty("name");
                if (nameProperty?.GetValue(reference) is string name)
                    return name;
            }

            return string.Empty;
        }
    }
}
