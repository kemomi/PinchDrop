using UnityEngine;

using UnityEngine.UI;
using UnityEngine.XR;
using PinchDrop.Core;
using PinchDrop.Choreography;

namespace PinchDrop.UI
{
    public class GazePointer : MonoBehaviour
    {
        [SerializeField] Camera gazeCamera;
        [SerializeField] AppBootstrap bootstrap;
        [SerializeField] RectTransform panel;
        [SerializeField] Material rayMaterial;
        [SerializeField] Button choose;
        [SerializeField] GalleryPhotoImporter gallery;
        Button[] buttons;
        bool held;
        bool menuHeld;
        bool projected;
        WorldSpaceMenuAnchor anchor;
        readonly Pointer[] hands = { new Pointer(XRNode.LeftHand), new Pointer(XRNode.RightHand) };

        class Pointer
        {
            public readonly XRNode node;
            public LineRenderer line;
            public bool tracking;
            public Pointer(XRNode node) => this.node = node;
        }

        float span, initialScale;
        bool passthrough;
        SceneMenuController controls;
        Texture2D glass;
        Sprite surface;

        void StylePanel()
        {
            controls = bootstrap.GetComponent<SceneMenuController>();
            foreach(var child in panel.GetComponentsInChildren<Transform>(true))child.gameObject.layer=5;
            panel.sizeDelta = new Vector2(440,535);
            glass = new Texture2D(256,256,TextureFormat.RGBA32,false);
            glass.wrapMode = TextureWrapMode.Clamp;
            for (int y=0;y<256;y++)
            for (int x=0;x<256;x++)
            {
                float edge = 21 - new Vector2(Mathf.Max(0,Mathf.Abs(x-127.5f)-106),
                    Mathf.Max(0,Mathf.Abs(y-127.5f)-106)).magnitude;
                var c = Color.Lerp(new Color(.15f,.75f,.95f),new Color(.9f,.36f,.85f),x/255f);
                c *= .32f+.32f*y/255f;
                c = Color.Lerp(c,Color.white,Mathf.Clamp01(1-edge/3)*.72f);
                c.a = Mathf.Clamp01(edge)*.88f;
                glass.SetPixel(x,y,c);
            }
            glass.Apply(false,true);
            surface = Sprite.Create(glass,new Rect(0,0,256,256),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(23,23,23,23));
            var bg = panel.GetComponent<Image>();
            bg.sprite = surface;
            bg.color = Color.white;
            var toggle = Instantiate(choose,panel);
            toggle.name = "Passthrough";
            var rect = (RectTransform)toggle.transform;
            rect.sizeDelta = new Vector2(360,48);
            rect.anchoredPosition = new Vector2(0,-332);
            var label = toggle.GetComponentInChildren<Text>();
            label.text = "透视  /  Mixed Reality";
            toggle.onClick = new Button.ButtonClickedEvent();
            toggle.onClick.AddListener(() => {
                passthrough = !passthrough;
                bootstrap.PassthroughAdapter?.SetEnabled(passthrough);
                label.text = passthrough ? "蓝色背景  /  Studio" : "透视  /  Mixed Reality";
            });
            var liveButton = Instantiate(toggle,panel);
            liveButton.name = "PinchDrop Live";
            var liveRect = (RectTransform)liveButton.transform;
            liveRect.anchoredPosition = new Vector2(0,-390);
            liveRect.sizeDelta = new Vector2(390,80);
            liveLabel = liveButton.GetComponentInChildren<Text>();
            liveLabel.resizeTextForBestFit = true;
            liveLabel.resizeTextMinSize = 12;
            liveLabel.resizeTextMaxSize = 23;
            liveLabel.text = "iPhone  ·  Live";
            liveButton.onClick = new Button.ButtonClickedEvent();
            liveButton.onClick.AddListener(()=>ToggleLive(""));
            foreach (var button in panel.GetComponentsInChildren<Button>())
            {
                button.image.sprite = surface;
                button.image.type = Image.Type.Sliced;
            }
        }

