namespace Suburbia.Voxel
{
    using System.Collections.Generic;
    using UnityEngine;

    public static class TestSceneBuilder
    {
        private const int RoadMinZ = 104;
        private const int RoadMaxZ = 151;
        private const int SouthSidewalkMinZ = 96;
        private const int SouthSidewalkMaxZ = 103;
        private const int NorthSidewalkMinZ = 152;
        private const int NorthSidewalkMaxZ = 159;

        private const int SouthLotMinZ = 8;
        private const int SouthLotMaxZ = 95;
        private const int NorthLotMinZ = 160;
        private const int NorthLotMaxZ = 247;

        private const int LotCount = 3;
        private const int LotStartX = 16;
        private const int LotWidth = 72;
        private const int LotGap = 36;

        private const int HouseInsetX = 6;
        private const int HouseDepth = 56;
        private const int HouseSetbackFromRoad = 20;

        private const int HouseWallTopY = 20;
        private const int RoofBaseY = 21;
        private const int RoofPeakY = 30;

        public static readonly Vector3 PlayerSpawnVoxel = new(24f, 8f, 128f);
        public static readonly Vector3 PlayerLookVoxel = new(220f, 8f, 128f);

        public static readonly Vector3Int PrimaryChimneyBaseMin = new(306, 2, 240);
        public static readonly Vector3Int PrimaryChimneyBaseMax = new(307, 6, 241);
        public static readonly Vector3Int PrimaryChimneyProbe = new(306, 15, 240);

        public static readonly Vector3Int RoadBaseProbe = new(10, 0, 128);
        public static readonly Vector3Int RoadSurfaceProbe = new(10, 1, 128);
        public static readonly Vector3Int SouthSidewalkProbe = new(10, 1, 100);
        public static readonly Vector3Int NorthSidewalkProbe = new(10, 1, 156);

        public static readonly Vector3Int SouthHouseWallProbe = new(40, 10, 75);
        public static readonly Vector3Int SouthHouseInnerWallProbe = new(23, 10, 50);
        public static readonly Vector3Int SouthHouseWindowProbe = new(30, 9, 74);
        public static readonly Vector3Int SouthHouseRoofProbe = new(52, 30, 48);

        public static readonly Vector3Int StreetLightProbe = new(20, 18, SouthSidewalkMaxZ);
        public static readonly Vector3Int MailboxProbe = new(19, 5, SouthSidewalkMaxZ);
        public static readonly Vector3Int FenceProbe = new(16, 3, SouthLotMinZ);
        public static readonly Vector3Int TreeCanopyProbe = new(23, 9, 12);

        public static readonly Vector3Int PersistenceProbe = SouthHouseWallProbe;

        public static void Populate(VoxelWorld world)
        {
            FillGround(world);
            BuildRoadAndWalkways(world);
            BuildResidentialBlocks(world);
            BuildStreetLights(world);
            BuildDetachmentValidationTower(world);
        }

        public static void BuildNpcDoorPatrolRoute(List<NpcPatrolStop> route)
        {
            if (route == null)
            {
                return;
            }

            route.Clear();

            int roadCenterZ = (RoadMinZ + RoadMaxZ) / 2;
            int routeY = 2;
            int startX = Mathf.Max(4, LotStartX - 10);
            int endX = Mathf.Min(GameConfig.WorldSizeX - 5, LotStartX + ((LotCount - 1) * (LotWidth + LotGap)) + LotWidth + 8);

            route.Add(CreateStreetStop(startX, routeY, roadCenterZ, startX + 8, roadCenterZ));

            for (int lotIndex = 0; lotIndex < LotCount; lotIndex++)
            {
                int lotMinX = LotStartX + (lotIndex * (LotWidth + LotGap));
                int lotMaxX = lotMinX + LotWidth - 1;
                int lotCenterX = (lotMinX + lotMaxX) / 2;

                int houseMinX = lotMinX + HouseInsetX;
                int houseMaxX = lotMaxX - HouseInsetX;
                int doorX = (houseMinX + houseMaxX) / 2;

                int southHouseMaxZ = SouthLotMaxZ - HouseSetbackFromRoad;
                int southDoorStopZ = southHouseMaxZ + 2;
                int southDoorFaceZ = southHouseMaxZ;
                int southHouseIndex = lotIndex * 2;

                int northHouseMinZ = NorthLotMinZ + HouseSetbackFromRoad;
                int northDoorStopZ = northHouseMinZ - 2;
                int northDoorFaceZ = northHouseMinZ;
                int northHouseIndex = southHouseIndex + 1;

                route.Add(CreateStreetStop(lotCenterX, routeY, roadCenterZ, doorX, southDoorFaceZ));
                route.Add(CreateDoorStop(doorX, routeY, southDoorStopZ, doorX, routeY + 4, southDoorFaceZ, southHouseIndex));
                route.Add(CreateStreetStop(lotCenterX, routeY, roadCenterZ, doorX, northDoorFaceZ));
                route.Add(CreateDoorStop(doorX, routeY, northDoorStopZ, doorX, routeY + 4, northDoorFaceZ, northHouseIndex));
            }

            route.Add(CreateStreetStop(endX, routeY, roadCenterZ, endX - 8, roadCenterZ));
        }

