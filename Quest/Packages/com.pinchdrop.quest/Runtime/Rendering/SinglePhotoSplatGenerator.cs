using System;
using System.Collections.Generic;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Builds a lightweight 2.5D Gaussian-splat surface from one readable photo. A single image
    /// cannot recover hidden geometry, so the generated depth combines centre saliency, colour
    /// saturation, luminance and local contrast to create a stable parallax projection on-device.
    /// </summary>
    public static class SinglePhotoSplatGenerator
    {
        public const int DefaultPointBudget = 14000;
        public const float DefaultWidthMeters = 1.15f;
        public const float DefaultDepthMeters = 0.32f;

        public static List<SplatPoint> Generate(
            Texture2D photo,
            int pointBudget = DefaultPointBudget,
            float widthMeters = DefaultWidthMeters,
            float depthMeters = DefaultDepthMeters)
        {
            if (photo == null || photo.width <= 0 || photo.height <= 0 || pointBudget <= 0)
                return new List<SplatPoint>();

            ComputeGridDimensions(photo.width, photo.height, pointBudget, out int gridWidth, out int gridHeight);
            var result = new List<SplatPoint>(gridWidth * gridHeight);

            float aspect = photo.height / (float)photo.width;
            float heightMeters = widthMeters * aspect;
            float cellWidth = widthMeters / gridWidth;
            float cellHeight = heightMeters / gridHeight;
            float splatWidth = cellWidth * 0.72f;
            float splatHeight = cellHeight * 0.72f;
            float du = 1f / gridWidth;
            float dv = 1f / gridHeight;

            for (int y = 0; y < gridHeight; y++)
            {
                float v = (y + 0.5f) / gridHeight;
                for (int x = 0; x < gridWidth; x++)
                {
                    float u = (x + 0.5f) / gridWidth;
                    Color color = photo.GetPixelBilinear(u, v);
                    if (color.a <= 0.02f)
                        continue;

                    Color neighbours = AverageNeighbours(photo, u, v, du, dv);
                    float depth01 = EstimateDepth01(color, neighbours, u, v);
                    float localX = (u - 0.5f) * widthMeters;
                    float localY = (v - 0.5f) * heightMeters;
                    float localZ = -depth01 * depthMeters;
                    float opacity = Mathf.Clamp01(color.a * (0.82f + depth01 * 0.16f));

                    Color32 encoded = color;
                    encoded.a = (byte)Mathf.RoundToInt(opacity * 255f);
                    result.Add(SplatPoint.Create(
                        new Vector3(localX, localY, localZ),
                        encoded,
                        opacity,
                        new Vector3(splatWidth, splatHeight, Mathf.Min(splatWidth, splatHeight) * 0.25f),
                        Quaternion.identity));
                }
            }

            return result;
        }

        public static void ComputeGridDimensions(
            int imageWidth,
            int imageHeight,
            int pointBudget,
            out int gridWidth,
            out int gridHeight)
        {
            if (imageWidth <= 0 || imageHeight <= 0 || pointBudget <= 0)
            {
                gridWidth = 0;
                gridHeight = 0;
                return;
            }

            float aspect = imageWidth / (float)imageHeight;
            gridWidth = Mathf.Max(1, Mathf.FloorToInt(Mathf.Sqrt(pointBudget * aspect)));
            gridHeight = Mathf.Max(1, Mathf.FloorToInt(gridWidth / aspect));

            while ((long)gridWidth * gridHeight > pointBudget)
            {
                if (gridWidth >= gridHeight)
                    gridWidth--;
                else
                    gridHeight--;
            }
        }

        public static float EstimateDepth01(Color center, Color neighbours, float u, float v)
        {
            float luminance = Luminance(center);
            float neighbourLuminance = Luminance(neighbours);
            float contrast = Mathf.Clamp01(Mathf.Abs(luminance - neighbourLuminance) * 4f);
            float saturation = Mathf.Max(center.r, Mathf.Max(center.g, center.b)) -
                               Mathf.Min(center.r, Mathf.Min(center.g, center.b));
            float nx = (u - 0.5f) * 2f;
            float ny = (v - 0.5f) * 2f;
            float centreSaliency = 1f - Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny) * 0.70710678f);

            // The centre-weighted component creates the broad parallax shape; colour and contrast
            // add local relief without pretending to be a learned monocular depth model.
            return Mathf.Clamp01(
                centreSaliency * 0.62f +
                saturation * 0.18f +
                contrast * 0.15f +
                (1f - luminance) * 0.05f);
        }

        private static Color AverageNeighbours(Texture2D photo, float u, float v, float du, float dv)
        {
            Color left = photo.GetPixelBilinear(Mathf.Clamp01(u - du), v);
            Color right = photo.GetPixelBilinear(Mathf.Clamp01(u + du), v);
            Color down = photo.GetPixelBilinear(u, Mathf.Clamp01(v - dv));
            Color up = photo.GetPixelBilinear(u, Mathf.Clamp01(v + dv));
            return (left + right + down + up) * 0.25f;
        }

        private static float Luminance(Color color)
        {
            return color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
        }
    }
}