        Text liveLabel;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject session;
        Camera liveCamera;
        RenderTexture liveTarget;
        Texture2D liveImage;
        float nextPoll;
        void StopLive()
        {
            if(session==null)return;
            session.Call("stopLive");
            session.Dispose();
            session=null;
            if(liveLabel)liveLabel.text="iPhone  ·  Live";
            if(liveCamera)Destroy(liveCamera.gameObject);
            if(liveTarget)Destroy(liveTarget);
            if(liveImage)Destroy(liveImage);
        }
        void OnApplicationPause(bool paused) { if(paused)StopLive(); }
        void Update()
        {
            if(session==null || Time.unscaledTime<nextPoll)return;
            nextPoll=Time.unscaledTime+.09f;
            bool demand=session.Call<bool>("liveDemand",gallery.State.ToString(),gallery.Busy);
            if(!gallery.Busy)
            {
                var bytes=session.Call<byte[]>("takeLivePhoto");
                if(bytes!=null)gallery.ImportLive(bytes);
                else {
                    string key=session.Call<string>("takeLiveCommand");
                    if(key!=null)controls.PhotoShortcut(key);
                }
            }
            if(!demand || gallery.State!=GalleryImportState.Ready)return;
            liveCamera.transform.SetPositionAndRotation(gazeCamera.transform.position,gazeCamera.transform.rotation);
            var previous=RenderTexture.active;
            try {
                liveCamera.Render();
                RenderTexture.active=liveTarget;
                liveImage.ReadPixels(new Rect(0,0,800,600),0,0,false);
                session.Call("publishLive",(object)liveImage.EncodeToJPG(82));
            } finally { RenderTexture.active=previous; }
        }
#endif
        [UnityEngine.Scripting.Preserve]
        public void ToggleLive(string unused)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(session!=null){ StopLive(); return; }
            try {
                using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                session=unity.GetStatic<AndroidJavaObject>("currentActivity");
                liveLabel.text=session.Call<string>("startLive");
                liveCamera=new GameObject("Live projection").AddComponent<Camera>();
                liveCamera.enabled=false;
                liveCamera.stereoTargetEye=StereoTargetEyeMask.None;
                liveCamera.fieldOfView=58;
                liveCamera.aspect=4f/3;
                liveCamera.clearFlags=CameraClearFlags.SolidColor;
                liveCamera.backgroundColor=new Color(.035f,.065f,.14f);
                liveCamera.cullingMask=~(1<<panel.gameObject.layer);
                if(panel.gameObject.layer==0)liveCamera.cullingMask=~(1<<5);
                liveTarget=new RenderTexture(800,600,16);
                liveCamera.targetTexture=liveTarget;
                liveImage=new Texture2D(800,600,TextureFormat.RGB24,false);
            } catch(AndroidJavaException ex){
                StopLive();
                liveLabel.text="Live unavailable";
                Debug.LogException(ex);
            }
#endif
        }

        void Start()
        {
            anchor = GetComponent<WorldSpaceMenuAnchor>();
            StylePanel();
            buttons = panel.GetComponentsInChildren<Button>();
            foreach (var hand in hands)
            {
                var line = new GameObject(hand.node + " Ray").AddComponent<LineRenderer>();
                hand.line = line;
                line.transform.SetParent(transform, false);
                line.sharedMaterial = rayMaterial;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.startWidth = 0.003f;
                line.endWidth = 0.006f;
                line.enabled = false;
            }
            gallery.StatusChanged += Status;
            Debug.Log($"[PinchDrop] Panel width {panel.rect.width * panel.lossyScale.x:F3} m");
        }

        [UnityEngine.Scripting.Preserve]
        public void ChooseFromKeyboard(string unused)
        {
            if (panel.gameObject.activeInHierarchy) choose.onClick.Invoke();
        }