        public static void BuildHouseResidentPlans(List<HouseResidentPlan> plans)
        {
            if (plans == null)
            {
                return;
            }

            plans.Clear();

            for (int lotIndex = 0; lotIndex < LotCount; lotIndex++)
            {
                int lotMinX = LotStartX + (lotIndex * (LotWidth + LotGap));
                int lotMaxX = lotMinX + LotWidth - 1;
                int houseMinX = lotMinX + HouseInsetX;
                int houseMaxX = lotMaxX - HouseInsetX;
                int doorX = (houseMinX + houseMaxX) / 2;
                bool kitchenOnWestSide = (lotIndex & 1) == 0;

                int southHouseMaxZ = SouthLotMaxZ - HouseSetbackFromRoad;
                int southHouseMinZ = southHouseMaxZ - HouseDepth + 1;
                plans.Add(
                    BuildResidentPlan(
                        houseIndex: lotIndex * 2,
                        houseMinX,
                        houseMaxX,
                        southHouseMinZ,
                        southHouseMaxZ,
                        frontDir: 1,
                        doorX,
                        kitchenOnWestSide));

                int northHouseMinZ = NorthLotMinZ + HouseSetbackFromRoad;
                int northHouseMaxZ = northHouseMinZ + HouseDepth - 1;
                plans.Add(
                    BuildResidentPlan(
                        houseIndex: (lotIndex * 2) + 1,
                        houseMinX,
                        houseMaxX,
                        northHouseMinZ,
                        northHouseMaxZ,
                        frontDir: -1,
                        doorX,
                        !kitchenOnWestSide));
            }
        }

        private static void FillGround(VoxelWorld world)
        {
            FillBox(world, 0, 0, 0, GameConfig.WorldSizeX - 1, 0, GameConfig.WorldSizeZ - 1, MaterialId.Dirt);
            FillBox(world, 0, 1, 0, GameConfig.WorldSizeX - 1, 1, GameConfig.WorldSizeZ - 1, MaterialId.Grass);
        }

        private static void BuildRoadAndWalkways(VoxelWorld world)
        {
            FillBox(world, 0, 0, RoadMinZ, GameConfig.WorldSizeX - 1, 0, RoadMaxZ, MaterialId.Gravel);
            FillBox(world, 0, 1, RoadMinZ, GameConfig.WorldSizeX - 1, 1, RoadMaxZ, MaterialId.Asphalt);

            FillBox(world, 0, 1, SouthSidewalkMinZ, GameConfig.WorldSizeX - 1, 1, SouthSidewalkMaxZ, MaterialId.Concrete);
            FillBox(world, 0, 1, NorthSidewalkMinZ, GameConfig.WorldSizeX - 1, 1, NorthSidewalkMaxZ, MaterialId.Concrete);
        }

        private static void BuildResidentialBlocks(VoxelWorld world)
        {
            for (int lotIndex = 0; lotIndex < LotCount; lotIndex++)
            {
                int lotMinX = LotStartX + (lotIndex * (LotWidth + LotGap));
                int lotMaxX = lotMinX + LotWidth - 1;

                BuildLotLandscaping(world, lotMinX, lotMaxX, SouthLotMinZ, SouthLotMaxZ);
                BuildLotLandscaping(world, lotMinX, lotMaxX, NorthLotMinZ, NorthLotMaxZ);

                int houseMinX = lotMinX + HouseInsetX;
                int houseMaxX = lotMaxX - HouseInsetX;

                int southHouseMaxZ = SouthLotMaxZ - HouseSetbackFromRoad;
                int southHouseMinZ = southHouseMaxZ - HouseDepth + 1;
                int northHouseMinZ = NorthLotMinZ + HouseSetbackFromRoad;
                int northHouseMaxZ = northHouseMinZ + HouseDepth - 1;

                BuildHouse(world, houseMinX, houseMaxX, southHouseMinZ, southHouseMaxZ, frontDir: 1, styleIndex: lotIndex);
                BuildHouse(world, houseMinX, houseMaxX, northHouseMinZ, northHouseMaxZ, frontDir: -1, styleIndex: lotIndex + 3);

                BuildDriveway(world, lotMinX, houseMinX, houseMaxX, southHouseMinZ, southHouseMaxZ, isSouthLot: true);
                BuildDriveway(world, lotMinX, houseMinX, houseMaxX, northHouseMinZ, northHouseMaxZ, isSouthLot: false);

                BuildMailbox(world, lotMinX + 3, SouthSidewalkMaxZ, frontDir: 1);
                BuildMailbox(world, lotMinX + 3, NorthSidewalkMinZ, frontDir: -1);

                if (lotIndex == 0 || lotIndex == 2)
                {
                    BuildTree(world, lotMinX + 7, SouthLotMinZ + 4);
                    BuildTree(world, lotMaxX - 7, NorthLotMaxZ - 4);
                }

                BuildLotFences(world, lotMinX, lotMaxX, isSouthLot: true);
                BuildLotFences(world, lotMinX, lotMaxX, isSouthLot: false);
            }
        }

        private static void BuildHouse(
            VoxelWorld world,
            int minX,
            int maxX,
            int minZ,
            int maxZ,
            int frontDir,
            int styleIndex)
        {
            BuildFoundation(world, minX, maxX, minZ, maxZ);
            BuildExteriorShell(world, minX, maxX, minZ, maxZ);
            BuildInteriorLayout(world, minX, maxX, minZ, maxZ, frontDir, styleIndex);
            CarveOpenings(world, minX, maxX, minZ, maxZ, frontDir, styleIndex);
            BuildWindows(world, minX, maxX, minZ, maxZ, frontDir, styleIndex);
            BuildPorch(world, minX, maxX, minZ, maxZ, frontDir);
            BuildRoof(world, minX, maxX, minZ, maxZ);
            BuildChimney(world, minX, maxX, minZ, maxZ, frontDir);
        }

        private static void BuildFoundation(VoxelWorld world, int minX, int maxX, int minZ, int maxZ)
        {
            FillBox(world, minX, 0, minZ, maxX, 0, maxZ, MaterialId.Concrete);
            FillBox(world, minX + 1, 1, minZ + 1, maxX - 1, 1, maxZ - 1, MaterialId.Wood);
        }

        private static void BuildExteriorShell(VoxelWorld world, int minX, int maxX, int minZ, int maxZ)
        {
            for (int y = 2; y <= HouseWallTopY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Set(world, x, y, minZ, MaterialId.Brick);
                    Set(world, x, y, maxZ, MaterialId.Brick);
                    Set(world, x, y, minZ + 1, MaterialId.Wood);
                    Set(world, x, y, maxZ - 1, MaterialId.Wood);
                }

                for (int z = minZ; z <= maxZ; z++)
                {
                    Set(world, minX, y, z, MaterialId.Brick);
                    Set(world, maxX, y, z, MaterialId.Brick);
                    Set(world, minX + 1, y, z, MaterialId.Wood);
                    Set(world, maxX - 1, y, z, MaterialId.Wood);
                }
            }
        }

