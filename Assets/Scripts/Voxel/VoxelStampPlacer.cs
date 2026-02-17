using System.Collections;
using UnityEngine;

namespace Suburbia.Voxel
{
    [DefaultExecutionOrder(200)]
    public sealed class VoxelStampPlacer : MonoBehaviour
    {
        [SerializeField] private VoxelStampAsset stamp;
        [SerializeField] private VoxelWorld targetWorld;
        [SerializeField] private Vector3Int anchorWorldVoxel = new(32, 2, 80);
        [SerializeField] private bool applyOnStart = true;
        [SerializeField] private bool includeInResetTemplate = true;

        private bool _applied;

        private void Start()
        {
            if (applyOnStart)
            {
                StartCoroutine(ApplyWhenWorldReady());
            }
        }

        [ContextMenu("Apply Stamp Now")]
        public void ApplyStampNow()
        {
            ApplyStampInternal(logResult: true);
        }

        private IEnumerator ApplyWhenWorldReady()
        {
            var timeout = 240;
            while (timeout-- > 0)
            {
                targetWorld ??= Object.FindFirstObjectByType<VoxelWorld>();
                if (targetWorld != null && targetWorld.IsInitialized && targetWorld.HasOriginalTemplate)
                {
                    break;
                }

                yield return null;
            }

            ApplyStampInternal(logResult: true);
        }

        private void ApplyStampInternal(bool logResult)
        {
            if (_applied || stamp == null)
            {
                return;
            }

            targetWorld ??= Object.FindFirstObjectByType<VoxelWorld>();
            if (targetWorld == null)
            {
                if (logResult)
                {
                    Debug.LogWarning("[VoxelStampPlacer] No VoxelWorld found.");
                }

                return;
            }

            var changed = 0;
            VoxelStampVoxel[] voxels = stamp.Voxels;
            for (int i = 0; i < voxels.Length; i++)
            {
                Vector3Int world = anchorWorldVoxel + voxels[i].LocalPosition;
                if (targetWorld.SetVoxel(world.x, world.y, world.z, voxels[i].MaterialId))
                {
                    changed++;
                }
            }

            if (includeInResetTemplate)
            {
                targetWorld.CaptureOriginalTemplate();
            }

            _applied = true;
            if (logResult)
            {
                Debug.Log($"[VoxelStampPlacer] Applied '{stamp.name}' at {anchorWorldVoxel}. Voxels changed: {changed}.");
            }
        }
    }
}

