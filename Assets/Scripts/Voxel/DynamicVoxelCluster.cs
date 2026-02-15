using UnityEngine;

namespace Suburbia.Voxel
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class DynamicVoxelCluster : MonoBehaviour
    {
        private ClusterVoxelData[] _voxels;
        private Rigidbody _rigidbody;
        private Mesh _runtimeMesh;
        private float _spawnTime;
        private float _sleepStartTime = -1f;
        private float _lastImpactTime = -10f;

        public Vector3Int OriginVoxel { get; private set; }
        public byte DominantMaterial { get; private set; }
        public int ColliderCount { get; private set; }
        public Rigidbody Rigidbody => _rigidbody;
        public float SpawnTime => _spawnTime;
        public float Age => Time.time - _spawnTime;
        public ClusterVoxelData[] Voxels => _voxels;

        public void Initialize(Vector3Int originVoxel, ClusterVoxelData[] voxels, Rigidbody rigidbody, int colliderCount, byte dominantMaterial)
        {
            OriginVoxel = originVoxel;
            _voxels = voxels;
            _rigidbody = rigidbody;
            ColliderCount = colliderCount;
            DominantMaterial = dominantMaterial;
            _spawnTime = Time.time;
            _sleepStartTime = -1f;
        }

        public void SetRuntimeMesh(Mesh mesh)
        {
            _runtimeMesh = mesh;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            if (speed < 1.25f)
            {
                return;
            }

            if (Time.time - _lastImpactTime < 0.08f)
            {
                return;
            }

            _lastImpactTime = Time.time;
            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            DestructionAudio.Instance?.PlayImpact(DominantMaterial, point, speed);
            DestructionVFX.Instance?.PlayImpactBurst(point, DominantMaterial, speed);
        }

        public bool IsReadyToFreeze(float sleepDelaySeconds)
        {
            if (_rigidbody == null)
            {
                return false;
            }

            if (_rigidbody.IsSleeping())
            {
                if (_sleepStartTime < 0f)
                {
                    _sleepStartTime = Time.time;
                }

                return Time.time - _sleepStartTime >= sleepDelaySeconds;
            }

            _sleepStartTime = -1f;
            return false;
        }

        public void ForceSleep()
        {
            if (_rigidbody != null)
            {
                _rigidbody.Sleep();
            }
        }

        public bool TryMapLocalVoxelToWorld(ClusterVoxelData voxel, out Vector3Int worldVoxel)
        {
            float voxelSize = GameConfig.VoxelWorldSize;
            Vector3 centerLocal = new Vector3(
                (voxel.LocalVoxel.x + 0.5f) * voxelSize,
                (voxel.LocalVoxel.y + 0.5f) * voxelSize,
                (voxel.LocalVoxel.z + 0.5f) * voxelSize);

            Vector3 centerWorld = transform.TransformPoint(centerLocal);
            worldVoxel = CenterWorldToVoxel(centerWorld);

            return worldVoxel.x >= 0 &&
                   worldVoxel.y >= 0 &&
                   worldVoxel.z >= 0 &&
                   worldVoxel.x < GameConfig.WorldSizeX &&
                   worldVoxel.y < GameConfig.WorldSizeY &&
                   worldVoxel.z < GameConfig.WorldSizeZ;
        }

        private static Vector3Int CenterWorldToVoxel(Vector3 centerWorld)
        {
            float inv = 1f / GameConfig.VoxelWorldSize;
            return new Vector3Int(
                Mathf.RoundToInt((centerWorld.x * inv) - 0.5f),
                Mathf.RoundToInt((centerWorld.y * inv) - 0.5f),
                Mathf.RoundToInt((centerWorld.z * inv) - 0.5f));
        }

        private void OnDestroy()
        {
            if (_runtimeMesh != null)
            {
                Destroy(_runtimeMesh);
                _runtimeMesh = null;
            }
        }
    }
}