        private static void BuildInteriorLayout(VoxelWorld world, int minX, int maxX, int minZ, int maxZ, int frontDir, int styleIndex)
        {
            int interiorMinX = minX + 2;
            int interiorMaxX = maxX - 2;
            int interiorMinZ = minZ + 2;
            int interiorMaxZ = maxZ - 2;
            int interiorWidth = interiorMaxX - interiorMinX + 1;
            int interiorDepth = interiorMaxZ - interiorMinZ + 1;
            int zoneDepth = Mathf.Clamp(interiorDepth / 2, 18, 26);

            int kitchenMinZ;
            int kitchenMaxZ;
            int livingMinZ;
            int livingMaxZ;
            if (frontDir > 0)
            {
                kitchenMinZ = interiorMinZ + 1;
                kitchenMaxZ = Mathf.Min(interiorMaxZ - 6, kitchenMinZ + zoneDepth - 1);
                livingMaxZ = interiorMaxZ - 1;
                livingMinZ = Mathf.Max(interiorMinZ + 6, livingMaxZ - zoneDepth + 1);
            }
            else
            {
                kitchenMaxZ = interiorMaxZ - 1;
                kitchenMinZ = Mathf.Max(interiorMinZ + 6, kitchenMaxZ - zoneDepth + 1);
                livingMinZ = interiorMinZ + 1;
                livingMaxZ = Mathf.Min(interiorMaxZ - 6, livingMinZ + zoneDepth - 1);
            }

            bool kitchenOnWestSide = (styleIndex & 1) == 0;
            int kitchenBandWidth = Mathf.Clamp((interiorWidth / 2) - 3, 18, 28);
            int kitchenMinX = kitchenOnWestSide ? interiorMinX + 1 : interiorMaxX - kitchenBandWidth;
            int kitchenMaxX = kitchenOnWestSide ? kitchenMinX + kitchenBandWidth - 1 : interiorMaxX - 1;
            FillBox(world, kitchenMinX, 1, kitchenMinZ, kitchenMaxX, 1, kitchenMaxZ, MaterialId.Concrete);

            BuildKitchenZone(world, kitchenMinX, kitchenMaxX, kitchenMinZ, kitchenMaxZ, frontDir, kitchenOnWestSide);

            int centerX = (interiorMinX + interiorMaxX) / 2;
            int livingMinX = kitchenOnWestSide ? centerX + 1 : interiorMinX + 1;
            int livingMaxX = kitchenOnWestSide ? interiorMaxX - 1 : centerX - 1;
            FillBox(world, livingMinX, 1, livingMinZ, livingMaxX, 1, livingMaxZ, MaterialId.Shingle);
            BuildLivingRoomZone(world, livingMinX, livingMaxX, livingMinZ, livingMaxZ, frontDir, kitchenOnWestSide);

            int diningMinZ = kitchenMaxZ + 2;
            int diningMaxZ = livingMinZ - 2;
            if (diningMinZ <= diningMaxZ)
            {
                BuildDiningZone(world, centerX - 5, centerX + 5, diningMinZ, diningMaxZ);
            }

            int dividerX = kitchenOnWestSide ? kitchenMaxX + 1 : kitchenMinX - 1;
            int dividerCenterZ = (interiorMinZ + interiorMaxZ) / 2;
            FillBox(world, dividerX, 2, dividerCenterZ - 4, dividerX, 8, dividerCenterZ + 4, MaterialId.Wood);
            FillBox(world, dividerX, 9, dividerCenterZ - 2, dividerX, 9, dividerCenterZ + 2, MaterialId.Concrete);

            // Entry framing keeps the doorway open while giving front-facing houses a readable foyer.
            int frontInnerZ = frontDir > 0 ? maxZ - 1 : minZ + 1;
            int frameLeftX = minX + 9;
            int frameRightX = maxX - 9;
            FillBox(world, frameLeftX, 2, frontInnerZ, frameLeftX, HouseWallTopY - 1, frontInnerZ, MaterialId.Wood);
            FillBox(world, frameRightX, 2, frontInnerZ, frameRightX, HouseWallTopY - 1, frontInnerZ, MaterialId.Wood);
            FillBox(world, frameLeftX, 12, frontInnerZ, frameRightX, 12, frontInnerZ, MaterialId.Wood);
        }

