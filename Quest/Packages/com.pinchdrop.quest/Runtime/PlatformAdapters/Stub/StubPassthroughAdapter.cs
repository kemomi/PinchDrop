using PinchDrop.XR;

namespace PinchDrop.PlatformAdapters.Stub
{
    /// <summary>Passthrough stub: reports unsupported and ignores enable/disable calls.</summary>
    public class StubPassthroughAdapter : IPassthroughAdapter
    {
        public bool Supported => false;

        public void SetEnabled(bool enabled) { }

        public void Tick() { }
    }
}
