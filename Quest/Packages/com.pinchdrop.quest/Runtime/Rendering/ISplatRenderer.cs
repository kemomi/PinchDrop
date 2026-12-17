using System.Collections.Generic;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Renderer seam. Unity-side splat rendering (GPU sort, point drawing, material) plugs in here.
    /// The original upstream renderer was MetalSplatter (Metal-only) and does not run on Quest;
    /// implementations can use an OpenXR-compatible splat asset or a custom Vulkan/GLES pipeline.
    /// </summary>
    public interface ISplatRenderer
    {
        void LoadWorld(List<SplatPoint> worldPoints);
        void LoadProp(List<SplatPoint> propPoints);
        void Place(Matrix4x4 sceneMatrix);
        void SetRevealProgress(float progress);
        void SetWorldVisible(bool visible);
        void Clear();
    }
}