        private static void BuildKitchenZone(
            VoxelWorld world,
            int minX,
            int maxX,
            int minZ,
            int maxZ,
            int frontDir,
            bool onWestSide)
        {
            int width = maxX - minX + 1;
            int depth = maxZ - minZ + 1;
            int depthDir = frontDir > 0 ? 1 : -1;
            int sideDir = onWestSide ? 1 : -1;

            int backCounterZ = frontDir > 0 ? minZ : maxZ;
            int backCounterInnerZ = backCounterZ + (2 * depthDir);
            int backCounterMinZ = Mathf.Min(backCounterZ, backCounterInnerZ);
            int backCounterMaxZ = Mathf.Max(backCounterZ, backCounterInnerZ);
            int prepCounterZ = backCounterZ + (Mathf.Clamp(depth / 4, 3, 7) * depthDir);

            int backRunMinX = minX + 1;
            int backRunMaxX = maxX - 1;
            FillBox(world, backRunMinX, 2, backCounterMinZ, backRunMaxX, 3, backCounterMaxZ, MaterialId.Wood);
            FillBox(world, backRunMinX, 4, backCounterMinZ, backRunMaxX, 4, backCounterMaxZ, MaterialId.Concrete);
            FillBox(world, backRunMinX, 5, backCounterZ, backRunMaxX, 6, backCounterZ, MaterialId.Concrete);

            int sideCounterX = onWestSide ? minX : maxX;
            int sideCounterInnerX = sideCounterX + (2 * sideDir);
            int sideCounterMinX = Mathf.Min(sideCounterX, sideCounterInnerX);
            int sideCounterMaxX = Mathf.Max(sideCounterX, sideCounterInnerX);
            int sideCounterMinZ = minZ + 3;
            int sideCounterMaxZ = maxZ - 3;
            FillBox(world, sideCounterMinX, 2, sideCounterMinZ, sideCounterMaxX, 3, sideCounterMaxZ, MaterialId.Wood);
            FillBox(world, sideCounterMinX, 4, sideCounterMinZ, sideCounterMaxX, 4, sideCounterMaxZ, MaterialId.Concrete);

            int fridgeMinX = onWestSide ? minX : maxX - 1;
            int fridgeMaxX = fridgeMinX + 1;
            int fridgeInnerZ = backCounterZ + depthDir;
            int fridgeMinZ = Mathf.Min(backCounterZ, fridgeInnerZ);
            int fridgeMaxZ = Mathf.Max(backCounterZ, fridgeInnerZ);
            FillBox(world, fridgeMinX, 2, fridgeMinZ, fridgeMaxX, 10, fridgeMaxZ, MaterialId.Metal);
            Set(world, fridgeMinX, 8, fridgeMaxZ, MaterialId.Concrete);
            Set(world, fridgeMaxX, 6, fridgeMaxZ, MaterialId.Concrete);

            int stoveMinX = onWestSide ? maxX - 2 : minX + 1;
            int stoveMaxX = stoveMinX + 1;
            FillBox(world, stoveMinX, 2, backCounterMinZ, stoveMaxX, 3, backCounterMaxZ, MaterialId.Metal);
            FillBox(world, stoveMinX, 4, backCounterMinZ, stoveMaxX, 4, backCounterMaxZ, MaterialId.Shingle);
            FillBox(world, stoveMinX, 7, backCounterZ, stoveMaxX, 9, backCounterZ, MaterialId.Metal);

            int sinkX = sideCounterX + sideDir;
            int sinkMinZ = Mathf.Max(sideCounterMinZ, prepCounterZ - 1);
            int sinkMaxZ = Mathf.Min(sideCounterMaxZ, prepCounterZ + 1);
            FillBox(world, sinkX, 4, sinkMinZ, sinkX, 4, sinkMaxZ, MaterialId.Metal);
            Set(world, sinkX, 5, prepCounterZ, MaterialId.Metal);

            int upperCabinetYMin = 7;
            int upperCabinetYMax = 10;
            int hoodGapMinX = stoveMinX - 1;
            int hoodGapMaxX = stoveMaxX + 1;
            int upperLeftMaxX = Mathf.Min(backRunMaxX, hoodGapMinX);
            if (upperLeftMaxX >= backRunMinX)
            {
                FillBox(world, backRunMinX, upperCabinetYMin, backCounterZ, upperLeftMaxX, upperCabinetYMax, backCounterZ, MaterialId.Wood);
            }

            int upperRightMinX = Mathf.Max(backRunMinX, hoodGapMaxX);
            if (upperRightMinX <= backRunMaxX)
            {
                FillBox(world, upperRightMinX, upperCabinetYMin, backCounterZ, backRunMaxX, upperCabinetYMax, backCounterZ, MaterialId.Wood);
            }

            int pantryZ = frontDir > 0 ? maxZ - 4 : minZ + 4;
            int pantryInnerZ = pantryZ - depthDir;
            int pantryMinZ = Mathf.Min(pantryZ, pantryInnerZ);
            int pantryMaxZ = Mathf.Max(pantryZ, pantryInnerZ);
            FillBox(world, sideCounterMinX, 2, pantryMinZ, sideCounterMaxX, 10, pantryMaxZ, MaterialId.Wood);
            FillBox(world, sideCounterMinX, 11, pantryMinZ, sideCounterMaxX, 11, pantryMaxZ, MaterialId.Concrete);

            int islandHalfWidth = Mathf.Clamp(width / 4, 3, 6);
            int islandCenterZ = (minZ + maxZ) / 2;
            int islandCenterX = onWestSide ? maxX - islandHalfWidth - 3 : minX + islandHalfWidth + 3;
            int islandMinX = Mathf.Max(minX + 2, islandCenterX - islandHalfWidth);
            int islandMaxX = Mathf.Min(maxX - 2, islandCenterX + islandHalfWidth);
            int islandMinZ = Mathf.Max(minZ + 4, islandCenterZ - 2);
            int islandMaxZ = Mathf.Min(maxZ - 4, islandCenterZ + 2);
            FillBox(world, islandMinX, 2, islandMinZ, islandMaxX, 3, islandMaxZ, MaterialId.Wood);

            int islandTopMinX = Mathf.Max(minX + 1, islandMinX - 1);
            int islandTopMaxX = Mathf.Min(maxX - 1, islandMaxX + 1);
            int islandTopMinZ = Mathf.Max(minZ + 3, islandMinZ - 1);
            int islandTopMaxZ = Mathf.Min(maxZ - 3, islandMaxZ + 1);
            FillBox(world, islandTopMinX, 4, islandTopMinZ, islandTopMaxX, 4, islandTopMaxZ, MaterialId.Concrete);

            int stoolX = onWestSide ? islandMaxX + 1 : islandMinX - 1;
            int stoolStartZ = islandMinZ + 1;
            int stoolMidZ = (islandMinZ + islandMaxZ) / 2;
            int stoolEndZ = islandMaxZ - 1;
            Set(world, stoolX, 2, stoolStartZ, MaterialId.Wood);
            Set(world, stoolX, 3, stoolStartZ, MaterialId.Wood);
            Set(world, stoolX, 2, stoolMidZ, MaterialId.Wood);
            Set(world, stoolX, 3, stoolMidZ, MaterialId.Wood);
            Set(world, stoolX, 2, stoolEndZ, MaterialId.Wood);
            Set(world, stoolX, 3, stoolEndZ, MaterialId.Wood);

            int pendantX1 = islandMinX + Mathf.Max(1, (islandMaxX - islandMinX) / 3);
            int pendantX2 = islandMaxX - Mathf.Max(1, (islandMaxX - islandMinX) / 3);
            int pendantZ = (islandMinZ + islandMaxZ) / 2;
            FillBox(world, pendantX1, 11, pendantZ, pendantX1, 14, pendantZ, MaterialId.Metal);
            FillBox(world, pendantX2, 11, pendantZ, pendantX2, 14, pendantZ, MaterialId.Metal);
            Set(world, pendantX1, 10, pendantZ, MaterialId.Concrete);
            Set(world, pendantX2, 10, pendantZ, MaterialId.Concrete);

            int runnerZ = frontDir > 0 ? islandTopMaxZ + 2 : islandTopMinZ - 2;
            FillBox(world, islandTopMinX, 1, runnerZ, islandTopMaxX, 1, runnerZ, MaterialId.Shingle);
        }

