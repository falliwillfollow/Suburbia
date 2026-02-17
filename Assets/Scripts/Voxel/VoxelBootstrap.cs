using UnityEngine;
using UnityEngine.SceneManagement;

namespace Suburbia.Voxel
{
    public static class VoxelBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeSetup()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                return;
            }

            WorldRenderer renderer = Object.FindFirstObjectByType<WorldRenderer>();
            if (renderer == null)
            {
                var worldRoot = new GameObject("VoxelWorldRoot");
                worldRoot.AddComponent<VoxelWorld>();
                renderer = worldRoot.AddComponent<WorldRenderer>();
            }

            if (renderer != null && renderer.GetComponent<VoxelPersistenceController>() == null)
            {
                renderer.gameObject.AddComponent<VoxelPersistenceController>();
            }

            if (renderer != null && renderer.GetComponent<ClusterManager>() == null)
            {
                renderer.gameObject.AddComponent<ClusterManager>();
            }

            if (renderer != null && renderer.GetComponent<ClusterSpawner>() == null)
            {
                renderer.gameObject.AddComponent<ClusterSpawner>();
            }

            if (renderer != null && renderer.GetComponent<StructureCheckScheduler>() == null)
            {
                renderer.gameObject.AddComponent<StructureCheckScheduler>();
            }

            if (renderer != null && renderer.GetComponent<DestructionVFX>() == null)
            {
                renderer.gameObject.AddComponent<DestructionVFX>();
            }

            if (renderer != null && renderer.GetComponent<DestructionAudio>() == null)
            {
                renderer.gameObject.AddComponent<DestructionAudio>();
            }

            if (renderer != null && renderer.GetComponent<GoldenHourAestheticController>() == null)
            {
                renderer.gameObject.AddComponent<GoldenHourAestheticController>();
            }

            if (Object.FindFirstObjectByType<InGameValidationHub>() == null)
            {
                var hubObject = new GameObject("InGameValidationHub");
                hubObject.AddComponent<InGameValidationHub>();
            }

            EnsurePlayerExists();
            EnsureHouseResidentsExist();
            EnsureDoorKnockingNpcExists();
        }

        private static void EnsurePlayerExists()
        {
            FirstPersonController existingPlayer = Object.FindFirstObjectByType<FirstPersonController>();
            if (existingPlayer != null)
            {
                EnsurePlayerTooling(existingPlayer.gameObject);
                return;
            }

            var playerObject = new GameObject("Player");
            var rb = playerObject.AddComponent<Rigidbody>();
            rb.useGravity = true;

            var capsule = playerObject.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f;
            capsule.radius = 0.35f;
            capsule.center = new Vector3(0f, 0.9f, 0f);

            var cameraObject = new GameObject("PlayerCamera");
            cameraObject.transform.SetParent(playerObject.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();

            var controller = playerObject.AddComponent<FirstPersonController>();
            EnsurePlayerTooling(playerObject);

            Vector3 spawn = TestSceneBuilder.PlayerSpawnVoxel * GameConfig.VoxelWorldSize;
            Vector3 look = TestSceneBuilder.PlayerLookVoxel * GameConfig.VoxelWorldSize;
            controller.TeleportToWorldPose(spawn, look);
        }

        private static void EnsurePlayerTooling(GameObject playerObject)
        {
            if (playerObject.GetComponent<EditPreview>() == null)
            {
                playerObject.AddComponent<EditPreview>();
            }

            if (playerObject.GetComponent<EditTool>() == null)
            {
                playerObject.AddComponent<EditTool>();
            }
        }

        private static void EnsureDoorKnockingNpcExists()
        {
            if (Object.FindFirstObjectByType<DoorKnockingNpcController>() != null)
            {
                return;
            }

            var npcObject = new GameObject("DoorKnockingNPC");
            npcObject.AddComponent<DoorKnockingNpcController>();
        }

        private static void EnsureHouseResidentsExist()
        {
            var plans = new System.Collections.Generic.List<HouseResidentPlan>(8);
            TestSceneBuilder.BuildHouseResidentPlans(plans);
            if (plans.Count == 0)
            {
                return;
            }

            var existingByHouse = new System.Collections.Generic.Dictionary<int, HouseResidentNpcController>(plans.Count);
            HouseResidentNpcController[] existing = Object.FindObjectsByType<HouseResidentNpcController>(FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].HouseIndex >= 0)
                {
                    existingByHouse[existing[i].HouseIndex] = existing[i];
                }
            }

            for (int i = 0; i < plans.Count; i++)
            {
                HouseResidentPlan plan = plans[i];
                if (!existingByHouse.TryGetValue(plan.HouseIndex, out HouseResidentNpcController resident) || resident == null)
                {
                    var residentObject = new GameObject($"HouseResidentNPC_{plan.HouseIndex}");
                    resident = residentObject.AddComponent<HouseResidentNpcController>();
                }

                resident.Configure(plan, plan.HouseIndex);
            }
        }
    }
}
