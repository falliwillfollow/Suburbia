using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Suburbia.Voxel;
using UnityEngine;
using UnityEngine.TestTools;

public class VoxelPhase1PlayModeTests
{
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        foreach (var wr in Object.FindObjectsByType<WorldRenderer>(FindObjectsSortMode.None))
        {
            Object.Destroy(wr.gameObject);
        }

        foreach (var hub in Object.FindObjectsByType<InGameValidationHub>(FindObjectsSortMode.None))
        {
            Object.Destroy(hub.gameObject);
        }

        foreach (var fp in Object.FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None))
        {
            Object.Destroy(fp.gameObject);
        }

        foreach (var fly in Object.FindObjectsByType<QuickFlyController>(FindObjectsSortMode.None))
        {
            Object.Destroy(fly.gameObject);
        }

        foreach (var doorNpc in Object.FindObjectsByType<DoorKnockingNpcController>(FindObjectsSortMode.None))
        {
            Object.Destroy(doorNpc.gameObject);
        }

        foreach (var resident in Object.FindObjectsByType<HouseResidentNpcController>(FindObjectsSortMode.None))
        {
            Object.Destroy(resident.gameObject);
        }

        yield return null;
    }

    [UnityTest]
    public IEnumerator WorldBootstrapsWithExpectedChunkCountAndRenderers()
    {
        (VoxelWorld world, WorldRenderer renderer) = CreateWorld();
        yield return null;

        Assert.IsTrue(world.IsInitialized);
        int expectedChunkCount = GameConfig.WorldChunksX * GameConfig.WorldChunksY * GameConfig.WorldChunksZ;
        Assert.AreEqual(expectedChunkCount, world.Chunks.Count);

        var chunkRenderers = renderer.GetComponentsInChildren<ChunkRenderer>();
        Assert.AreEqual(expectedChunkCount, chunkRenderers.Length);
    }

    [UnityTest]
    public IEnumerator MaterialTableMatchesPhase1Palette()
    {
        (VoxelWorld _, WorldRenderer __) = CreateWorld();
        yield return null;

        Assert.AreEqual(11, VoxelMaterialTable.Table.Length);

        AssertMaterial(0, "Air", new Color32(0, 0, 0, 0));
        AssertMaterial(1, "Dirt", new Color32(120, 85, 50, 255));
        AssertMaterial(2, "Grass", new Color32(60, 130, 40, 255));
        AssertMaterial(3, "Concrete", new Color32(160, 160, 155, 255));
        AssertMaterial(4, "Brick", new Color32(160, 70, 50, 255));
        AssertMaterial(5, "Wood", new Color32(140, 100, 55, 255));
        AssertMaterial(6, "Metal", new Color32(180, 185, 190, 255));
        AssertMaterial(7, "Asphalt", new Color32(50, 50, 55, 255));
        AssertMaterial(8, "Gravel", new Color32(140, 135, 125, 255));
        AssertMaterial(9, "Shingle", new Color32(80, 60, 50, 255));
        AssertMaterial(10, "Glass", new Color32(178, 206, 224, 255));
    }

    [UnityTest]
    public IEnumerator WorldContainsKeyPhase1LayoutFeatures()
    {
        (VoxelWorld world, WorldRenderer _) = CreateWorld();
        yield return null;

        AssertVoxel(world, TestSceneBuilder.RoadBaseProbe, MaterialId.Gravel);
        AssertVoxel(world, TestSceneBuilder.RoadSurfaceProbe, MaterialId.Asphalt);
        AssertVoxel(world, TestSceneBuilder.SouthSidewalkProbe, MaterialId.Concrete);
        AssertVoxel(world, TestSceneBuilder.NorthSidewalkProbe, MaterialId.Concrete);

        AssertVoxel(world, TestSceneBuilder.SouthHouseWallProbe, MaterialId.Brick);
        AssertVoxel(world, TestSceneBuilder.SouthHouseInnerWallProbe, MaterialId.Wood);
        AssertVoxel(world, TestSceneBuilder.SouthHouseWindowProbe, MaterialId.Glass);
        AssertVoxel(world, TestSceneBuilder.SouthHouseRoofProbe, MaterialId.Shingle);

        AssertVoxel(world, TestSceneBuilder.StreetLightProbe, MaterialId.Metal);
        AssertVoxel(world, TestSceneBuilder.MailboxProbe, MaterialId.Metal);
        AssertVoxel(world, TestSceneBuilder.FenceProbe, MaterialId.Wood);
        AssertVoxel(world, TestSceneBuilder.TreeCanopyProbe, MaterialId.Grass);
    }

    [UnityTest]
    public IEnumerator DirtyBorderCopyMatchesNeighborInteriorAcrossChunkSeams()
    {
        (VoxelWorld world, WorldRenderer _) = CreateWorld();
        yield return null;

        var offsets = new List<(Vector3Int delta, VoxelDirection dirThis, VoxelDirection dirNeighbor)>
        {
            (Vector3Int.right, VoxelDirection.PosX, VoxelDirection.NegX),
            (Vector3Int.up, VoxelDirection.PosY, VoxelDirection.NegY),
            (new Vector3Int(0, 0, 1), VoxelDirection.PosZ, VoxelDirection.NegZ),
        };

        foreach (KeyValuePair<Vector3Int, ChunkData> kvp in world.Chunks)
        {
            Vector3Int coord = kvp.Key;
            ChunkData chunk = kvp.Value;

            foreach (var offset in offsets)
            {
                Vector3Int nCoord = coord + offset.delta;
                if (!world.TryGetChunk(nCoord, out ChunkData neighbor))
                {
                    continue;
                }

                AssertBordersMatch(chunk, neighbor, offset.dirThis, offset.dirNeighbor, coord, nCoord);
            }
        }
    }

    [UnityTest]
    public IEnumerator ChunkMeshesAreGeneratedForSolidChunks()
    {
        (VoxelWorld _, WorldRenderer renderer) = CreateWorld();
        yield return null;

        ChunkRenderer[] chunkRenderers = renderer.GetComponentsInChildren<ChunkRenderer>();
        int nonEmptyMeshes = 0;
        foreach (ChunkRenderer cr in chunkRenderers)
        {
            MeshFilter mf = cr.GetComponent<MeshFilter>();
            if (mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
            {
                nonEmptyMeshes++;
            }
        }

        Assert.Greater(nonEmptyMeshes, 15, "Expected at least the full lower chunk layer to produce visible meshes.");
    }

    [UnityTest]
    public IEnumerator ChunkCollidersAreGeneratedAndConfiguredNonConvex()
    {
        (VoxelWorld _, WorldRenderer renderer) = CreateWorld();
        yield return null;

        ChunkRenderer[] chunkRenderers = renderer.GetComponentsInChildren<ChunkRenderer>();
        int collidersWithMesh = 0;
        foreach (ChunkRenderer cr in chunkRenderers)
        {
            MeshCollider mc = cr.GetComponent<MeshCollider>();
            Assert.IsNotNull(mc);
            Assert.IsFalse(mc.convex);
            if (mc.sharedMesh != null)
            {
                collidersWithMesh++;
            }
        }

        Assert.Greater(collidersWithMesh, 15, "Expected most lower chunks to have static collision meshes.");
    }

    [UnityTest]
    public IEnumerator RuntimeBootstrapSpawnsFirstPersonController()
    {
        MethodInfo bootstrapMethod = typeof(VoxelBootstrap).GetMethod("EnsureRuntimeSetup", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(bootstrapMethod);
        bootstrapMethod.Invoke(null, null);

        yield return null;

        FirstPersonController fp = Object.FindFirstObjectByType<FirstPersonController>();
        Assert.IsNotNull(fp, "Expected Phase 2 bootstrap to spawn a first-person player.");

        Rigidbody rb = fp.GetComponent<Rigidbody>();
        CapsuleCollider capsule = fp.GetComponent<CapsuleCollider>();
        Assert.IsNotNull(rb);
        Assert.IsNotNull(capsule);
        Assert.IsTrue(rb.useGravity);
        Assert.IsTrue(rb.freezeRotation);
    }

    [UnityTest]
    public IEnumerator NpcDoorRouteBuildsAndBootstrapSpawnsDoorKnocker()
    {
        var route = new List<NpcPatrolStop>();
        TestSceneBuilder.BuildNpcDoorPatrolRoute(route);
        Assert.GreaterOrEqual(route.Count, 8);

        int doorStops = 0;
        var seenHouseIndices = new HashSet<int>();
        for (int i = 0; i < route.Count; i++)
        {
            if (route[i].IsDoor)
            {
                doorStops++;
                Assert.GreaterOrEqual(route[i].HouseIndex, 0);
                seenHouseIndices.Add(route[i].HouseIndex);
            }
        }

        Assert.AreEqual(6, doorStops, "Expected one door stop per house (3 south + 3 north).");
        Assert.AreEqual(6, seenHouseIndices.Count, "Expected one unique house index per door stop.");

        var residentPlans = new List<HouseResidentPlan>();
        TestSceneBuilder.BuildHouseResidentPlans(residentPlans);
        Assert.AreEqual(6, residentPlans.Count, "Expected one resident plan per house.");

        MethodInfo bootstrapMethod = typeof(VoxelBootstrap).GetMethod("EnsureRuntimeSetup", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(bootstrapMethod);
        bootstrapMethod.Invoke(null, null);

        yield return null;

        DoorKnockingNpcController npc = Object.FindFirstObjectByType<DoorKnockingNpcController>();
        Assert.IsNotNull(npc, "Expected runtime bootstrap to spawn the door-knocking NPC.");
        Assert.AreEqual(6, npc.DoorStopCount);
        Assert.AreEqual(6, HouseResidentNpcController.RegisteredCount, "Expected one resident NPC per house.");
    }

    [UnityTest]
    public IEnumerator SaveLoadRoundTripRestoresSavedEdits()
    {
        (VoxelWorld world, WorldRenderer _) = CreateWorld();
        yield return null;

        Vector3Int target = TestSceneBuilder.PersistenceProbe;
        Assert.AreEqual((byte)MaterialId.Brick, world.GetVoxel(target.x, target.y, target.z));

        world.SetVoxel(target.x, target.y, target.z, (byte)MaterialId.Air);

        string path = Path.Combine(Application.temporaryCachePath, $"phase4-roundtrip-{System.Guid.NewGuid():N}.bin");
        bool saved = ChunkSerializer.Save(world, path, out _, out _);
        Assert.IsTrue(saved);

        world.SetVoxel(target.x, target.y, target.z, (byte)MaterialId.Wood);
        Assert.AreEqual((byte)MaterialId.Wood, world.GetVoxel(target.x, target.y, target.z));

        bool loaded = ChunkSerializer.Load(world, path, out _);
        Assert.IsTrue(loaded);
        Assert.AreEqual((byte)MaterialId.Air, world.GetVoxel(target.x, target.y, target.z));

        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    [UnityTest]
    public IEnumerator ResetRestoresOriginalTemplate()
    {
        (VoxelWorld world, WorldRenderer _) = CreateWorld();
        yield return null;

        Vector3Int target = TestSceneBuilder.PersistenceProbe;
        Assert.AreEqual((byte)MaterialId.Brick, world.GetVoxel(target.x, target.y, target.z));

        world.SetVoxel(target.x, target.y, target.z, (byte)MaterialId.Air);
        Assert.AreEqual((byte)MaterialId.Air, world.GetVoxel(target.x, target.y, target.z));

        bool reset = world.RestoreFromOriginalTemplate();
        Assert.IsTrue(reset);
        Assert.AreEqual((byte)MaterialId.Brick, world.GetVoxel(target.x, target.y, target.z));
    }

    [UnityTest]
    public IEnumerator StructuralCheckFlagsDetachedChimneyAfterBaseRemoval()
    {
        var root = new GameObject("Phase5ValidationWorld");
        var world = root.AddComponent<VoxelWorld>();
        root.AddComponent<WorldRenderer>();
        root.AddComponent<StructureCheckScheduler>();
        yield return null;
        yield return null;

        Vector3Int chimneyBaseMin = TestSceneBuilder.PrimaryChimneyBaseMin;
        Vector3Int chimneyBaseMax = TestSceneBuilder.PrimaryChimneyBaseMax;
        Vector3Int chimneyProbe = TestSceneBuilder.PrimaryChimneyProbe;

        for (int y = chimneyBaseMin.y; y <= chimneyBaseMax.y; y++)
        {
            for (int z = chimneyBaseMin.z; z <= chimneyBaseMax.z; z++)
            {
                for (int x = chimneyBaseMin.x; x <= chimneyBaseMax.x; x++)
                {
                    world.SetVoxel(x, y, z, (byte)MaterialId.Air);
                }
            }
        }

        bool detachedOrSpawned = false;
        const int maxWaitFrames = 60;
        int waitedFrames = 0;
        for (; waitedFrames < maxWaitFrames; waitedFrames++)
        {
            bool detached = world.GetDetached(chimneyProbe.x, chimneyProbe.y, chimneyProbe.z);
            bool removedFromWorld = world.GetVoxel(chimneyProbe.x, chimneyProbe.y, chimneyProbe.z) == (byte)MaterialId.Air;
            if (detached || removedFromWorld)
            {
                detachedOrSpawned = true;
                break;
            }

            yield return null;
        }

        Assert.IsTrue(
            detachedOrSpawned,
            $"Expected upper chimney to detach or spawn dynamically within {maxWaitFrames} frames (waited {waitedFrames}).");
    }

    private static (VoxelWorld, WorldRenderer) CreateWorld()
    {
        var root = new GameObject("PhaseValidationWorld");
        var world = root.AddComponent<VoxelWorld>();
        var renderer = root.AddComponent<WorldRenderer>();
        return (world, renderer);
    }

    private static void AssertMaterial(int id, string expectedName, Color32 expectedColor)
    {
        MaterialProperties m = VoxelMaterialTable.Table[id];
        Assert.AreEqual(expectedName, m.Name);
        Assert.AreEqual(expectedColor.r, m.Color.r);
        Assert.AreEqual(expectedColor.g, m.Color.g);
        Assert.AreEqual(expectedColor.b, m.Color.b);
        Assert.AreEqual(expectedColor.a, m.Color.a);
    }

    private static void AssertVoxel(VoxelWorld world, Vector3Int voxel, MaterialId expected)
    {
        Assert.AreEqual((byte)expected, world.GetVoxel(voxel.x, voxel.y, voxel.z));
    }

    private static void AssertBordersMatch(
        ChunkData chunk,
        ChunkData neighbor,
        VoxelDirection thisSide,
        VoxelDirection neighborSide,
        Vector3Int coord,
        Vector3Int nCoord)
    {
        int max = GameConfig.ChunkSize;

        switch (thisSide)
        {
            case VoxelDirection.PosX:
                for (int y = 0; y < max; y++)
                {
                    for (int z = 0; z < max; z++)
                    {
                        byte padded = chunk.GetPaddedVoxel(GameConfig.PaddedChunkSize - 1, y + 1, z + 1);
                        byte interior = neighbor.GetVoxel(0, y, z);
                        Assert.AreEqual(interior, padded, $"PosX seam mismatch {coord} -> {nCoord} at y={y}, z={z}");
                    }
                }
                break;

            case VoxelDirection.PosY:
                for (int x = 0; x < max; x++)
                {
                    for (int z = 0; z < max; z++)
                    {
                        byte padded = chunk.GetPaddedVoxel(x + 1, GameConfig.PaddedChunkSize - 1, z + 1);
                        byte interior = neighbor.GetVoxel(x, 0, z);
                        Assert.AreEqual(interior, padded, $"PosY seam mismatch {coord} -> {nCoord} at x={x}, z={z}");
                    }
                }
                break;

            case VoxelDirection.PosZ:
                for (int x = 0; x < max; x++)
                {
                    for (int y = 0; y < max; y++)
                    {
                        byte padded = chunk.GetPaddedVoxel(x + 1, y + 1, GameConfig.PaddedChunkSize - 1);
                        byte interior = neighbor.GetVoxel(x, y, 0);
                        Assert.AreEqual(interior, padded, $"PosZ seam mismatch {coord} -> {nCoord} at x={x}, y={y}");
                    }
                }
                break;

            default:
                Assert.Fail($"Unsupported seam direction: {thisSide} / {neighborSide}");
                break;
        }
    }
}
