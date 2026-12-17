namespace PinchDrop.Rendering
{
    /// <summary>
    /// Selected splat rendering path. Preview remains the offline/editor-safe fallback;
    /// SplatXR and custom external renderers are attached later through the bridge component.
    /// </summary>
    public enum SplatRendererBackend
    {
        Preview = 0,
        SplatXR = 1,
        ExternalCustom = 2
    }
}