        private static void BuildLivingRoomZone(
            VoxelWorld world,
            int minX,
            int maxX,
            int minZ,
            int maxZ,
            int frontDir,
            bool kitchenOnWestSide)
        {
            int width = maxX - minX + 1;
            int depth = maxZ - minZ + 1;
            int couchRun = Mathf.Clamp(depth - 6, 10, 16);
            int couchMinZ = minZ + 3;
            int couchMaxZ = Mathf.Min(maxZ - 3, couchMinZ + couchRun);
            int sideWallX = kitchenOnWestSide ? maxX : minX;
            int farWallZ = frontDir > 0 ? maxZ : minZ;

            if (kitchenOnWestSide)
            {
                FillBox(world, sideWallX - 2, 2, couchMinZ, sideWallX, 2, couchMaxZ, MaterialId.Wood);
                FillBox(world, sideWallX - 1, 3, couchMinZ, sideWallX, 4, couchMaxZ, MaterialId.Wood);

                int chaiseMinZ = frontDir > 0 ? couchMaxZ - 5 : couchMinZ;
                int chaiseMaxZ = frontDir > 0 ? couchMaxZ : couchMinZ + 5;
                FillBox(world, sideWallX - 7, 2, chaiseMinZ, sideWallX - 3, 2, chaiseMaxZ, MaterialId.Wood);
                FillBox(world, sideWallX - 7, 3, chaiseMinZ, sideWallX - 6, 4, chaiseMaxZ, MaterialId.Wood);
            }
            else
            {
                FillBox(world, sideWallX, 2, couchMinZ, sideWallX + 2, 2, couchMaxZ, MaterialId.Wood);
                FillBox(world, sideWallX, 3, couchMinZ, sideWallX + 1, 4, couchMaxZ, MaterialId.Wood);

                int chaiseMinZ = frontDir > 0 ? couchMaxZ - 5 : couchMinZ;
                int chaiseMaxZ = frontDir > 0 ? couchMaxZ : couchMinZ + 5;
                FillBox(world, sideWallX + 3, 2, chaiseMinZ, sideWallX + 7, 2, chaiseMaxZ, MaterialId.Wood);
                FillBox(world, sideWallX + 6, 3, chaiseMinZ, sideWallX + 7, 4, chaiseMaxZ, MaterialId.Wood);
            }

            int tableWidth = Mathf.Clamp(width / 3, 4, 6);
            int tableDepth = Mathf.Clamp(depth / 4, 3, 5);
            int tableCenterX = (minX + maxX) / 2;
            int tableCenterZ = (minZ + maxZ) / 2;
            FillBox(
                world,
                tableCenterX - (tableWidth / 2),
                2,
                tableCenterZ - (tableDepth / 2),
                tableCenterX + (tableWidth / 2),
                2,
                tableCenterZ + (tableDepth / 2),
                MaterialId.Wood);
            FillBox(world, tableCenterX, 3, tableCenterZ, tableCenterX, 3, tableCenterZ, MaterialId.Concrete);

            int mediaWallZ = frontDir > 0 ? minZ + 1 : maxZ - 1;
            FillBox(world, minX + 2, 2, mediaWallZ, maxX - 2, 3, mediaWallZ, MaterialId.Wood);
            FillBox(world, (minX + maxX) / 2 - 3, 5, mediaWallZ, (minX + maxX) / 2 + 3, 8, mediaWallZ, MaterialId.Metal);
            Set(world, (minX + maxX) / 2, 9, farWallZ, MaterialId.Concrete);
        }

        private static void BuildDiningZone(VoxelWorld world, int minX, int maxX, int minZ, int maxZ)
        {
            int centerX = (minX + maxX) / 2;
            int centerZ = (minZ + maxZ) / 2;
            int tableHalfWidth = Mathf.Clamp((maxX - minX) / 3, 2, 4);
            int tableHalfDepth = Mathf.Clamp((maxZ - minZ) / 3, 1, 2);

            FillBox(world, centerX - tableHalfWidth, 2, centerZ - tableHalfDepth, centerX + tableHalfWidth, 2, centerZ + tableHalfDepth, MaterialId.Wood);
            FillBox(world, centerX - 1, 3, centerZ, centerX + 1, 3, centerZ, MaterialId.Concrete);

            int chairYMin = 2;
            int chairYMax = 3;
            Set(world, centerX - tableHalfWidth - 1, chairYMin, centerZ, MaterialId.Wood);
            Set(world, centerX + tableHalfWidth + 1, chairYMin, centerZ, MaterialId.Wood);
            Set(world, centerX, chairYMin, centerZ - tableHalfDepth - 1, MaterialId.Wood);
            Set(world, centerX, chairYMin, centerZ + tableHalfDepth + 1, MaterialId.Wood);
            Set(world, centerX - tableHalfWidth - 1, chairYMax, centerZ, MaterialId.Wood);
            Set(world, centerX + tableHalfWidth + 1, chairYMax, centerZ, MaterialId.Wood);
        }

