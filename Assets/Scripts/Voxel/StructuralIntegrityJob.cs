using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Suburbia.Voxel
{
    [BurstCompile]
    public struct StructuralIntegrityJob : IJob
    {
        [ReadOnly] public NativeArray<int3> Positions;
        [ReadOnly] public NativeArray<byte> IsAnchor;
        [ReadOnly] public NativeParallelHashMap<int3, int> PositionLookup;

        public NativeList<int> DetachedVoxelIndices;
        public NativeList<int2> ComponentRanges;

        public void Execute()
        {
            int count = Positions.Length;
            if (count == 0)
            {
                return;
            }

            var parent = new NativeArray<int>(count, Allocator.Temp);
            var rank = new NativeArray<byte>(count, Allocator.Temp);
            var rootHasAnchor = new NativeArray<byte>(count, Allocator.Temp);

            for (int i = 0; i < count; i++)
            {
                parent[i] = i;
                rank[i] = 0;
            }

            for (int i = 0; i < count; i++)
            {
                int3 p = Positions[i];
                TryUnionIfPresent(i, p + new int3(1, 0, 0), parent, rank);
                TryUnionIfPresent(i, p + new int3(0, 1, 0), parent, rank);
                TryUnionIfPresent(i, p + new int3(0, 0, 1), parent, rank);
            }

            for (int i = 0; i < count; i++)
            {
                int root = Find(i, parent);
                if (IsAnchor[i] != 0)
                {
                    rootHasAnchor[root] = 1;
                }
            }

            var rootToComponent = new NativeParallelHashMap<int, int>(count, Allocator.Temp);
            for (int i = 0; i < count; i++)
            {
                int root = Find(i, parent);
                if (rootHasAnchor[root] != 0)
                {
                    continue;
                }

                if (!rootToComponent.TryGetValue(root, out int componentId))
                {
                    componentId = ComponentRanges.Length;
                    rootToComponent.Add(root, componentId);
                    ComponentRanges.Add(new int2(DetachedVoxelIndices.Length, 0));
                }

                DetachedVoxelIndices.Add(i);
                int2 range = ComponentRanges[componentId];
                range.y += 1;
                ComponentRanges[componentId] = range;
            }

            rootToComponent.Dispose();
            rootHasAnchor.Dispose();
            rank.Dispose();
            parent.Dispose();
        }

        private void TryUnionIfPresent(int idxA, int3 neighborPos, NativeArray<int> parent, NativeArray<byte> rank)
        {
            if (!PositionLookup.TryGetValue(neighborPos, out int idxB))
            {
                return;
            }

            if (idxB <= idxA)
            {
                return;
            }

            Union(idxA, idxB, parent, rank);
        }

        private static int Find(int x, NativeArray<int> parent)
        {
            int p = parent[x];
            while (p != parent[p])
            {
                p = parent[p];
            }

            int root = p;
            int current = x;
            while (parent[current] != current)
            {
                int next = parent[current];
                parent[current] = root;
                current = next;
            }

            return root;
        }

        private static void Union(int a, int b, NativeArray<int> parent, NativeArray<byte> rank)
        {
            int rootA = Find(a, parent);
            int rootB = Find(b, parent);
            if (rootA == rootB)
            {
                return;
            }

            byte rankA = rank[rootA];
            byte rankB = rank[rootB];
            if (rankA < rankB)
            {
                parent[rootA] = rootB;
            }
            else if (rankA > rankB)
            {
                parent[rootB] = rootA;
            }
            else
            {
                parent[rootB] = rootA;
                rank[rootA] = (byte)(rankA + 1);
            }
        }
    }
}
