using System.Collections.Generic;
using System.IO;
using PinchDrop.Core;
using UnityEngine;

namespace PinchDrop.Rendering
{
    /// <summary>Loaded runtime scene: world splats, optional prop splats, placement settings.</summary>
    public class SplatScene
    {
        public SceneEntry Entry { get; private set; }
        public List<SplatPoint> WorldPoints { get; private set; }
        public List<SplatPoint> PropPoints { get; private set; }
        public List<SplatPoint> LeafPoints { get; private set; }
        public Texture2D Photo { get; private set; }
        public float HeightCm { get; set; }
        public float DepthCm { get; set; }

        public static SplatScene Load(SceneEntry entry, Texture2D photo, byte[] worldBytes, byte[] propBytes, int pointBudget)
        {
            var scene = new SplatScene
            {
                Entry = entry,
                Photo = photo,
                WorldPoints = GaussianSplatLoader.Load(worldBytes, Path.GetExtension(entry.model), pointBudget),
                PropPoints = string.IsNullOrEmpty(entry.prop)
                    ? new List<SplatPoint>()
                    : GaussianSplatLoader.Load(propBytes, Path.GetExtension(entry.prop), pointBudget),
                LeafPoints = new List<SplatPoint>()
            };
            return scene;
        }

        public static SplatScene CreateGenerated(
            SceneEntry entry,
            Texture2D photo,
            List<SplatPoint> worldPoints)
        {
            return new SplatScene
            {
                Entry = entry,
                Photo = photo,
                WorldPoints = worldPoints ?? new List<SplatPoint>(),
                PropPoints = new List<SplatPoint>(),
                LeafPoints = new List<SplatPoint>()
            };
        }

        public void SetLeafPoints(List<SplatPoint> leaves)
        {
            LeafPoints = leaves ?? new List<SplatPoint>();
        }
    }
}