        void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            StopLive();
#endif
            Destroy(surface);
            Destroy(glass);
            if (gallery != null) gallery.StatusChanged -= Status;
        }

        void Status(GalleryImportState state, string detail)
        {
            if (state == GalleryImportState.Ready) projected = true;
            if (state == GalleryImportState.Ready || state == GalleryImportState.Cancelled ||
                state == GalleryImportState.Failed)
            {
                panel.gameObject.SetActive(state != GalleryImportState.Ready);
                if (panel.gameObject.activeSelf) anchor.Recenter();
            }
        }

        static bool Read(UnityEngine.XR.InputDevice device, InputFeatureUsage<bool> usage)
            => device.TryGetFeatureValue(usage, out bool down) && down;

        Button Hit(Ray ray, out Vector3 end)
        {
            end = ray.GetPoint(1.5f);
            if (!new Plane(panel.forward, panel.position).Raycast(ray, out float distance) || distance > 3f)
                return null;
            end = ray.GetPoint(distance);
            foreach (var button in buttons)
            {
                var rect = (RectTransform)button.transform;
                if (button.isActiveAndEnabled && button.IsInteractable() &&
                    rect.rect.Contains(rect.InverseTransformPoint(end))) return button;
            }
            return null;
        }

        void LateUpdate()
        {
            var head = gazeCamera.transform;
            var origin = head.parent;
            bool menu = false;
            bool down = false;
            bool visible = panel.gameObject.activeSelf;
            Button click = null;
            Button hover = null;
            foreach (var hand in hands)
            {
                var device = InputDevices.GetDeviceAtXRNode(hand.node);
                menu |= Read(device, CommonUsages.primaryButton);
                bool trigger = Read(device, CommonUsages.triggerButton) ||
                    (device.TryGetFeatureValue(CommonUsages.trigger, out float pressure) && pressure > 0.65f);
                down |= trigger;
                hand.line.enabled = false;
                if (!visible || !device.isValid ||
                    !device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 pos) ||
                    !device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot)) continue;
                if (device.TryGetFeatureValue(new InputFeatureUsage<Quaternion>("PointerRotation"), out var aim)
                    && Quaternion.Dot(aim, aim) > 0.9f) rot = aim;
                var ray = new Ray(origin.TransformPoint(pos), origin.rotation * rot * Vector3.forward);
                var hit = Hit(ray, out var end);
                hand.line.enabled = true;
                hand.line.SetPosition(0, ray.origin);
                hand.line.SetPosition(1, end);
                hand.line.startColor = hand.line.endColor = hit ? Color.green : Color.cyan;
                if (!hand.tracking)
                {
                    hand.tracking = true;
                    Debug.Log("[PinchDrop] Ray pose " + hand.node);
                }
                if (hit) hover = hit;
                if (trigger && hit) click = hit;
            }

            if (menu && !menuHeld)
            {
                panel.gameObject.SetActive(!visible || !projected);
                anchor.Recenter();
            }
            menuHeld = menu;
            if (bootstrap.HandAdapter is PinchDrop.XR.IBimanualInput input)
            {
                bool left = input.Tip(false,out var l,out var lg);
                bool right = input.Tip(true,out var r,out var rg);
                float limit = held ? .031f : .019f;
                bool lp = left && lg < limit, rp = right && rg < limit;
                if (lp && rp && projected && controls)
                {
                    float distance = Mathf.Max(.06f,Vector3.Distance(l,r));
                    if (span == 0) { span = distance; initialScale = controls.CurrentZoom; }
                    controls.Zoom(initialScale*distance/span);
                }
                else if (!lp && !rp) span = 0;
                if (!visible && (lp || rp) && !held && !(lp && rp))
                {
                    panel.gameObject.SetActive(true);
                    anchor.Recenter();
                }
                if (visible && span == 0)
                {
                    for (int i=0;i<2;i++)
                    {
                        if (!(i==0 ? left : right)) continue;
                        Vector3 tip = i==0 ? l : r;
                        Vector3 shoulder = head.position-head.up*.19f+head.right*(i==0?-.17f:.17f);
                        var hit = Hit(new Ray(tip,tip-shoulder),out var end);
                        var line = hands[i].line;
                        line.enabled = true;
                        line.SetPosition(0,tip);
                        line.SetPosition(1,end);
                        line.startColor = line.endColor = hit ? Color.green : Color.cyan;
                        if (hit) hover = hit;
                        if (i==0 ? lp : rp) click = hit;
                    }
                }
                down |= lp || rp;
                if (span > 0) { held = true; return; }
            }
            if (visible)
            {
                var gaze = Hit(new Ray(head.position, head.forward), out _);
                foreach (var button in buttons)
                    button.targetGraphic.color = button == (hover ?? gaze) ?
                        Color.white : new Color(.48f,.55f,.72f,.91f);
                if (down && !held && (click ?? gaze) != null)
                {
                    var target = click ?? gaze;
                    Debug.Log("[PinchDrop] Selected " + target.name);
                    target.onClick.Invoke();
                }

            }
            held = down;
        }
    }
}
