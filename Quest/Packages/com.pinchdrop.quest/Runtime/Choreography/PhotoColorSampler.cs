using UnityEngine;

namespace PinchDrop.Choreography
{
    /// <summary>
    /// Samples photo colors on a 128x128 lookup grid. Port of upstream PhotoColors.swift.
    /// UV (0,0) is top-left; sample(u, v) maps into the pixel array.
    /// </summary>
    public class PhotoColorSampler
    {
        private const int Side = 128;
        private readonly Color32[] _pixels = new Color32[Side * Side];
        public float Aspect { get; }

        public PhotoColorSampler(Texture2D photo)
        {
            Aspect = photo != null ? (float)photo.width / Mathf.Max(1, photo.height) : 1f;
            if (photo == null) return;

            var source = photo.GetPixels32();
            int srcWidth = photo.width;
            for (int y = 0; y < Side; y++)
            {
                int srcY = Mathf.Clamp(Mathf.RoundToInt(y * (float)photo.height / Side), 0, photo.height - 1);
                for (int x = 0; x < Side; x++)
                {
                    int srcX = Mathf.Clamp(Mathf.RoundToInt(x * (float)photo.width / Side), 0, srcWidth - 1);
                    _pixels[y * Side + x] = source[srcY * srcWidth + srcX];
                }
            }
        }

        public Color32 Sample(float u, float v)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(u * Side), 0, Side - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(v * Side), 0, Side - 1);
            return _pixels[y * Side + x];
        }

        public static float Luma(Color32 color)
        {
            Vector3 rgb = new Vector3(color.r, color.g, color.b) / 255f;
            return Vector3.Dot(rgb, new Vector3(0.2126f, 0.7152f, 0.0722f));
        }
    }
}
