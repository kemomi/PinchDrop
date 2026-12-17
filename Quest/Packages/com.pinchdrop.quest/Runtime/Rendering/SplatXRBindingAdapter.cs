using System;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Optional reflection-based bridge to an installed SplatXR BaseRenderer. This project does not
    /// compile against the SplatXR assembly, so the renderer component and its public CSV field are
    /// resolved at runtime. The world and prop splats each use one SplatXR renderer GameObject.
    /// </summary>
    [DisallowMultipleComponent]
    public class SplatXRBindingAdapter : MonoBehaviour
    {
        [SerializeField] private SplatRendererBridge bridge;
        [SerializeField] private Component worldRenderer;
        [SerializeField] private Component propRenderer;

        private byte[] _worldCsvBytes;
        private byte[] _propCsvBytes;

        private void Awake()
        {
            bridge = bridge ?? GetComponent<SplatRendererBridge>();
        }

        private void Update()
        {
            if (bridge == null)
                return;

            if (!ReferenceEquals(_worldCsvBytes, bridge.WorldCsvBytes))
            {
                _worldCsvBytes = bridge.WorldCsvBytes;
                AssignCsv(worldRenderer, _worldCsvBytes, "world");
            }

            if (!ReferenceEquals(_propCsvBytes, bridge.PropCsvBytes))
            {
                _propCsvBytes = bridge.PropCsvBytes;
                AssignCsv(propRenderer, _propCsvBytes, "prop");
            }
        }

        private static void AssignCsv(Component renderer, byte[] csvBytes, string label)
        {
            if (renderer == null)
                return;
            if (csvBytes == null || csvBytes.Length == 0)
            {
                Debug.LogWarning($"[PinchDrop] SplatXR {label} renderer has no CSV splat buffer.", renderer);
                return;
            }

            FieldInfo field = renderer.GetType().GetField(
                "splatFilePath",
                BindingFlags.Public | BindingFlags.Instance);

            if (field == null)
            {
                Debug.LogWarning(
                    $"[PinchDrop] SplatXR {label} renderer field 'splatFilePath' was not found; check the installed SplatXR version.",
                    renderer);
                return;
            }

            string csv = Encoding.UTF8.GetString(csvBytes);
            field.SetValue(renderer, new TextAsset(csv) { name = $"PinchDrop {label} splat" });
        }
    }
}
