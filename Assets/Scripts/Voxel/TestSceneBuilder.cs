namespace Suburbia.Voxel
{
    using UnityEngine;

    public static class TestSceneBuilder
    {
        private const int ResolutionScale = 2;

        private const int RoadMinZ = 58;
        private const int RoadMaxZ = 69;
        private const int SouthSidewalkMinZ = 54;
        private const int SouthSidewalkMaxZ = 57;
        private const int NorthSidewalkMinZ = 70;
        private const int NorthSidewalkMaxZ = 73;

        private const int SouthLotMinZ = 8;
        private const int SouthLotMaxZ = 53;
        private const int NorthLotMinZ = 74;
        private const int NorthLotMaxZ = 119;

        private const int LotCount = 3;
        private const int LotStartX = 12;
        private const int LotWidth = 26;
        private const int LotGap = 20;

        private const int HouseInsetX = 5;
        private const int HouseDepth = 14;
        private const int HouseSetbackFromRoad = 20;

        private const int HouseWallTopY = 10;
        private const int RoofBaseY = 11;
        private const int RoofPeakY = 14;

        private static readonly Vector3Int PrimaryChimneyBaseMinBase = new(150, 2, 112);
        private static readonly Vector3Int PrimaryChimneyBaseMaxBase = new(151, 6, 113);
        private static readonly Vector3Int PrimaryChimneyProbeBase = new(150, 15, 112);

        private static int BaseWorldSizeX => GameConfig.WorldSizeX / ResolutionScale;
        private static int BaseWorldSizeZ => GameConfig.WorldSizeZ / ResolutionScale;

        public static readonly Vector3 PlayerSpawnVoxel = ScaleVector(20f, 8f, 63f);
        public static readonly Vector3 PlayerLookVoxel = ScaleVector(132f, 8f, 63f);

        public static readonly Vector3Int PrimaryChimneyBaseMin = ScaleRangeMin(PrimaryChimneyBaseMinBase.x, PrimaryChimneyBaseMinBase.y, PrimaryChimneyBaseMinBase.z);
        public static readonly Vector3Int PrimaryChimneyBaseMax = ScaleRangeMax(PrimaryChimneyBaseMaxBase.x, PrimaryChimneyBaseMaxBase.y, PrimaryChimneyBaseMaxBase.z);
        public static readonly Vector3Int PrimaryChimneyProbe = ScaleVector(PrimaryChimneyProbeBase.x, PrimaryChimneyProbeBase.y, PrimaryChimneyProbeBase.z);

        public static readonly Vector3Int RoadBaseProbe = ScaleVector(10, 0, 63);
        public static readonly Vector3Int RoadSurfaceProbe = ScaleVector(10, 2, 63);
        public static readonly Vector3Int SouthSidewalkProbe = ScaleVector(10, 2, 55);
        public static readonly Vector3Int NorthSidewalkProbe = ScaleVector(10, 2, 72);

        public static readonly Vector3Int SouthHouseWallProbe = ScaleVector(17, 8, 33);
        public static readonly Vector3Int SouthHouseInnerWallProbe = ScaleVector(18, 8, 32);
        public static readonly Vector3Int SouthHouseWindowProbe = ScaleVector(24, 6, 33);
        public static readonly Vector3Int SouthHouseRoofProbe = ScaleVector(24, 14, 22);

        public static readonly Vector3Int StreetLightProbe = ScaleVector(14, 10, SouthSidewalkMaxZ);
        public static readonly Vector3Int MailboxProbe = ScaleVector(15, 5, SouthSidewalkMaxZ);
        public static readonly Vector3Int FenceProbe = ScaleVector(12, 3, SouthLotMinZ);
        public static readonly Vector3Int TreeCanopyProbe = ScaleVector(19, 9, 12);

        public static readonly Vector3Int PersistenceProbe = SouthHouseWallProbe;

        public static void Populate(VoxelWorld world)
        {
            FillGround(world);
            BuildRoadAndWalkways(world);
            BuildResidentialBlocks(world);
            BuildStreetLights(world);
            BuildDetachmentValidationTower(world);
        }

        private static void FillGround(VoxelWorld world)
        {
            FillBox(world, 0, 0, 0, BaseWorldSizeX - 1, 0, BaseWorldSizeZ - 1, MaterialId.Dirt);
            FillBox(world, 0, 1, 0, BaseWorldSizeX - 1, 1, BaseWorldSizeZ - 1, MaterialId.Grass);
        }

        private static void BuildRoadAndWalkways(VoxelWorld world)
        {
            FillBox(world, 0, 0, RoadMinZ, BaseWorldSizeX - 1, 1, RoadMaxZ, MaterialId.Gravel);
            FillBox(world, 0, 1, RoadMinZ, BaseWorldSizeX - 1, 2, RoadMaxZ, MaterialId.Asphalt);

            FillBox(world, 0, 1, SouthSidewalkMinZ, BaseWorldSizeX - 1, 2, SouthSidewalkMaxZ, MaterialId.Concrete);
            FillBox(world, 0, 1, NorthSidewalkMinZ, BaseWorldSizeX - 1, 2, NorthSidewalkMaxZ, MaterialId.Concrete);

            FillBox(world, 0, 2, SouthSidewalkMaxZ, BaseWorldSizeX - 1, 2, SouthSidewalkMaxZ, MaterialId.Concrete);
            FillBox(world, 0, 2, NorthSidewalkMinZ, BaseWorldSizeX - 1, 2, NorthSidewalkMinZ, MaterialId.Concrete);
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
            BuildPorch(world, minX, maxX, minZ, maxZ, frontDir);
            BuildRoof(world, minX, maxX, minZ, maxZ);
            BuildChimney(world, minX, maxX, minZ, maxZ, frontDir);
        }

        private static void BuildFoundation(VoxelWorld world, int minX, int maxX, int minZ, int maxZ)
        {
            FillBox(world, minX, 0, minZ, maxX, 1, maxZ, MaterialId.Concrete);
            FillBox(world, minX + 1, 2, minZ + 1, maxX - 1, 2, maxZ - 1, MaterialId.Wood);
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
            int midX = (minX + maxX) / 2;
            int dividerX = minX + 2 + (styleIndex % 3);

            FillBox(world, midX, 3, minZ + 2, midX, HouseWallTopY - 1, maxZ - 2, MaterialId.Wood);
            FillBox(world, dividerX, 3, minZ + 2, dividerX, HouseWallTopY - 1, maxZ - 2, MaterialId.Wood);

            if (frontDir > 0)
            {
                FillBox(world, midX, 3, maxZ - 3, midX, 7, maxZ - 2, MaterialId.Air);
            }
            else
            {
                FillBox(world, midX, 3, minZ + 2, midX, 7, minZ + 3, MaterialId.Air);
            }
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

            FillBox(world, centerX - 1, 3, frontMinZ, centerX + 1, 7, frontMaxZ, MaterialId.Air);

            FillBox(world, minX + 2, 6, frontMinZ, minX + 4, 8, frontMaxZ, MaterialId.Air);
            FillBox(world, maxX - 4, 6, frontMinZ, maxX - 2, 8, frontMaxZ, MaterialId.Air);
            FillBox(world, minX + 3, 6, backMinZ, minX + 5, 8, backMaxZ, MaterialId.Air);
            FillBox(world, maxX - 5, 6, backMinZ, maxX - 3, 8, backMaxZ, MaterialId.Air);

            int sideWindowZ = minZ + 3 + (styleIndex % 4);
            FillBox(world, minX, 6, sideWindowZ, minX + 1, 8, sideWindowZ + 2, MaterialId.Air);
            FillBox(world, maxX - 1, 6, maxZ - 5, maxX, 8, maxZ - 3, MaterialId.Air);
        }

        private static void BuildPorch(VoxelWorld world, int minX, int maxX, int minZ, int maxZ, int frontDir)
        {
            int centerX = (minX + maxX) / 2;
            int porchMinZ = frontDir > 0 ? maxZ + 1 : minZ - 2;
            int porchMaxZ = frontDir > 0 ? maxZ + 2 : minZ - 1;

            FillBox(world, centerX - 2, 1, porchMinZ, centerX + 2, 2, porchMaxZ, MaterialId.Concrete);
            FillBox(world, centerX - 2, 2, porchMinZ, centerX - 2, 4, porchMinZ, MaterialId.Wood);
            FillBox(world, centerX + 2, 2, porchMinZ, centerX + 2, 4, porchMinZ, MaterialId.Wood);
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

            FillBox(world, chimneyMinX, 2, chimneyMinZ, chimneyMaxX, 15, chimneyMaxZ, MaterialId.Brick);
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
                FillBox(world, driveMinX, 1, houseMaxZ + 1, driveMaxX, 2, SouthSidewalkMaxZ, MaterialId.Concrete);
                FillBox(world, doorX, 1, houseMaxZ + 1, doorX, 2, SouthSidewalkMaxZ, MaterialId.Concrete);
            }
            else
            {
                FillBox(world, driveMinX, 1, NorthSidewalkMinZ, driveMaxX, 2, houseMinZ - 1, MaterialId.Concrete);
                FillBox(world, doorX, 1, NorthSidewalkMinZ, doorX, 2, houseMinZ - 1, MaterialId.Concrete);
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
            for (int x = 14; x <= BaseWorldSizeX - 14; x += 24)
            {
                BuildStreetLight(world, x, SouthSidewalkMaxZ, armDir: 1);
                BuildStreetLight(world, x, NorthSidewalkMinZ, armDir: -1);
            }
        }

        private static void BuildStreetLight(VoxelWorld world, int x, int z, int armDir)
        {
            Set(world, x, 1, z, MaterialId.Concrete);
            FillBox(world, x, 2, z, x, 14, z, MaterialId.Metal);
            Set(world, x, 14, z + armDir, MaterialId.Metal);
            Set(world, x, 14, z + (armDir * 2), MaterialId.Metal);
            Set(world, x, 13, z + (armDir * 2), MaterialId.Concrete);
        }

        private static void BuildDetachmentValidationTower(VoxelWorld world)
        {
            FillBox(
                world,
                PrimaryChimneyBaseMinBase.x,
                0,
                PrimaryChimneyBaseMinBase.z,
                PrimaryChimneyBaseMaxBase.x,
                PrimaryChimneyBaseMaxBase.y,
                PrimaryChimneyBaseMaxBase.z,
                MaterialId.Concrete);

            FillBox(
                world,
                PrimaryChimneyBaseMinBase.x,
                PrimaryChimneyBaseMaxBase.y + 1,
                PrimaryChimneyBaseMinBase.z,
                PrimaryChimneyBaseMaxBase.x,
                20,
                PrimaryChimneyBaseMaxBase.z,
                MaterialId.Brick);

            for (int y = PrimaryChimneyBaseMaxBase.y + 1; y <= 20; y++)
            {
                for (int z = PrimaryChimneyBaseMinBase.z - 1; z <= PrimaryChimneyBaseMaxBase.z + 1; z++)
                {
                    for (int x = PrimaryChimneyBaseMinBase.x - 1; x <= PrimaryChimneyBaseMaxBase.x + 1; x++)
                    {
                        bool insideTower = x >= PrimaryChimneyBaseMinBase.x &&
                                           x <= PrimaryChimneyBaseMaxBase.x &&
                                           z >= PrimaryChimneyBaseMinBase.z &&
                                           z <= PrimaryChimneyBaseMaxBase.z;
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
            int sxMin = ScaleInt(minX);
            int syMin = ScaleInt(minY);
            int szMin = ScaleInt(minZ);

            int sxMax = ScaleInt(maxX + 1) - 1;
            int syMax = ScaleInt(maxY + 1) - 1;
            int szMax = ScaleInt(maxZ + 1) - 1;

            for (int z = szMin; z <= szMax; z++)
            {
                for (int y = syMin; y <= syMax; y++)
                {
                    for (int x = sxMin; x <= sxMax; x++)
                    {
                        world.SetVoxelSilently(x, y, z, (byte)material);
                    }
                }
            }
        }

        private static void Set(VoxelWorld world, int x, int y, int z, MaterialId material)
        {
            FillBox(world, x, y, z, x, y, z, material);
        }

        private static int ScaleInt(int value)
        {
            return value * ResolutionScale;
        }

        private static int ScaleRangeMaxInt(int value)
        {
            return ScaleInt(value + 1) - 1;
        }

        private static Vector3Int ScaleRangeMin(int x, int y, int z)
        {
            return new Vector3Int(ScaleInt(x), ScaleInt(y), ScaleInt(z));
        }

        private static Vector3Int ScaleRangeMax(int x, int y, int z)
        {
            return new Vector3Int(ScaleRangeMaxInt(x), ScaleRangeMaxInt(y), ScaleRangeMaxInt(z));
        }

        private static Vector3Int ScaleVector(int x, int y, int z)
        {
            return new Vector3Int(ScaleInt(x), ScaleInt(y), ScaleInt(z));
        }

        private static Vector3 ScaleVector(float x, float y, float z)
        {
            return new Vector3(x * ResolutionScale, y * ResolutionScale, z * ResolutionScale);
        }
    }
}
