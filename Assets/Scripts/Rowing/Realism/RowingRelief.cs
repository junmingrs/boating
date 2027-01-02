using LPMGames.Terrain.Erosion;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Rowing.Realism
{
    // Rain-carved hills and mountains for the whole landscape, worked out once when a course loads.
    public sealed class RowingRelief
    {
        private const float Cell = 2.5f, HillWidth = 210f, MountainWidth = 880f;
        private readonly Vector2 corner;
        private readonly int count;
        private readonly float4[] field; // hills, mountains (metres), then how much each point is a ridge (1) or a gully (-1)

        [BurstCompile(CompileSynchronously = true)]
        private struct Carve : IJobParallelFor
        {
            public float2 Corner;
            public int Count, Seed;
            public TerrainErosionConfig Shape;
            [WriteOnly] public NativeArray<float4> Field;

            public void Execute(int i)
            {
                float2 p = Corner + new float2(i % Count, i / Count) * Cell;
                ErosionSample hill = AdvancedTerrainErosion.Sample(p / HillWidth, in Shape, Seed);
                ErosionSample mountain = AdvancedTerrainErosion.Sample(p / MountainWidth, in Shape, Seed + 7);
                Field[i] = new float4((hill.Height - .5f) * HillWidth, (mountain.Height - .5f) * MountainWidth, hill.RidgeWeight, mountain.RidgeWeight);
            }
        }

        public RowingRelief(Vector2 middle, float reach, int seed)
        {
            corner = middle - Vector2.one * reach;
            count = Mathf.CeilToInt(reach * 2f / Cell) + 2;
            var result = new NativeArray<float4>(count * count, Allocator.TempJob);
            new Carve
            {
                Corner = corner, Count = count, Seed = seed, Field = result,
                Shape = new TerrainErosionConfig
                {
                    Terrain = new TerrainConfig { Frequency = 3f, Amplitude = .125f, Octaves = 3, Gain = .3f, Lacunarity = 2f, TerrainHeightOffset = new float2(-.65f, 0f) },
                    Erosion = new ErosionConfig
                    {
                        Scale = .15f, Strength = .22f, GullyWeight = .5f, Detail = 1.5f, Rounding = new float4(.1f, 0f, .1f, 2f),
                        Onset = new float4(1.25f, 1.25f, 2.8f, 1.5f), AssumedSlope = new float2(.7f, 1f), CellScale = .7f,
                        Octaves = 5, Gain = .5f, Lacunarity = 2f, Normalization = .5f
                    }
                }
            }.Schedule(result.Length, 512).Complete();
            field = result.ToArray();
            result.Dispose();
        }

        // Points beyond the edge repeat the edge.
        public float4 At(float x, float z)
        {
            float2 p = math.clamp((new float2(x, z) - (float2)corner) / Cell, 0f, count - 1.001f);
            int2 i = (int2)p;
            float2 f = p - i;
            int a = i.y * count + i.x;
            return math.lerp(math.lerp(field[a], field[a + 1], f.x), math.lerp(field[a + count], field[a + count + 1], f.x), f.y);
        }
    }
}
