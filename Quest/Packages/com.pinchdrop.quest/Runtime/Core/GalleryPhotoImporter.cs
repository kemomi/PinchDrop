using System;
using System.Collections;
using PinchDrop.Rendering;
using UnityEngine;
using UnityEngine.Scripting;

namespace PinchDrop.Core
{
    public enum GalleryImportState
    {
        Idle,
        OpeningPicker,
        LoadingImage,
        BuildingProjection,
        Inpainting,
        Ready,
        Cancelled,
        Failed
    }

    /// <summary>
    /// Opens Quest's Android document picker, decodes the selected image and hands it to the scene
    /// controller for on-device 2.5D splat generation.
    /// </summary>
    [Preserve]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SceneController))]
    public class GalleryPhotoImporter : MonoBehaviour
    {
        [SerializeField] private SceneController sceneController;
        [SerializeField] private int maximumTextureDimension = 1024;

        public GalleryImportState State { get; private set; } = GalleryImportState.Idle;
        public event Action<GalleryImportState, string> StatusChanged;

        private void Awake()
        {
            sceneController = sceneController ?? GetComponent<SceneController>();
        }

        public bool Busy => State == GalleryImportState.OpeningPicker || State == GalleryImportState.LoadingImage ||
            State == GalleryImportState.BuildingProjection || State == GalleryImportState.Inpainting;

        public void LoadSample(string path, SceneEntry entry)
        {
            if (!Busy) StartCoroutine(ImportSelectedImage(null,path,entry));
        }

        public void OpenGallery()
        {
            if (Busy) return;
            SetState(GalleryImportState.OpeningPicker, null);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("openGalleryImagePicker", gameObject.name);
            }
            catch (Exception exception)
            {
                SetState(GalleryImportState.Failed, exception.Message);
            }
#else
            SetState(GalleryImportState.Failed, "Gallery picker is available in the Android player.");
#endif
        }

        [Preserve]
        public void OnGalleryImagePicked(string uri)
        {
            if (string.IsNullOrWhiteSpace(uri))
            {
                SetState(GalleryImportState.Failed, "The gallery returned an empty image URI.");
                return;
            }

            StartCoroutine(ImportSelectedImage(uri));
        }

        [Preserve]
        public void OnGalleryImagePickCancelled(string unused)
        {
            SetState(GalleryImportState.Cancelled, null);
        }

        [Preserve]
        public void OnGalleryImagePickFailed(string detail)
        {
            SetState(GalleryImportState.Failed, string.IsNullOrEmpty(detail)
                ? "The system image picker is unavailable."
                : detail);
        }

        [Preserve]
        public void PreviewSample(string unused)
        {
            if (State == GalleryImportState.Idle || State == GalleryImportState.Ready ||
                State == GalleryImportState.Failed || State == GalleryImportState.Cancelled)
                StartCoroutine(ImportSelectedImage(null));
        }

        public void ImportLive(byte[] jpg)
        {
            if (!Busy && jpg != null) StartCoroutine(ImportSelectedImage(null,null,null,jpg));
        }

        private IEnumerator ImportSelectedImage(string uri, string path = null, SceneEntry entry = null, byte[] upload = null)
        {
            SetState(GalleryImportState.LoadingImage, null);
            yield return null;

            byte[] bytes = null;
            if (upload != null) bytes=upload;
            else if (uri == null)
                yield return StreamingAssetLoader.LoadBytes(path ?? Application.streamingAssetsPath + "/SceneAssets/Phone.jpg", b => bytes = b);
            else bytes = ReadImageBytes(uri);
            if (bytes == null || bytes.Length == 0)
            {
                SetState(GalleryImportState.Failed, "Unable to read the selected image.");
                yield break;
            }

            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false, false)
            {
                name = "PinchDrop Gallery Photo"
            };
            if (!decoded.LoadImage(bytes, false))
            {
                Destroy(decoded);
                SetState(GalleryImportState.Failed, "The selected file is not a supported image.");
                yield break;
            }

            Texture2D photo = LimitTextureSize(decoded, Mathf.Max(1536,maximumTextureDimension));
            if (photo != decoded)
                Destroy(decoded);

            SetState(GalleryImportState.BuildingProjection, null);
            yield return null;

            int splatCount = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            int longest = Mathf.Max(photo.width,photo.height);
            int width = 14*Mathf.Clamp(Mathf.RoundToInt(28f*photo.width/longest),8,28);
            int height = 14*Mathf.Clamp(Mathf.RoundToInt(28f*photo.height/longest),8,28);
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            float[] map = null;
            int footer = bytes.Length-12;
            if (footer>0 && BitConverter.ToUInt32(bytes,footer)==0x31445050)
            {
                int w = BitConverter.ToInt32(bytes,footer+4), h = BitConverter.ToInt32(bytes,footer+8);
                if (w>=2 && h>=2 && w<=2048 && h<=2048 && footer>=w*h)
                {
                    var candidate = new float[w*h];
                    for (int i=0;i<candidate.Length;i++) candidate[i]=bytes[footer-w*h+i];
                    var sorted = (float[])candidate.Clone();
                    Array.Sort(sorted);
                    if (sorted[sorted.Length/50]<sorted[sorted.Length-1-sorted.Length/50])
                    {
                        map=candidate; width=w; height=h;
                        Debug.Log($"[PinchDrop] Apple disparity {w}x{h}");
                    }
                }
            }
            if (map==null)
            {
                activity.Call("predictDepth", DepthGaussians.Input(photo,width,height), width,height,false);
                while (activity.Call<int>("depthStatus") == 1) yield return null;
                map = activity.Call<float[]>("takeDepth");
            }
            float[] filled = null;
            OcclusionLayer layer = null;
            if (map != null && map.Length == width*height)
            {
                SetState(GalleryImportState.Inpainting,null);
                Color32[] pixels = photo.GetPixels32();
                int pw = photo.width, ph = photo.height;
                var task = System.Threading.Tasks.Task.Run(() => new OcclusionLayer(pixels,pw,ph,map,width,height));
                while (!task.IsCompleted) yield return null;
                if (task.IsFaulted) Debug.LogException(task.Exception);
                else layer = task.Result;
                if (layer != null && layer.Masked > 0)
                {
                    activity.Call("predictDepth",layer.Input,OcclusionLayer.Side,OcclusionLayer.Side,true);
                    while (activity.Call<int>("depthStatus") == 1) yield return null;
                    filled = activity.Call<float[]>("takeDepth");
                    if (filled == null) Debug.LogWarning("[PinchDrop] MI-GAN unavailable, depth-only preview");
                }
            }
            try
            {
                var points = DepthGaussians.Build(photo,map,width,height);
                if (filled != null)
                {
                    int added = layer.Append(points,filled,photo.width/(float)photo.height);
                    Debug.Log($"[PinchDrop] Inpainted {layer.Masked} pixels, added {added} hidden Gaussians");
                }
                splatCount = sceneController.ProjectPhoto(photo,entry?.id ?? "gallery-photo",
                    entry?.title ?? "图库照片",entry?.titleEN ?? "Gallery Photo",points);
            }
            catch (Exception error) { Debug.LogException(error); }
