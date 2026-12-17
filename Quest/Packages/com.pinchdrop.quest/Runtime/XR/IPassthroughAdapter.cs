using System;

namespace PinchDrop.XR
{
    /// <summary>Passthrough background for mixed reality. Disabled/unsupported on standalone VR.</summary>
    public interface IPassthroughAdapter
    {
        bool Supported { get; }
        void SetEnabled(bool enabled);
        void Tick();
    }
}
