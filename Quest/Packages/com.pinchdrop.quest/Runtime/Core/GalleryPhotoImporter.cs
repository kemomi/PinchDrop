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

        public void OpenGallery()
        {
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

        private IEnumerator ImportSelectedImage(string uri)
        {
            SetState(GalleryImportState.LoadingImage, null);
            yield return null;

            byte[] bytes = ReadImageBytes(uri);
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

            Texture2D photo = LimitTextureSize(decoded, maximumTextureDimension);
            if (photo != decoded)
                Destroy(decoded);

            SetState(GalleryImportState.BuildingProjection, null);
            yield return null;

            int splatCount = sceneController != null
                ? sceneController.ProjectPhoto(photo, "gallery-photo", "图库照片", "Gallery Photo")
                : 0;
            if (splatCount <= 0)
            {
                Destroy(photo);
                SetState(GalleryImportState.Failed, "No splats could be generated from this image.");
                yield break;
            }

            SetState(GalleryImportState.Ready, splatCount.ToString());
        }

        private static byte[] ReadImageBytes(string uri)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                return activity.Call<byte[]>("readGalleryImageBytes", uri);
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