#endif
            if (splatCount <= 0)
            {
                Destroy(photo);
                SetState(GalleryImportState.Failed, "No splats could be generated from this image.");
                yield break;
            }

            SetState(GalleryImportState.Ready, splatCount.ToString());
            // Only the bundled D-key fixture is eligible. Never export gallery images.
            if (uri == null && path == null && upload == null) RenderSampleViews();
        }

        private void RenderSampleViews()
        {
            var source = Camera.main;
            if (source == null) return;
            var probe = new GameObject("Sample view validation").AddComponent<Camera>();
            probe.enabled = false;
            probe.stereoTargetEye = StereoTargetEyeMask.None;
            probe.fieldOfView = 54f;
            probe.aspect = 1f;
            probe.clearFlags = CameraClearFlags.SolidColor;
            probe.backgroundColor = Color.black;
            var rt = RenderTexture.GetTemporary(640,640,16);
            var old = RenderTexture.active;
            var pixels = new Texture2D(640,640,TextureFormat.RGB24,false);
            try
            {
                probe.targetTexture = rt;
                foreach (int side in new[] {-1, 1})
                {
                    probe.transform.SetPositionAndRotation(source.transform.position +
                        source.transform.right * (side * 0.09f), source.transform.rotation);
                    probe.Render();
                    RenderTexture.active = rt;
                    pixels.ReadPixels(new Rect(0,0,640,640),0,0);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.temporaryCachePath,
                        $"depth-sample-{side}.png"),pixels.EncodeToPNG());
                }
                Debug.Log("[PinchDrop] Rendered sample views at +/-90 mm");
            }
            finally
            {
                RenderTexture.active = old;
                probe.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(pixels);
                Destroy(probe.gameObject);
            }
        }

        private static byte[] ReadImageBytes(string uri)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                var signed = activity.Call<sbyte[]>("readGalleryImageBytes", uri);
                if (signed == null) return null;
                var bytes = new byte[signed.Length];
                Buffer.BlockCopy(signed, 0, bytes, 0, signed.Length);
                return bytes;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[PinchDrop] Failed to read gallery image: {exception.Message}");
                return null;
            }
#else
            return null;
#endif
        }

        private static Texture2D LimitTextureSize(Texture2D source, int maximumDimension)
        {
            int sourceMax = Mathf.Max(source.width, source.height);
            if (maximumDimension <= 0 || sourceMax <= maximumDimension)
                return source;

            float scale = maximumDimension / (float)sourceMax;
            int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
            RenderTexture temporary = RenderTexture.GetTemporary(
                width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, temporary);
            RenderTexture.active = temporary;

            var resized = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = source.name
            };
            resized.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
            resized.Apply(false, false);

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
            return resized;
        }

        private void SetState(GalleryImportState next, string detail)
        {
            State = next;
            StatusChanged?.Invoke(next, detail);
            Debug.Log($"[PinchDrop] Gallery import state: {next}{(string.IsNullOrEmpty(detail) ? string.Empty : $" ({detail})")}");
        }
    }
}