        private static void CarveOpenings(VoxelWorld world, int minX, int maxX, int minZ, int maxZ, int frontDir, int styleIndex)
        {
            int centerX = (minX + maxX) / 2;
            int frontOuterZ = frontDir > 0 ? maxZ : minZ;
            int frontInnerZ = frontDir > 0 ? maxZ - 1 : minZ + 1;
            int backOuterZ = frontDir > 0 ? minZ : maxZ;
            int backInnerZ = frontDir > 0 ? minZ + 1 : maxZ - 1;

            int frontMinZ = Mathf.Min(frontInnerZ, frontOuterZ);
            int frontMaxZ = Mathf.Max(frontInnerZ, frontOuterZ);
            int backMinZ = Mathf.Min(backInnerZ, backOuterZ);
            int backMaxZ = Mathf.Max(backInnerZ, backOuterZ);

            FillBox(world, centerX - 3, 1, frontMinZ, centerX + 3, 12, frontMaxZ, MaterialId.Air);
            FillBox(world, centerX - 2, 1, backMinZ, centerX + 2, 10, backMaxZ, MaterialId.Air);
        }

        private static void BuildWindows(
            VoxelWorld world,
            int minX,
            int maxX,
            int minZ,
            int maxZ,
            int frontDir,
            int styleIndex)
        {
            int frontOuterZ = frontDir > 0 ? maxZ : minZ;
            int frontInnerZ = frontDir > 0 ? maxZ - 1 : minZ + 1;
            int backOuterZ = frontDir > 0 ? minZ : maxZ;
            int backInnerZ = frontDir > 0 ? minZ + 1 : maxZ - 1;

            int windowYMin = 5;
            int windowYMax = 14;

            int frontLeftMinX = minX + 4;
            int frontLeftMaxX = minX + 14;
            int frontRightMinX = maxX - 14;
            int frontRightMaxX = maxX - 4;
            BuildWindowOnZPlane(world, frontLeftMinX, frontLeftMaxX, windowYMin, windowYMax, frontOuterZ, frontInnerZ, verticalMullions: 1);
            BuildWindowOnZPlane(world, frontRightMinX, frontRightMaxX, windowYMin, windowYMax, frontOuterZ, frontInnerZ, verticalMullions: 1);

            int backLeftMinX = minX + 6;
            int backLeftMaxX = minX + 14;
            int backRightMinX = maxX - 14;
            int backRightMaxX = maxX - 6;
            BuildWindowOnZPlane(world, backLeftMinX, backLeftMaxX, windowYMin + 1, windowYMax - 1, backOuterZ, backInnerZ, verticalMullions: 1);
            BuildWindowOnZPlane(world, backRightMinX, backRightMaxX, windowYMin + 1, windowYMax - 1, backOuterZ, backInnerZ, verticalMullions: 1);

            int sideWindowZMin = minZ + 16 + (styleIndex % 3);
            int sideWindowZMax = sideWindowZMin + 12;
            BuildWindowOnXPlane(world, sideWindowZMin, sideWindowZMax, 6, 13, minX, minX + 1, verticalMullions: 2);
            BuildWindowOnXPlane(world, sideWindowZMin + 4, sideWindowZMax + 4, 6, 13, maxX, maxX - 1, verticalMullions: 2);
        }

        private static void BuildWindowOnZPlane(
            VoxelWorld world,
            int minX,
            int maxX,
            int minY,
            int maxY,
            int zOuter,
            int zInner,
            int verticalMullions)
        {
            int zMin = Mathf.Min(zOuter, zInner);
            int zMax = Mathf.Max(zOuter, zInner);
            FillBox(world, minX, minY, zMin, maxX, maxY, zMax, MaterialId.Air);

            FillBox(world, minX, minY, zMin, maxX, minY, zMax, MaterialId.Wood);
            FillBox(world, minX, maxY, zMin, maxX, maxY, zMax, MaterialId.Wood);
            FillBox(world, minX, minY, zMin, minX, maxY, zMax, MaterialId.Wood);
            FillBox(world, maxX, minY, zMin, maxX, maxY, zMax, MaterialId.Wood);

            int glassZ = (zOuter + zInner) / 2;
            FillBox(world, minX + 1, minY + 1, glassZ, maxX - 1, maxY - 1, glassZ, MaterialId.Glass);

            int span = maxX - minX - 1;
            for (int i = 1; i <= verticalMullions; i++)
            {
                int mullionX = minX + Mathf.RoundToInt((span * i) / (float)(verticalMullions + 1));
                FillBox(world, mullionX, minY + 1, glassZ, mullionX, maxY - 1, glassZ, MaterialId.Wood);
            }

            int mullionY = minY + ((maxY - minY) / 2);
            FillBox(world, minX + 1, mullionY, glassZ, maxX - 1, mullionY, glassZ, MaterialId.Wood);
        }

        private static void BuildWindowOnXPlane(
            VoxelWorld world,
            int minZ,
            int maxZ,
            int minY,
            int maxY,
            int xOuter,
            int xInner,
            int verticalMullions)
        {
            int xMin = Mathf.Min(xOuter, xInner);
            int xMax = Mathf.Max(xOuter, xInner);
            FillBox(world, xMin, minY, minZ, xMax, maxY, maxZ, MaterialId.Air);

            FillBox(world, xMin, minY, minZ, xMax, minY, maxZ, MaterialId.Wood);
            FillBox(world, xMin, maxY, minZ, xMax, maxY, maxZ, MaterialId.Wood);
            FillBox(world, xMin, minY, minZ, xMax, maxY, minZ, MaterialId.Wood);
            FillBox(world, xMin, minY, maxZ, xMax, maxY, maxZ, MaterialId.Wood);

            int glassX = (xOuter + xInner) / 2;
            FillBox(world, glassX, minY + 1, minZ + 1, glassX, maxY - 1, maxZ - 1, MaterialId.Glass);

            int span = maxZ - minZ - 1;
            for (int i = 1; i <= verticalMullions; i++)
            {
                int mullionZ = minZ + Mathf.RoundToInt((span * i) / (float)(verticalMullions + 1));
                FillBox(world, glassX, minY + 1, mullionZ, glassX, maxY - 1, mullionZ, MaterialId.Wood);
            }

            int mullionY = minY + ((maxY - minY) / 2);
            FillBox(world, glassX, mullionY, minZ + 1, glassX, mullionY, maxZ - 1, MaterialId.Wood);
        }

