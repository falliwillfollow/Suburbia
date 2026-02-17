using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Suburbia.Voxel
{
    public sealed class InGameValidationHub : MonoBehaviour
    {
        private readonly StringBuilder _sb = new(1024);

        private VoxelWorld _world;
        private FirstPersonController _firstPerson;
        private QuickFlyController _fly;
        private DoorKnockingNpcController _doorNpc;

        private bool _showHud = true;
        private float _smoothedFps = 60f;
        private int _cachedRenderedChunks;
        private int _cachedColliderChunks;
        private int _cachedVertices;
        private int _cachedTriangles;
        private int _cachedActiveClusters;
        private float _nextMeshSampleTime;
        private int _viewIndex;

        private readonly (Vector3 posVoxel, Vector3 lookVoxel, string name)[] _views =
        {
            (new Vector3(24f, 8f, 128f), new Vector3(260f, 8f, 128f), "Street Axis"),
            (new Vector3(36f, 12f, 72f), new Vector3(120f, 8f, 128f), "South Liminal"),
            (new Vector3(36f, 12f, 184f), new Vector3(120f, 8f, 128f), "North Liminal"),
            (new Vector3(156f, 18f, 128f), new Vector3(300f, 10f, 128f), "Long Void"),
            (new Vector3(292f, 14f, 128f), new Vector3(64f, 8f, 128f), "Deep Block"),
        };

        private void Start()
        {
            CacheReferences();
            TeleportToView(0);
        }

        private void Update()
        {
            CacheReferences();
            HandleHotkeys();

            float currentFps = 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            _smoothedFps = Mathf.Lerp(_smoothedFps, currentFps, 0.1f);

            if (Time.unscaledTime >= _nextMeshSampleTime)
            {
                SampleMeshStats();
                _nextMeshSampleTime = Time.unscaledTime + 0.5f;
            }
        }

        private void OnGUI()
        {
            if (!_showHud)
            {
                return;
            }

            GUI.Box(new Rect(10f, 10f, 600f, 290f), "Validation Hub");

            _sb.Clear();
            _sb.AppendLine("F1 Toggle HUD | F2 Remesh All | F4 Cycle View | F6 Screenshot");
            _sb.AppendLine("Mouse MiddleClick lock look | Esc unlock | WASD/Arrows move | Shift sprint | Space jump");
            _sb.AppendLine("Edit: LMB destroy brush | Shift+LMB beam cut | RMB place voxel | 1-0 material | Scroll brush size");
            _sb.AppendLine("Persistence: F5 Save | F9 Load | F12 Reset");
            _sb.AppendLine();
            _sb.Append("FPS: ").Append(_smoothedFps.ToString("0.0")).AppendLine();
            _sb.Append("World chunks: ").Append(_world != null ? _world.Chunks.Count : 0).AppendLine();
            _sb.Append("Rendered chunks: ").Append(_cachedRenderedChunks).AppendLine();
            _sb.Append("Chunks w/ colliders: ").Append(_cachedColliderChunks).AppendLine();
            _sb.Append("Mesh verts/tris: ").Append(_cachedVertices).Append(" / ").Append(_cachedTriangles).AppendLine();
            _sb.Append("Active clusters: ").Append(_cachedActiveClusters).AppendLine();
            _sb.Append("Viewpoint: ").Append(_views[_viewIndex].name).AppendLine();
            if (_doorNpc != null)
            {
                _sb.Append("Door NPC route/doors: ").Append(_doorNpc.RouteCount).Append(" / ").Append(_doorNpc.DoorStopCount).AppendLine();
                _sb.Append("Door NPC active house: ").Append(_doorNpc.ActiveDoorHouseIndex).AppendLine();
            }
            else
            {
                _sb.Append("Door NPC: not found").AppendLine();
            }

            _sb.Append("Resident NPCs: ").Append(HouseResidentNpcController.RegisteredCount).AppendLine();

            Transform activeTransform = GetActivePlayerTransform();
            if (activeTransform != null)
            {
                Vector3 pos = activeTransform.position;
                Vector3 voxelPos = pos / GameConfig.VoxelWorldSize;
                _sb.Append("Player world(m): ").Append(pos.ToString("F2")).AppendLine();
                _sb.Append("Player voxel: ").Append(voxelPos.ToString("F1")).AppendLine();
            }

            GUI.Label(new Rect(20f, 40f, 580f, 260f), _sb.ToString());
        }

        private void HandleHotkeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f1Key.wasPressedThisFrame)
            {
                _showHud = !_showHud;
            }

            if (keyboard.f2Key.wasPressedThisFrame && _world != null)
            {
                _world.MarkAllDirty();
            }

            if (keyboard.f4Key.wasPressedThisFrame)
            {
                _viewIndex = (_viewIndex + 1) % _views.Length;
                TeleportToView(_viewIndex);
            }

            if (keyboard.f6Key.wasPressedThisFrame)
            {
                string file = $"ValidationShot_{System.DateTime.Now:yyyyMMdd_HHmmss}.png";
                ScreenCapture.CaptureScreenshot(file);
            }
        }

        private void TeleportToView(int index)
        {
            (Vector3 posVoxel, Vector3 lookVoxel, _) = _views[index];
            Vector3 pos = posVoxel * GameConfig.VoxelWorldSize;
            Vector3 look = lookVoxel * GameConfig.VoxelWorldSize;

            if (_firstPerson != null)
            {
                _firstPerson.TeleportToWorldPose(pos, look);
                return;
            }

            if (_fly != null)
            {
                _fly.transform.position = pos;
                Vector3 forward = (look - pos).normalized;
                if (forward.sqrMagnitude > 0.0001f)
                {
                    _fly.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
                    _fly.SnapLookToCurrentRotation();
                }
            }
        }

        private void CacheReferences()
        {
            if (_world == null)
            {
                _world = Object.FindFirstObjectByType<VoxelWorld>();
            }

            if (_firstPerson == null)
            {
                _firstPerson = Object.FindFirstObjectByType<FirstPersonController>();
            }

            if (_fly == null)
            {
                _fly = Object.FindFirstObjectByType<QuickFlyController>();
            }

            if (_doorNpc == null)
            {
                _doorNpc = Object.FindFirstObjectByType<DoorKnockingNpcController>();
            }
        }

        private Transform GetActivePlayerTransform()
        {
            if (_firstPerson != null)
            {
                return _firstPerson.transform;
            }

            if (_fly != null)
            {
                return _fly.transform;
            }

            return null;
        }

        private void SampleMeshStats()
        {
            _cachedRenderedChunks = 0;
            _cachedColliderChunks = 0;
            _cachedVertices = 0;
            _cachedTriangles = 0;
            _cachedActiveClusters = 0;

            ChunkRenderer[] chunkRenderers = Object.FindObjectsByType<ChunkRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < chunkRenderers.Length; i++)
            {
                MeshFilter mf = chunkRenderers[i].GetComponent<MeshFilter>();
                MeshCollider mc = chunkRenderers[i].GetComponent<MeshCollider>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;

                if (mesh != null && mesh.vertexCount > 0)
                {
                    _cachedRenderedChunks++;
                    _cachedVertices += mesh.vertexCount;
                    _cachedTriangles += mesh.triangles.Length / 3;
                }

                if (mc != null && mc.sharedMesh != null)
                {
                    _cachedColliderChunks++;
                }
            }

            ClusterManager manager = Object.FindFirstObjectByType<ClusterManager>();
            if (manager != null)
            {
                _cachedActiveClusters = manager.ActiveClusterCount;
            }
        }
    }
}
