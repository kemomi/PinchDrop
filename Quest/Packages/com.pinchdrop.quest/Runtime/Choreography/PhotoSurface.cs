using UnityEngine;

namespace PinchDrop.Choreography
{
    /// <summary>
    /// Pose and peel/settle/visibility parameters for the tracked phone photo surface.
    /// peel.x = peel phase, peel.y = peel-from-right flag, peel.z = settle, peel.w = visibility.
    /// The renderer component only copies this transform/scale binding; the production photo
    /// material should consume the peel and visibility channels.
    /// </summary>
    public struct PhotoSurface
    {
        public Vector4 Center;
        public Vector4 HalfRight;
        public Vector4 HalfUp;
        public Vector4 Peel;
    }
}
