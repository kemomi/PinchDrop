using System;
using System.Collections;
using System.IO;
using UnityEngine;
using PinchDrop.Choreography;
using PinchDrop.PlatformAdapters.Manual;
using PinchDrop.PlatformAdapters.Meta;
using PinchDrop.XR;

namespace PinchDrop.Core
{
    /// <summary>
    /// Root MonoBehaviour. Owns the scene library, runtime state and XR adapter wiring.
    /// Replaces upstream PinchspaceApp.swift / StageSession.swift session lifecycle.
    /// </summary>
    public class AppBootstrap : MonoBehaviour
    {
        [Header("Runtime")]
        [SerializeField] private RuntimeState state = RuntimeState.Idle;
        [SerializeField] private Transform xrOrigin;
        [SerializeField] private Camera xrCamera;

        public SceneLibrary Library { get; private set; }
        public RuntimeState State => state;

        public IHandTrackingAdapter HandAdapter { get; private set; }
        public IImageTrackingAdapter ImageAdapter { get; private set; }
        public IPassthroughAdapter PassthroughAdapter { get; private set; }
        public Camera CameraReference => xrCamera;

        public event Action<RuntimeState> StateChanged;
        public event Action LibraryReady;

        private RevealController _reveal;
        private SceneController _scene;

        private void Awake()
        {
            Library = new SceneLibrary();
            StartCoroutine(LoadLibrary());
            PlatformProbe.Probe(out var hand, out var image, out var passthrough);
            HandAdapter = hand;
            ImageAdapter = image;
            PassthroughAdapter = passthrough;

            AdapterBindings.BindHandOrigin(HandAdapter, xrOrigin);
            AdapterBindings.BindPassthroughCamera(PassthroughAdapter, xrCamera);
            if (ImageAdapter is ManualForwardImageTrackingAdapter manualImage)
                manualImage.CameraReference = xrCamera;
            else if (ImageAdapter is QuestImageTrackingAdapter questImage)
                questImage.BindCamera(xrCamera);
            PassthroughAdapter?.SetEnabled(PassthroughAdapter?.Supported ?? false);
            _reveal = GetComponent<RevealController>();
            _scene = GetComponent<SceneController>();
        }

        private IEnumerator LoadLibrary()
        {
            string manifestPath = Path.Combine(Application.streamingAssetsPath, SceneLibrary.SceneFolder, "Scenes.json");
            byte[] manifestBytes = null;
            yield return StreamingAssetLoader.LoadBytes(manifestPath, data => manifestBytes = data);
            Library.LoadFromBytes(manifestBytes);
            LibraryReady?.Invoke();
        }

        private void Update()
        {
            HandAdapter?.Tick();
            ImageAdapter?.Tick();
            PassthroughAdapter?.Tick();
        }

        public void SetState(RuntimeState next)
        {
            if (state == next) return;
            state = next;
            StateChanged?.Invoke(state);
        }

        public void ResetExperience()
        {
            ImageAdapter?.Clear();
            _scene?.ResetExperience();
            _reveal?.ResetExperience();
            SetState(RuntimeState.Idle);
        }
    }
}
