using System.Collections.Generic;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>
    /// Holds prop (secondary splat) points for the active scene. Replaces upstream prop chunk
    /// management in the Metal renderer; the actual draw call belongs to the splat renderer adapter.
    /// </summary>
    public class PropModelManager : MonoBehaviour
    {
        public List<SplatPoint> PropPoints { get; private set; } = new List<SplatPoint>();
        public bool IncludeProps { get; set; } = true;

        public void SetPropPoints(List<SplatPoint> points)
        {
            PropPoints = points ?? new List<SplatPoint>();
        }
    }
}
