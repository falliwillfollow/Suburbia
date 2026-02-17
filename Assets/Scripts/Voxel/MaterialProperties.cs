using System;
using Unity.Collections;
using UnityEngine;

namespace Suburbia.Voxel
{
    [Serializable]
    public struct MaterialProperties
    {
        public float Density;
        public float BondStrength;
        public float Brittleness;
        public float Friction;
        public float Restitution;
        public Color32 Color;
        public string Name;

        public MaterialProperties(
            string name,
            float density,
            float bondStrength,
            float brittleness,
            float friction,
            float restitution,
            Color32 color)
        {
            Name = name;
            Density = density;
            BondStrength = bondStrength;
            Brittleness = brittleness;
            Friction = friction;
            Restitution = restitution;
            Color = color;
        }
    }

    public static class VoxelMaterialTable
    {
        private static readonly byte[] SurfaceResponse =
        {
            0,   // Air
            72,  // Dirt
            58,  // Grass
            132, // Concrete
            148, // Brick
            164, // Wood
            242, // Metal
            126, // Asphalt
            96,  // Gravel
            142, // Shingle
            248  // Glass
        };

        private static readonly byte[] Opacity =
        {
            0,   // Air
            255, // Dirt
            255, // Grass
            255, // Concrete
            255, // Brick
            255, // Wood
            255, // Metal
            255, // Asphalt
            255, // Gravel
            255, // Shingle
            176  // Glass
        };

        public static readonly MaterialProperties[] Table =
        {
            new("Air", 0f, 0f, 0f, 0f, 0f, new Color32(0, 0, 0, 0)),
            new("Dirt", 1.2f, 0.2f, 0.8f, 0.7f, 0.1f, new Color32(120, 85, 50, 255)),
            new("Grass", 1.0f, 0.15f, 0.9f, 0.6f, 0.1f, new Color32(60, 130, 40, 255)),
            new("Concrete", 2.4f, 0.8f, 0.7f, 0.6f, 0.2f, new Color32(160, 160, 155, 255)),
            new("Brick", 2.0f, 0.6f, 0.8f, 0.65f, 0.15f, new Color32(160, 70, 50, 255)),
            new("Wood", 0.6f, 0.5f, 0.3f, 0.5f, 0.2f, new Color32(140, 100, 55, 255)),
            new("Metal", 7.8f, 0.95f, 0.1f, 0.4f, 0.3f, new Color32(180, 185, 190, 255)),
            new("Asphalt", 2.3f, 0.4f, 0.6f, 0.8f, 0.1f, new Color32(50, 50, 55, 255)),
            new("Gravel", 1.5f, 0.1f, 1.0f, 0.7f, 0.05f, new Color32(140, 135, 125, 255)),
            new("Shingle", 1.1f, 0.3f, 0.5f, 0.7f, 0.1f, new Color32(80, 60, 50, 255)),
            new("Glass", 2.5f, 0.25f, 1.0f, 0.35f, 0.03f, new Color32(178, 206, 224, 255)),
        };

        public static NativeArray<Color32> CreateColorArray(Allocator allocator)
        {
            var colors = new NativeArray<Color32>(Table.Length, allocator);
            for (int i = 0; i < Table.Length; i++)
            {
                colors[i] = Table[i].Color;
            }

            return colors;
        }

        public static NativeArray<byte> CreateSurfaceResponseArray(Allocator allocator)
        {
            var response = new NativeArray<byte>(SurfaceResponse.Length, allocator);
            for (int i = 0; i < SurfaceResponse.Length; i++)
            {
                response[i] = SurfaceResponse[i];
            }

            return response;
        }

        public static NativeArray<byte> CreateOpacityArray(Allocator allocator)
        {
            var opacity = new NativeArray<byte>(Opacity.Length, allocator);
            for (int i = 0; i < Opacity.Length; i++)
            {
                opacity[i] = Opacity[i];
            }

            return opacity;
        }

        public static byte GetSurfaceResponse(byte materialId)
        {
            if (materialId < SurfaceResponse.Length)
            {
                return SurfaceResponse[materialId];
            }

            return 64;
        }

        public static byte GetOpacity(byte materialId)
        {
            if (materialId < Opacity.Length)
            {
                return Opacity[materialId];
            }

            return 255;
        }
    }
}
