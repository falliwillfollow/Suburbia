using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Suburbia.Voxel
{
    public sealed class VoxelPersistenceController : MonoBehaviour
    {
        [SerializeField] private string saveFileName = "voxel-world-delta.bin";

        private VoxelWorld _world;
        private string _status;
        private float _statusUntil;

        public string SavePath => Path.Combine(Application.persistentDataPath, saveFileName);
        public string Status => _status;

        private void Awake()
        {
            _world = GetComponent<VoxelWorld>();
            if (_world == null)
            {
                _world = Object.FindFirstObjectByType<VoxelWorld>();
            }
        }

        private void Update()
        {
            if (_world == null)
            {
                _world = Object.FindFirstObjectByType<VoxelWorld>();
                if (_world == null)
                {
                    return;
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f5Key.wasPressedThisFrame)
            {
                Save();
            }

            if (keyboard.f9Key.wasPressedThisFrame)
            {
                Load();
            }

            if (keyboard.f12Key.wasPressedThisFrame)
            {
                ResetToOriginal();
            }
        }

        public void Save()
        {
            bool ok = ChunkSerializer.Save(_world, SavePath, out int changedVoxels, out long bytes);
            if (!ok)
            {
                SetStatus("Save failed (missing world/template)");
                return;
            }

            SetStatus($"Saved {changedVoxels} voxel edits to {bytes / 1024f:0.0} KB");
        }

        public void Load()
        {
            bool ok = ChunkSerializer.Load(_world, SavePath, out int appliedVoxels);
            if (!ok)
            {
                SetStatus("Load failed (no save file or invalid format)");
                return;
            }

            SetStatus($"Loaded {appliedVoxels} voxel edits");
        }

        public void ResetToOriginal()
        {
            if (_world == null || !_world.RestoreFromOriginalTemplate())
            {
                SetStatus("Reset failed (template unavailable)");
                return;
            }

            SetStatus("Scene reset to original template");
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_status) || Time.unscaledTime > _statusUntil)
            {
                return;
            }

            GUI.Box(new Rect(320f, 280f, 420f, 48f), "Persistence");
            GUI.Label(new Rect(330f, 302f, 400f, 24f), _status);
        }

        private void SetStatus(string message)
        {
            _status = message;
            _statusUntil = Time.unscaledTime + 4f;
            Debug.Log($"[VoxelPersistence] {message}");
        }
    }
}
