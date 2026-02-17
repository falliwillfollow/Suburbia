using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Suburbia.Voxel
{
    public sealed class EditTool : MonoBehaviour
    {
        private enum EditKind
        {
            DestroySphere,
            PlaceSingle,
            DestroyBeam
        }

        private struct PendingEdit
        {
            public EditKind Kind;
            public Vector3Int CenterVoxel;
            public Vector3Int SecondaryVoxel;
            public int BrushRadius;
            public byte MaterialId;
        }

        [SerializeField] private float maxEditDistance = 12f;

        private readonly Queue<PendingEdit> _pendingEdits = new();

        private VoxelWorld _world;
        private Camera _camera;
        private EditPreview _preview;
        private DestructionVFX _vfx;
        private DestructionAudio _audio;
        private int _lastBatchFrame = -1000;
        private int _brushRadius = GameConfig.DefaultBrushRadius;
        private byte _selectedMaterial = (byte)MaterialId.Wood;
        private bool _hasBeamStart;
        private Vector3Int _beamStartVoxel;

        public int BrushRadius => _brushRadius;
        public byte SelectedMaterial => _selectedMaterial;
        public string SelectedMaterialName => VoxelMaterialTable.Table[_selectedMaterial].Name;

        private void Awake()
        {
            _world = Object.FindFirstObjectByType<VoxelWorld>();
            _camera = GetComponentInChildren<Camera>();
            _preview = GetComponent<EditPreview>();
            _vfx = Object.FindFirstObjectByType<DestructionVFX>();
            _audio = Object.FindFirstObjectByType<DestructionAudio>();
            if (_preview == null)
            {
                _preview = gameObject.AddComponent<EditPreview>();
            }
        }

        private void Update()
        {
            if (_world == null)
            {
                _world = Object.FindFirstObjectByType<VoxelWorld>();
            }

            if (_camera == null)
            {
                _camera = GetComponentInChildren<Camera>();
            }

            if (_vfx == null)
            {
                _vfx = Object.FindFirstObjectByType<DestructionVFX>();
            }

            if (_audio == null)
            {
                _audio = Object.FindFirstObjectByType<DestructionAudio>();
            }

            if (_world == null || _camera == null)
            {
                return;
            }

            HandleMaterialSelection();
            HandleBrushAdjust();

            if (TryGetTarget(out Vector3Int destroyVoxel, out Vector3Int placeVoxel))
            {
                HandleEditInput(destroyVoxel, placeVoxel);
            }
            else
            {
                _preview.Hide();
            }

            ApplyQueuedEditsIfReady();
        }

        private void HandleEditInput(Vector3Int destroyVoxel, Vector3Int placeVoxel)
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (mouse == null || keyboard == null)
            {
                return;
            }

            bool shiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            if (shiftHeld && mouse.leftButton.wasPressedThisFrame)
            {
                if (!_hasBeamStart)
                {
                    _beamStartVoxel = destroyVoxel;
                    _hasBeamStart = true;
                    _preview.ShowDestroy(destroyVoxel, _brushRadius);
                    return;
                }

                _pendingEdits.Enqueue(new PendingEdit
                {
                    Kind = EditKind.DestroyBeam,
                    CenterVoxel = _beamStartVoxel,
                    SecondaryVoxel = destroyVoxel,
                    BrushRadius = _brushRadius,
                    MaterialId = (byte)MaterialId.Air
                });
                _hasBeamStart = false;
                _preview.ShowDestroy(destroyVoxel, _brushRadius);
                return;
            }

            if (mouse.leftButton.isPressed && !shiftHeld)
            {
                _preview.ShowDestroy(destroyVoxel, _brushRadius);
                _pendingEdits.Enqueue(new PendingEdit
                {
                    Kind = EditKind.DestroySphere,
                    CenterVoxel = destroyVoxel,
                    SecondaryVoxel = default,
                    BrushRadius = _brushRadius,
                    MaterialId = (byte)MaterialId.Air
                });
                return;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                _hasBeamStart = false;
                _pendingEdits.Enqueue(new PendingEdit
                {
                    Kind = EditKind.PlaceSingle,
                    CenterVoxel = placeVoxel,
                    SecondaryVoxel = default,
                    BrushRadius = 0,
                    MaterialId = _selectedMaterial
                });
            }

            _preview.ShowPlace(placeVoxel);
        }

        private void ApplyQueuedEditsIfReady()
        {
            if (_pendingEdits.Count == 0)
            {
                return;
            }

            if (Time.frameCount - _lastBatchFrame < GameConfig.EditBatchFrameInterval)
            {
                return;
            }

            int editsThisBatch = 0;
            while (_pendingEdits.Count > 0 && editsThisBatch < GameConfig.MaxEditsPerBatch)
            {
                PendingEdit edit = _pendingEdits.Dequeue();
                switch (edit.Kind)
                {
                    case EditKind.DestroySphere:
                        ApplyDestroySphere(edit.CenterVoxel, edit.BrushRadius, out int removedSphere, out byte matSphere);
                        PlayRemovalFeedback(edit.CenterVoxel, matSphere, removedSphere);
                        break;
                    case EditKind.DestroyBeam:
                        ApplyDestroyBeam(edit.CenterVoxel, edit.SecondaryVoxel, edit.BrushRadius, out int removedBeam, out byte matBeam);
                        Vector3Int center = (edit.CenterVoxel + edit.SecondaryVoxel) / 2;
                        PlayRemovalFeedback(center, matBeam, removedBeam);
                        break;
                    default:
                        _world.SetVoxel(edit.CenterVoxel.x, edit.CenterVoxel.y, edit.CenterVoxel.z, edit.MaterialId);
                        break;
                }

                editsThisBatch++;
            }

            _lastBatchFrame = Time.frameCount;
        }

        private void ApplyDestroySphere(Vector3Int centerVoxel, int radius, out int removedCount, out byte dominantMaterial)
        {
            removedCount = 0;
            int[] removedByMat = new int[VoxelMaterialTable.Table.Length];

            int r2 = radius * radius;
            for (int z = -radius; z <= radius; z++)
            {
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        int d2 = x * x + y * y + z * z;
                        if (d2 > r2)
                        {
                            continue;
                        }

                        int vx = centerVoxel.x + x;
                        int vy = centerVoxel.y + y;
                        int vz = centerVoxel.z + z;
                        TryRemoveVoxel(vx, vy, vz, removedByMat, ref removedCount);
                    }
                }
            }

            dominantMaterial = FindDominantMaterial(removedByMat);
        }

        private void ApplyDestroyBeam(
            Vector3Int startVoxel,
            Vector3Int endVoxel,
            int radius,
            out int removedCount,
            out byte dominantMaterial)
        {
            removedCount = 0;
            int[] removedByMat = new int[VoxelMaterialTable.Table.Length];

            float beamRadius = Mathf.Max(0.75f, radius);
            Vector3 start = new Vector3(startVoxel.x + 0.5f, startVoxel.y + 0.5f, startVoxel.z + 0.5f);
            Vector3 end = new Vector3(endVoxel.x + 0.5f, endVoxel.y + 0.5f, endVoxel.z + 0.5f);

            int minX = Mathf.Min(startVoxel.x, endVoxel.x) - radius;
            int minY = Mathf.Min(startVoxel.y, endVoxel.y) - radius;
            int minZ = Mathf.Min(startVoxel.z, endVoxel.z) - radius;
            int maxX = Mathf.Max(startVoxel.x, endVoxel.x) + radius;
            int maxY = Mathf.Max(startVoxel.y, endVoxel.y) + radius;
            int maxZ = Mathf.Max(startVoxel.z, endVoxel.z) + radius;

            float r2 = beamRadius * beamRadius;
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        Vector3 center = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
                        float d2 = DistanceSquaredPointToSegment(center, start, end);
                        if (d2 > r2)
                        {
                            continue;
                        }

                        TryRemoveVoxel(x, y, z, removedByMat, ref removedCount);
                    }
                }
            }

            dominantMaterial = FindDominantMaterial(removedByMat);
        }

        private void TryRemoveVoxel(int vx, int vy, int vz, int[] removedByMat, ref int removedCount)
        {
            byte existing = _world.GetVoxel(vx, vy, vz);
            if (existing == (byte)MaterialId.Air)
            {
                return;
            }

            if (!_world.SetVoxel(vx, vy, vz, (byte)MaterialId.Air))
            {
                return;
            }

            if (existing < removedByMat.Length)
            {
                removedByMat[existing]++;
            }

            removedCount++;
        }

        private void PlayRemovalFeedback(Vector3Int centerVoxel, byte materialId, int removedCount)
        {
            if (removedCount <= 0)
            {
                return;
            }

            _vfx?.PlayVoxelRemovalBurst(centerVoxel, materialId, removedCount);
            Vector3 world = VoxelMath.VoxelToWorldCenter(centerVoxel);
            float intensity = Mathf.Clamp01(removedCount / 20f);
            _audio?.PlayVoxelDestroy(materialId, world, intensity);
        }

        private static byte FindDominantMaterial(int[] removedByMat)
        {
            int bestCount = 0;
            byte bestMat = (byte)MaterialId.Brick;
            for (byte i = 1; i < removedByMat.Length; i++)
            {
                if (removedByMat[i] > bestCount)
                {
                    bestCount = removedByMat[i];
                    bestMat = i;
                }
            }

            return bestMat;
        }

        private static float DistanceSquaredPointToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            if (lengthSq <= 0.0001f)
            {
                return (point - a).sqrMagnitude;
            }

            float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / lengthSq);
            Vector3 closest = a + (ab * t);
            return (point - closest).sqrMagnitude;
        }

        private bool TryGetTarget(out Vector3Int destroyVoxel, out Vector3Int placeVoxel)
        {
            destroyVoxel = default;
            placeVoxel = default;

            Ray ray = _camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, maxEditDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            Vector3 insidePoint = hit.point - (hit.normal * 0.01f);
            Vector3 outsidePoint = hit.point + (hit.normal * 0.01f);
            destroyVoxel = VoxelMath.WorldToVoxel(insidePoint);
            placeVoxel = VoxelMath.WorldToVoxel(outsidePoint);
            return true;
        }

        private void HandleBrushAdjust()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (scrollY > 0f)
            {
                _brushRadius = Mathf.Min(GameConfig.MaxBrushRadius, _brushRadius + 1);
            }
            else if (scrollY < 0f)
            {
                _brushRadius = Mathf.Max(1, _brushRadius - 1);
            }
        }

        private void HandleMaterialSelection()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.digit1Key.wasPressedThisFrame) _selectedMaterial = 1;
            if (keyboard.digit2Key.wasPressedThisFrame) _selectedMaterial = 2;
            if (keyboard.digit3Key.wasPressedThisFrame) _selectedMaterial = 3;
            if (keyboard.digit4Key.wasPressedThisFrame) _selectedMaterial = 4;
            if (keyboard.digit5Key.wasPressedThisFrame) _selectedMaterial = 5;
            if (keyboard.digit6Key.wasPressedThisFrame) _selectedMaterial = 6;
            if (keyboard.digit7Key.wasPressedThisFrame) _selectedMaterial = 7;
            if (keyboard.digit8Key.wasPressedThisFrame) _selectedMaterial = 8;
            if (keyboard.digit9Key.wasPressedThisFrame) _selectedMaterial = 9;
            if (keyboard.digit0Key.wasPressedThisFrame) _selectedMaterial = 10;
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(10f, 280f, 360f, 102f), "Edit Tool");
            GUI.Label(new Rect(20f, 304f, 340f, 20f), $"Material [{_selectedMaterial}]: {SelectedMaterialName}");
            GUI.Label(new Rect(20f, 324f, 340f, 20f), $"Brush Radius: {_brushRadius} (scroll)");
            GUI.Label(new Rect(20f, 344f, 340f, 20f), "Beam Cut: hold Shift + left click two points");
            if (_hasBeamStart)
            {
                GUI.Label(new Rect(20f, 362f, 340f, 20f), $"Beam Start: {_beamStartVoxel}");
            }
        }
    }
}
