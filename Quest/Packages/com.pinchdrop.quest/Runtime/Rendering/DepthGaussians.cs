using System;
using System.Collections.Generic;
using UnityEngine;

namespace PinchDrop.Rendering
{
    public static class DepthGaussians
    {
        public const float Distance = 1.65f;
        public const int Budget = 148000;
        public static float Range(float disparity) => 1f / Mathf.Lerp(1f/2.22f,1f/1.28f,disparity);

        public static float[] Input(Texture2D photo, int width, int height)
        {
            var result = new float[3 * width * height];
            var pixels = photo.GetPixels32();
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                int sx = (2*x+1)*photo.width/(2*width);
                int sy = photo.height-1-(2*y+1)*photo.height/(2*height);
                Color32 c = pixels[sy*photo.width+sx];
                result[i] = (c.r / 255f - 0.485f) / 0.229f;
                result[i+width*height] = (c.g / 255f - 0.456f) / 0.224f;
                result[i+2*width*height] = (c.b / 255f - 0.406f) / 0.225f;
            }
            return result;
        }

        public static List<SplatPoint> Build(Texture2D photo, float[] map, int width, int height)
        {
            if (map == null || width < 2 || height < 2 || map.Length != width*height)
                throw new ArgumentException("Invalid depth shape");
            var sorted = (float[])map.Clone();
            Array.Sort(sorted);
            if (!float.IsFinite(sorted[0]) || !float.IsFinite(sorted[sorted.Length-1]))
                throw new ArgumentException("Non-finite depth");
            float low = sorted[sorted.Length/50], high = sorted[sorted.Length-1-sorted.Length/50];
            if (high-low < 1e-6f) throw new ArgumentException("Depth map is flat");
            Debug.Log($"[PinchDrop] Depth P02={low:F3} P98={high:F3}");
            SinglePhotoSplatGenerator.ComputeGridDimensions(photo.width, photo.height, Budget, out int w, out int h);
            float span = 1.35f / Mathf.Max(w,h);
            var positions = new Vector3[w*h];
            for (int y=0; y<h; y++)
            for (int x=0; x<w; x++)
            {
                float u = (x+0.5f)/w, v = (y+0.5f)/h;
                float px = u*(width-1), py = (1-v)*(height-1);
                int ix = Mathf.Min((int)px,width-2), iy = Mathf.Min((int)py,height-2);
                int j = iy*width+ix;
                float d = Mathf.Lerp(Mathf.Lerp(map[j],map[j+1],px-ix),
                    Mathf.Lerp(map[j+width],map[j+width+1],px-ix),py-iy);
                // Avoid interpolated curtains across silhouettes.
                float opposite = map[j+width+1];
                if (Mathf.Max(Mathf.Abs(map[j]-opposite),Mathf.Abs(map[j+1]-map[j+width])) > (high-low)*.09f)
                    d = map[j+(px-ix>=.5f?1:0)+(py-iy>=.5f?width:0)];
                // Relative disparity, mapped to a comfortable virtual depth range.
                float z = Range(Mathf.InverseLerp(low,high,d));
                float pitch = z * span / Distance;
                positions[y*w+x] = new Vector3((x+0.5f-w*0.5f)*pitch,(y+0.5f-h*0.5f)*pitch,z-Distance);
            }
            var points = new List<SplatPoint>(w*h);
            for (int y=0; y<h; y++)
            for (int x=0; x<w; x++)
            {
                Color32 c = photo.GetPixelBilinear((x+0.5f)/w,(y+0.5f)/h);
                if (c.a < 4) continue;
                int i=y*w+x;
                Vector3 center = positions[i];
                float step = span*(Distance+center.z)/Distance;
                float dx = Slope(positions[i-(x>0?1:0)].z,center.z,positions[i+(x+1<w?1:0)].z,step);
                float dy = Slope(positions[i-(y>0?w:0)].z,center.z,positions[i+(y+1<h?w:0)].z,step);
                var normal = new Vector3(-dx,-dy,1).normalized;
                var up = new Vector3(-dy,dx,0);
                var rotation = up.sqrMagnitude < 1e-8f ? Quaternion.identity : Quaternion.LookRotation(normal,up);
                float sigma = step*0.69f;
                var point = SplatPoint.Create(center,c,0.99f,
                    new Vector3(sigma*Mathf.Min(1.8f,1/normal.z),sigma,sigma*0.62f),rotation);
                point.PhotoUV = new Vector2((x+0.5f)/w,(y+0.5f)/h);
                points.Add(point);
            }
            return points;
        }

        static float Slope(float left,float center,float right,float step)
        {
            float a = center-left, b = right-center;
            return Mathf.Clamp((Mathf.Abs(a)<Mathf.Abs(b)?a:b)/step,-2f,2f);
        }
    }
}
