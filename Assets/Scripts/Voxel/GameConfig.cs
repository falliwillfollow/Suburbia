using UnityEngine;

namespace Suburbia.Voxel
{
    public static class GameConfig
    {
        public const int ChunkSize = 16;
        public const int ChunkVoxelCount = ChunkSize * ChunkSize * ChunkSize;
        public const int PaddedChunkSize = ChunkSize + 2;
        public const int PaddedChunkVoxelCount = PaddedChunkSize * PaddedChunkSize * PaddedChunkSize;
        public const float VoxelWorldSize = 0.2f;

        public const int WorldChunksX = 20;
        public const int WorldChunksY = 2;
        public const int WorldChunksZ = 16;

        public const int WorldSizeX = WorldChunksX * ChunkSize;
        public const int WorldSizeY = WorldChunksY * ChunkSize;
        public const int WorldSizeZ = WorldChunksZ * ChunkSize;

        // Editing
        public const int MaxEditsPerBatch = 1;
        public const int EditBatchFrameInterval = 3;
        public const int DefaultBrushRadius = 2;
        public const int MaxBrushRadius = 5;

        // Structure
        public const int StructureCheckRadiusChunks = 2;
        public const int MinClusterVoxels = 4;
        public const int FractureThresholdVoxels = 100;
        public const int MaxFracturePieces = 6;

        // Dynamic clusters
        public const int MaxActiveClusters = 200;
        public const int MaxTotalClusterColliders = 2000;
        public const float ClusterSleepFreezeDelay = 0.75f;
        public const float ClusterMaxAge = 30f;
        public const float ClusterDrag = 0.1f;
        public const float ClusterAngularDrag = 0.5f;

        // LOD / Streaming
        public const float LODNearDistanceChunks = 14f;
        public const float LODFarDistanceChunks = 36f;
        public const float LODUpdateIntervalSeconds = 0.2f;
        public const int ChunkStreamRadius = 36;
    }

    public enum MaterialId : byte
    {
        Air = 0,
        Dirt = 1,
        Grass = 2,
        Concrete = 3,
        Brick = 4,
        Wood = 5,
        Metal = 6,
        Asphalt = 7,
        Gravel = 8,
        Shingle = 9,
        Glass = 10
    }
}
