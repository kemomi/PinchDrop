using System.Collections.Generic;
using UnityEngine;
using PinchDrop.Core;
using PinchDrop.PlatformAdapters.Manual;
using PinchDrop.PlatformAdapters.Meta;
using PinchDrop.Rendering;
using PinchDrop.XR;

namespace PinchDrop.Choreography
{
    /// <summary>
    /// MonoBehaviour bridge between XR adapters and the pure <see cref="ChoreographyController"/>.
    /// Replaces upstream StageRenderer.swift gesture/reveal orchestration.
    /// </summary>
    [RequireComponent(typeof(AppBootstrap))]
    public class RevealController : MonoBehaviour
    {
        [SerializeField] private AppBootstrap bootstrap;
        [SerializeField] private SceneController sceneController;
        [SerializeField] private SplatRendererBridge splatRenderer;

        private ChoreographyController _choreography;
        private PhotoColorSampler _sampler;
        private readonly List<Glow> _glows = new List<Glow>();
        private List<Vector3> _seedPoints = new List<Vector3>();

        public IReadOnlyList<Glow> Glows => _glows;
        public Reveal? ActiveReveal => _choreography?.Reveal;
        public PhotoSurface? ActiveSurface { get; private set; }

        private void Awake()
        {
            bootstrap = bootstrap ?? GetComponent<AppBootstrap>();
            sceneController = sceneController ?? GetComponent<SceneController>();
            splatRenderer = splatRenderer ?? GetComponent<SplatRendererBridge>();
        }

        public void Prepare(Texture2D photo, IReadOnlyList<Vector3> seedPoints)
        {
            _sampler = new PhotoColorSampler(photo);
            _choreography = new ChoreographyController(_sampler);
            _seedPoints = new List<Vector3>(seedPoints);
        }

        private void Update()
        {
            if (_choreography == null) return;

            var hand = ToPinchSample(bootstrap.HandAdapter);
            Camera camera = bootstrap.CameraReference != null ? bootstrap.CameraReference : Camera.main;
            Transform cameraTransform = camera != null ? camera.transform : null;

            bool manualImage = bootstrap.ImageAdapter switch
            {
                ManualForwardImageTrackingAdapter => true,
                QuestImageTrackingAdapter questImage => !questImage.Meta.IsTracked,
                _ => false
            };

            PhonePose? phone = bootstrap.ImageAdapter.IsTracked
                ? PhonePose.FromPose(bootstrap.ImageAdapter.TrackedPose,
                    cameraTransform != null ? cameraTransform.position : Vector3.zero,
                    bootstrap.ImageAdapter.TrackedWidth, bootstrap.ImageAdapter.AnchorId, manualImage, _sampler?.Aspect ?? 1f)
                : null;

            bool gestureControlsVisibility = sceneController == null || !sceneController.DirectProjectionActive;
            if (splatRenderer != null && gestureControlsVisibility)
                splatRenderer.SetWorldVisible(_choreography.Reveal.HasValue);

            _glows.Clear();
            var result = _choreography.Step(hand, phone,
                cameraTransform != null ? cameraTransform.rotation : Quaternion.identity,
                cameraTransform != null ? cameraTransform.position : Vector3.zero,
                _seedPoints, Time.timeAsDouble);
            _glows.AddRange(result);
            ActiveSurface = _choreography.PhotoSurface(phone, Time.timeAsDouble);
            if (phone.HasValue && _glows.Count == 0)
                AddCornerMarkers(phone.Value, _glows);

            if (_choreography.Reveal.HasValue)
            {
                var reveal = _choreography.Reveal.Value;
                bootstrap.SetState(RuntimeState.Revealed);
                if (splatRenderer != null)
                {
                    float heightCm = sceneController?.ActiveScene?.HeightCm ?? 0f;
                    float depthCm = sceneController?.ActiveScene?.DepthCm ?? 0f;
                    Vector3 offset = reveal.PlacementOffset(heightCm, depthCm);
                    splatRenderer.Place(reveal.Model(Time.timeAsDouble, offset));
                    splatRenderer.SetRevealProgress(reveal.Progress(Time.timeAsDouble));
                }
            }
            else if (_choreography.IsTransferring)
                bootstrap.SetState(RuntimeState.Transferring);
            else if (_choreography.HasReceived)
                bootstrap.SetState(RuntimeState.Received);
        }

        private static void AddCornerMarkers(PhonePose phone, List<Glow> glows)
        {
            var corners = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };

            foreach (var uv in corners)
            {
                Vector3 position = phone.SurfacePoint(uv);
                glows.Add(new Glow
                {
                    Center = new Vector4(position.x, position.y, position.z, 0.85f),
                    Radius = 0.001f,
                    Color = new Color32(255, 255, 255, 255),
                    Softness = 0.30f,
                    Lift = 0.12f
                });
            }
        }

        private static PinchSample? ToPinchSample(IHandTrackingAdapter hand)
        {
            if (hand == null || !hand.IsTracked || hand.IsGestureSuppressed) return null;
            return new PinchSample
            {
                Center = hand.PalmCenter,
                Tip = hand.PalmCenter,
                Gap = hand.PinchGap,
                Palm = new PalmPose { Center = hand.PalmCenter, Normal = hand.PalmNormal }
            };
        }

        public void ResetExperience()
        {
            _choreography?.Reset();
            ActiveSurface = null;
            _glows.Clear();
            _seedPoints.Clear();
            _sampler = null;
        }
    }
}
