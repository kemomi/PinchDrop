using System;
using System.Collections.Generic;
using UnityEngine;

namespace PinchDrop.Rendering
{
    // Extend the far side of depth edges under closer objects. Only hidden samples
    // receive generated RGB. Visible splats always use the original photograph.
    public sealed class OcclusionLayer
    {
        public const int Side = 512;
        const int N = Side*Side;
        public readonly float[] Input = new float[4*N];
        readonly float[] background = new float[N];
        public int Masked { get; private set; }

        public OcclusionLayer(Color32[] pixels,int width,int height,float[] depth,int w,int h)
        {
            var sorted = (float[])depth.Clone();
            Array.Sort(sorted);
            float lo = sorted[sorted.Length/50], hi = sorted[sorted.Length-1-sorted.Length/50];
            float threshold = (hi-lo)*0.13f;
            for (int y=0;y<Side;y++)
            for (int x=0;x<Side;x++)
            {
                int i=y*Side+x;
                Color32 c = pixels[(height-1-y*height/Side)*width+x*width/Side];
                Input[i]=c.r; Input[N+i]=c.g; Input[2*N+i]=c.b;
                int u=x*w/Side, v=y*h/Side;
                float here=depth[v*w+u], far=here;
                for (int k=1;k<=6;k++)
                {
                    int dx=Math.Max(1,w*k/48), dy=Math.Max(1,h*k/96);
                    if (k<=3)
                    {
                        int row=Math.Max(0,v-dy)*w, bottom=Math.Min(h-1,v+dy)*w;
                        int left=Math.Max(0,u-dx), right=Math.Min(w-1,u+dx);
                        far=Math.Min(far,Math.Min(Math.Min(depth[row+left],depth[row+right]),
                            Math.Min(depth[bottom+left],depth[bottom+right])));
                    }
                    far=Math.Min(far,depth[v*w+Math.Max(0,u-dx)]);
                    far=Math.Min(far,depth[v*w+Math.Min(w-1,u+dx)]);
                    far=Math.Min(far,depth[Math.Max(0,v-dy)*w+u]);
                    far=Math.Min(far,depth[Math.Min(h-1,v+dy)*w+u]);
                }
                if (here-far > threshold && c.a>245)
                {
                    Masked++;
                    background[i]=DepthGaussians.Range(Mathf.InverseLerp(lo,hi,far))+0.012f;
                }
                else Input[3*N+i]=255;
            }
        }

        public int Append(List<SplatPoint> points,float[] rgb,float aspect)
        {
            if (rgb == null || rgb.Length != N*3) throw new ArgumentException("Invalid MI-GAN result");
            int start=points.Count;
            float width=1.35f*Math.Min(1f,aspect), height=width/aspect;
            for (int y=0;y<Side;y+=2)
            for (int x=0;x<Side;x+=2)
            {
                int i=y*Side+x;
                float z=background[i];
                if (z==0) continue;
                float scale=z/DepthGaussians.Distance;
                var pos=new Vector3(((x+0.5f)/Side-0.5f)*width*scale,
                    (0.5f-(y+0.5f)/Side)*height*scale,z-DepthGaussians.Distance);
                var c=new Color32((byte)rgb[i],(byte)rgb[N+i],(byte)rgb[2*N+i],255);
                float sigma=scale*2.3f/Side;
                points.Add(SplatPoint.Create(pos,c,0.98f,new Vector3(width*sigma,height*sigma,0.4f*sigma),Quaternion.identity));
            }
            return points.Count-start;
        }
    }
}