        private static void BuildPorch(VoxelWorld world, int minX, int maxX, int minZ, int maxZ, int frontDir)
        {
            int centerX = (minX + maxX) / 2;
            int porchMinZ = frontDir > 0 ? maxZ + 1 : minZ - 2;
            int porchMaxZ = frontDir > 0 ? maxZ + 2 : minZ - 1;

            FillBox(world, centerX - 3, 1, porchMinZ, centerX + 3, 1, porchMaxZ, MaterialId.Concrete);
            FillBox(world, centerX - 3, 2, porchMinZ, centerX - 3, 5, porchMinZ, MaterialId.Wood);
            FillBox(world, centerX + 3, 2, porchMinZ, centerX + 3, 5, porchMinZ, MaterialId.Wood);
        }

        private static void BuildRoof(VoxelWorld world, int minX, int maxX, int minZ, int maxZ)
        {
            for (int y = RoofBaseY; y <= RoofPeakY; y++)
            {
                int inset = y - RoofBaseY;
                int roofMinZ = minZ - 1 + inset;
                int roofMaxZ = maxZ + 1 - inset;
                if (roofMinZ > roofMaxZ)
                {
                    break;
                }

                for (int x = minX - 1; x <= maxX + 1; x++)
                {
                    for (int z = roofMinZ; z <= roofMaxZ; z++)
                    {
                        Set(world, x, y, z, MaterialId.Wood);
                    }

                    Set(world, x, y, roofMinZ, MaterialId.Shingle);
                    Set(world, x, y, roofMaxZ, MaterialId.Shingle);
                }

                if (y == RoofPeakY)
                {
                    FillBox(world, minX - 1, y, roofMinZ, maxX + 1, y, roofMaxZ, MaterialId.Shingle);
                }
            }
        }

        private static void BuildChimney(VoxelWorld world, int minX, int maxX, int minZ, int maxZ, int frontDir)
        {
            int chimneyMinX = maxX - 1;
            int chimneyMaxX = maxX;
            int chimneyMinZ = frontDir > 0 ? minZ + 1 : maxZ - 2;
            int chimneyMaxZ = chimneyMinZ + 1;

            FillBox(world, chimneyMinX, 2, chimneyMinZ, chimneyMaxX, 27, chimneyMaxZ, MaterialId.Brick);
        }

        private static void BuildDriveway(
            VoxelWorld world,
            int lotMinX,
            int houseMinX,
            int houseMaxX,
            int houseMinZ,
            int houseMaxZ,
            bool isSouthLot)
        {
            int driveMinX = lotMinX + 1;
            int driveMaxX = lotMinX + 3;
            int doorX = (houseMinX + houseMaxX) / 2;

            if (isSouthLot)
            {
                FillBox(world, driveMinX, 1, houseMaxZ + 1, driveMaxX, 1, SouthSidewalkMaxZ, MaterialId.Concrete);
                FillBox(world, doorX, 1, houseMaxZ + 1, doorX, 1, SouthSidewalkMaxZ, MaterialId.Concrete);
            }
            else
            {
                FillBox(world, driveMinX, 1, NorthSidewalkMinZ, driveMaxX, 1, houseMinZ - 1, MaterialId.Concrete);
                FillBox(world, doorX, 1, NorthSidewalkMinZ, doorX, 1, houseMinZ - 1, MaterialId.Concrete);
            }
        }

        private static void BuildMailbox(VoxelWorld world, int x, int z, int frontDir)
        {
            FillBox(world, x, 2, z, x, 4, z, MaterialId.Wood);
            Set(world, x, 5, z, MaterialId.Metal);
            Set(world, x, 5, z + (frontDir > 0 ? 1 : -1), MaterialId.Metal);
        }

        private static void BuildTree(VoxelWorld world, int x, int z)
        {
            FillBox(world, x, 2, z, x, 8, z, MaterialId.Wood);
            FillBox(world, x - 1, 8, z - 1, x + 1, 9, z + 1, MaterialId.Grass);
        }

        private static void BuildLotLandscaping(VoxelWorld world, int lotMinX, int lotMaxX, int lotMinZ, int lotMaxZ)
        {
            FillBox(world, lotMinX, 1, lotMinZ, lotMaxX, 1, lotMaxZ, MaterialId.Grass);
        }

        private static void BuildLotFences(VoxelWorld world, int lotMinX, int lotMaxX, bool isSouthLot)
        {
            int lotMinZ = isSouthLot ? SouthLotMinZ : NorthLotMinZ;
            int lotMaxZ = isSouthLot ? SouthLotMaxZ : NorthLotMaxZ;
            int backFenceZ = isSouthLot ? lotMinZ : lotMaxZ;

            BuildFenceLineAlongZ(world, lotMinX, lotMinZ, lotMaxZ);
            BuildFenceLineAlongZ(world, lotMaxX, lotMinZ, lotMaxZ);
            BuildFenceLineAlongX(world, backFenceZ, lotMinX, lotMaxX);
        }

        private static void BuildFenceLineAlongZ(VoxelWorld world, int x, int minZ, int maxZ)
        {
            for (int z = minZ; z <= maxZ; z += 6)
            {
                FillBox(world, x, 2, z, x, 3, z, MaterialId.Wood);
            }

            FillBox(world, x, 3, minZ, x, 3, maxZ, MaterialId.Wood);
        }

