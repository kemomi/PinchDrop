using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace PinchDrop.Core
{
    /// <summary>
    /// Loads StreamingAssets on both the Editor/Desktop path and Quest Android. On Android the asset
    /// path lives inside the APK and cannot be opened with <see cref="File"/>; UnityWebRequest is used there.
    /// </summary>
    public static class StreamingAssetLoader
    {
        public static IEnumerator LoadBytes(string fullPath, Action<byte[]> onComplete)
        {
            if (string.IsNullOrEmpty(fullPath))
            {
                onComplete(null);
                yield break;
            }

            if (Application.platform == RuntimePlatform.Android)
            {
                using var request = UnityWebRequest.Get(fullPath);
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[PinchDrop] Streaming asset load failed: {fullPath} ({request.error})");
                    onComplete(null);
                    yield break;
                }

                onComplete(request.downloadHandler.data);
                yield break;
            }

            if (!File.Exists(fullPath))
            {
                Debug.LogError($"[PinchDrop] Missing streaming asset: {fullPath}");
                onComplete(null);
                yield break;
            }

            onComplete(File.ReadAllBytes(fullPath));
        }

        public static IEnumerator LoadTexture(string fullPath, Action<Texture2D> onComplete)
        {
            byte[] bytes = null;
            yield return LoadBytes(fullPath, data => bytes = data);

            if (bytes == null)
            {
                onComplete(null);
                yield break;
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(bytes, false))
                Debug.LogError("[PinchDrop] Failed to decode streaming photo texture.");

            onComplete(texture);
        }
    }
}
