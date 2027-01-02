using System.Collections.Generic;
using UnityEngine;

namespace Rowing.Realism
{
    // Plant and rock shapes. A fixed random seed gives every player the same course.
    public static class RowingNature
    {
        private static float Range(System.Random random, float a, float b) => a + (float)random.NextDouble() * (b - a);

        public static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f, amplitude = .5f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amplitude * Mathf.PerlinNoise(x + 311.7f + i * 17.3f, z + 173.1f - i * 9.1f);
                x *= 2.03f;
                z *= 2.03f;
                amplitude *= .5f;
            }
            return sum;
        }

        // Each plant picture holds four different plants; the small margin keeps neighbours from bleeding in.
        private static Vector2 Card(int plant, float u, float v) =>
            new Vector2((plant % 2 + Mathf.Lerp(.004f, .996f, u)) * .5f, (plant / 2 + Mathf.Lerp(.004f, .996f, v)) * .5f);

        public static RowingMeshBuilder GrassTuft(System.Random random)
        {
            var grass = new RowingMeshBuilder();
            for (int i = 0; i < 3; i++)
            {
                float yaw = (i * 60f + Range(random, -25f, 25f)) * Mathf.Deg2Rad, tone = Range(random, .35f, .65f);
                var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * .5f;
                Vector3 lean = new Vector3(Range(random, -.22f, .22f), 1f, Range(random, -.22f, .22f));
                int plant = random.Next(4), a = grass.Add(-side, Vector3.up, Card(plant, 0f, 0f), new Color(.3f, 0f, tone));
                grass.Add(-side + lean, Vector3.up, Card(plant, 0f, 1f), new Color(1f, .6f, tone));
                grass.Add(side + lean, Vector3.up, Card(plant, 1f, 1f), new Color(1f, .6f, tone));
                grass.Add(side, Vector3.up, Card(plant, 1f, 0f), new Color(.3f, 0f, tone));
                grass.Quad(a, a + 1, a + 2, a + 3);
            }
            return grass;
        }
    }
}
