using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace PinchDrop.Core
{
    /// <summary>
    /// Loads Scenes.json from StreamingAssets and resolves photo/model paths.
    /// Port of upstream SceneLibrary.swift; the JSON row schema is unchanged.
    /// </summary>
    public class SceneLibrary
    {
    public const string SceneFolder = "SceneAssets";
    public const string PhoneFolder = "Phone";

        private readonly List<SceneEntry> _scenes = new List<SceneEntry>();
        public IReadOnlyList<SceneEntry> Scenes => _scenes;

        public event Action<SceneEntry> SceneSelected;

        public void Load()
        {
            string manifestPath = Path.Combine(Application.streamingAssetsPath, SceneFolder, "Scenes.json");
            if (!File.Exists(manifestPath))
            {
                Debug.LogError($"[PinchDrop] Missing manifest: {manifestPath}");
                return;
            }

            LoadFromBytes(File.ReadAllBytes(manifestPath));
        }

        public void LoadFromBytes(byte[] manifestBytes)
        {
            _scenes.Clear();
            if (manifestBytes == null || manifestBytes.Length == 0)
            {
                Debug.LogError("[PinchDrop] Scene manifest bytes were empty.");
                return;
            }

            string json = Encoding.UTF8.GetString(manifestBytes);
            // JsonUtility does not parse a top-level JSON array directly; the wrapper below
            // mirrors the array after a small load-time unwrap in LoadEntries().
            var wrapper = JsonUtility.FromJson<SceneListWrapper>(WrapArray(json));
            if (wrapper?.scenes == null) return;

            foreach (var entry in wrapper.scenes)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.id))
                    _scenes.Add(entry);
            }
        }

        public SceneEntry Find(string id)
        {
            return _scenes.Find(s => s.id == id);
        }

        /// <summary>
        /// First scene whose model can be decoded by the current Unity loader. SOG/SPZ remain
        /// decoder seams, so cold start prefers a legacy SPLAT or PLY scene instead of showing an
        /// empty point cloud.
        /// </summary>
        public SceneEntry FirstUsableScene
        {
            get
            {
                foreach (SceneEntry entry in _scenes)
                {
                    if (IsRuntimeUsable(entry))
                        return entry;
                }
                return null;
            }
        }

        private static bool IsRuntimeUsable(SceneEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.model)) return false;
            string extension = Path.GetExtension(entry.model).ToLowerInvariant();
            return extension == ".splat" || extension == ".ply";
        }

        public string PhotoPath(SceneEntry entry)
        {
            return Path.Combine(Application.streamingAssetsPath, SceneFolder, entry.photo);
        }

        public string ModelPath(SceneEntry entry)
        {
            return Path.Combine(Application.streamingAssetsPath, SceneFolder, entry.model);
        }

        public string PropPath(SceneEntry entry)
        {
            return string.IsNullOrEmpty(entry.prop)
                ? null
                : Path.Combine(Application.streamingAssetsPath, SceneFolder, entry.prop);
        }

        public void Select(SceneEntry entry)
        {
            SceneSelected?.Invoke(entry);
        }

        // JsonUtility array support: keep the original file an array, and wrap it for the parser.
        private static string WrapArray(string json)
        {
            return "{\"scenes\":" + json + "}";
        }

        [Serializable]
        private class SceneListWrapper
        {
            public List<SceneEntry> scenes;
        }
    }
}