        private static void BuildFenceLineAlongX(VoxelWorld world, int z, int minX, int maxX)
        {
            for (int x = minX; x <= maxX; x += 6)
            {
                FillBox(world, x, 2, z, x, 3, z, MaterialId.Wood);
            }

            FillBox(world, minX, 3, z, maxX, 3, z, MaterialId.Wood);
        }

        private static void BuildStreetLights(VoxelWorld world)
        {
            for (int x = 20; x <= GameConfig.WorldSizeX - 20; x += 32)
            {
                BuildStreetLight(world, x, SouthSidewalkMaxZ, armDir: 1);
                BuildStreetLight(world, x, NorthSidewalkMinZ, armDir: -1);
            }
        }

        private static void BuildStreetLight(VoxelWorld world, int x, int z, int armDir)
        {
            Set(world, x, 1, z, MaterialId.Concrete);
            FillBox(world, x, 2, z, x, 22, z, MaterialId.Metal);
            Set(world, x, 22, z + armDir, MaterialId.Metal);
            Set(world, x, 22, z + (armDir * 2), MaterialId.Metal);
            Set(world, x, 21, z + (armDir * 2), MaterialId.Concrete);
        }

        private static void BuildDetachmentValidationTower(VoxelWorld world)
        {
            FillBox(
                world,
                PrimaryChimneyBaseMin.x,
                0,
                PrimaryChimneyBaseMin.z,
                PrimaryChimneyBaseMax.x,
                PrimaryChimneyBaseMax.y,
                PrimaryChimneyBaseMax.z,
                MaterialId.Concrete);

            FillBox(
                world,
                PrimaryChimneyBaseMin.x,
                PrimaryChimneyBaseMax.y + 1,
                PrimaryChimneyBaseMin.z,
                PrimaryChimneyBaseMax.x,
                20,
                PrimaryChimneyBaseMax.z,
                MaterialId.Brick);

            for (int y = PrimaryChimneyBaseMax.y + 1; y <= 20; y++)
            {
                for (int z = PrimaryChimneyBaseMin.z - 1; z <= PrimaryChimneyBaseMax.z + 1; z++)
                {
                    for (int x = PrimaryChimneyBaseMin.x - 1; x <= PrimaryChimneyBaseMax.x + 1; x++)
                    {
                        bool insideTower = x >= PrimaryChimneyBaseMin.x &&
                                           x <= PrimaryChimneyBaseMax.x &&
                                           z >= PrimaryChimneyBaseMin.z &&
                                           z <= PrimaryChimneyBaseMax.z;
                        if (!insideTower)
                        {
                            Set(world, x, y, z, MaterialId.Air);
                        }
                    }
                }
            }
        }

        private static void FillBox(
            VoxelWorld world,
            int minX,
            int minY,
            int minZ,
            int maxX,
            int maxY,
            int maxZ,
            MaterialId material)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        Set(world, x, y, z, material);
                    }
                }
            }
        }

        private static void Set(VoxelWorld world, int x, int y, int z, MaterialId material)
        {
            world.SetVoxelSilently(x, y, z, (byte)material);
        }

        private static NpcPatrolStop CreateStreetStop(int x, int y, int z, int lookX, int lookZ)
        {
            Vector3 worldPos = VoxelMath.VoxelToWorldCenter(new Vector3Int(x, y, z));
            Vector3 lookTarget = VoxelMath.VoxelToWorldCenter(new Vector3Int(lookX, y + 1, lookZ));
            return new NpcPatrolStop(worldPos, lookTarget, false);
        }

        private static NpcPatrolStop CreateDoorStop(int x, int y, int z, int lookX, int lookY, int lookZ, int houseIndex)
        {
            Vector3 worldPos = VoxelMath.VoxelToWorldCenter(new Vector3Int(x, y, z));
            Vector3 lookTarget = VoxelMath.VoxelToWorldCenter(new Vector3Int(lookX, lookY, lookZ));
            return new NpcPatrolStop(worldPos, lookTarget, true, houseIndex);
        }

        private static HouseResidentPlan BuildResidentPlan(
            int houseIndex,
            int houseMinX,
            int houseMaxX,
            int houseMinZ,
            int houseMaxZ,
            int frontDir,
            int doorX,
            bool kitchenOnWestSide)
        {
            int interiorMinX = houseMinX + 2;
            int interiorMaxX = houseMaxX - 2;
            int interiorMinZ = houseMinZ + 2;
            int interiorMaxZ = houseMaxZ - 2;

            int livingMaxZ = frontDir > 0 ? interiorMaxZ - 1 : interiorMinZ + 22;
            int livingMinZ = frontDir > 0 ? interiorMaxZ - 22 : interiorMinZ + 1;
            int seatZ = Mathf.Clamp((livingMinZ + livingMaxZ) / 2, interiorMinZ + 3, interiorMaxZ - 3);

            int seatX = kitchenOnWestSide
                ? Mathf.Clamp(interiorMaxX - 3, interiorMinX + 2, interiorMaxX - 2)
                : Mathf.Clamp(interiorMinX + 3, interiorMinX + 2, interiorMaxX - 2);

            int doorAnswerZ = frontDir > 0 ? houseMaxZ - 2 : houseMinZ + 2;
            int doorFaceZ = frontDir > 0 ? houseMaxZ + 2 : houseMinZ - 2;

            Vector3 seatWorld = VoxelMath.VoxelToWorldCenter(new Vector3Int(seatX, 2, seatZ));
            Vector3 doorAnswerWorld = VoxelMath.VoxelToWorldCenter(new Vector3Int(doorX, 2, doorAnswerZ));
            Vector3 doorFaceWorld = VoxelMath.VoxelToWorldCenter(new Vector3Int(doorX, 4, doorFaceZ));
            return new HouseResidentPlan(houseIndex, seatWorld, doorAnswerWorld, doorFaceWorld);
        }
    }
}
