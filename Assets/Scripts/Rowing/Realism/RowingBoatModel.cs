using System.Collections.Generic;
using UnityEngine;

namespace Rowing.Realism
{
    // A clinker-built rowing boat fitted around the existing boat collider.
    public static class RowingBoatModel
    {
        private const float Bow = 1.925f, Stern = -1.85f;
        private const int Strakes = 8, Stations = 34;

        // Must match HullWidth and HullAt in RowingWater.shader, which keeps water out of the hull.
        public static float Width(float z) =>
            .92f * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(z + .25f) / 2.18f, 2.6f)));
        public static float Sheer(float z) => .08f + .24f * Mathf.Pow((z + .25f) / 2.18f, 2f);
        private static float Keel(float z) => -.62f + .50f * Mathf.Pow(Mathf.Clamp01((z - .9f) / 1.05f), 2.2f);

        private static Vector3 Skin(float side, float z, float u, float outward)
        {
            float width = Width(z);
            var p = new Vector3(side * width * (1f - Mathf.Pow(1f - u, 2.2f)),
                Mathf.Lerp(Keel(z), Sheer(z), Mathf.Pow(u, 1.6f)), z);
            var away = new Vector3(side * Mathf.Lerp(.25f, 1f, u), -(1f - u), 0f).normalized;
            p += away * outward;
            if (p.x * side < 0f) p.x = 0f;
            return p;
        }

        private static void Sheet(RowingMeshBuilder mesh, float side, float u0, float u1, float out0, float out1, bool inside, float ao, float shift)
        {
            int start = mesh.Vertices.Count;
            for (int i = 0; i <= Stations; i++)
            {
                float z = Mathf.Lerp(Stern, Bow, Mathf.Pow(i / (float)Stations, .92f));
                for (int k = 0; k < 2; k++)
                    mesh.Add(Skin(side, z, k == 0 ? u0 : u1, k == 0 ? out0 : out1), Vector3.up,
                        new Vector2(z + shift, shift * 1.7f + k * .13f), new Color(ao, 0f, .5f));
            }
            for (int i = 0; i < Stations; i++)
            {
                int a = start + i * 2;
                if (side > 0f != inside) mesh.Quad(a, a + 1, a + 3, a + 2);
                else mesh.Quad(a, a + 2, a + 3, a + 1);
            }
        }

        public static Mesh Planking()
        {
            var mesh = new RowingMeshBuilder();
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < Strakes; k++)
                {
                    float u0 = k / (float)Strakes, u1 = (k + 1f) / Strakes, shift = k * 3.37f + side;
                    Sheet(mesh, side, u0, u1, .022f, .004f, false, .95f, shift);
                    Sheet(mesh, side, u0, u0 + .002f, .004f, .022f, false, .45f, shift);
                    if (k > 0) Sheet(mesh, side, u0 - .002f, u0, -.029f, -.016f, true, .6f, shift);
                    Sheet(mesh, side, u0, u1, -.016f, -.030f, true, Mathf.Lerp(.72f, 1f, u1), shift + 9f);
                }
            return mesh.ToMesh("Clinker Hull", true);
        }

        public static Mesh Fittings()
        {
            var mesh = new RowingMeshBuilder();
            var light = new Color(1f, 0f, .5f);
            var dim = new Color(.88f, 0f, .5f);
            for (int side = -1; side <= 1; side += 2)
            {
                var rail = new List<Vector3>();
                for (int i = 0; i <= 40; i++)
                {
                    float z = Mathf.Lerp(Stern - .01f, Bow, i / 40f);
                    rail.Add(Skin(side, z, 1f, .004f) + Vector3.up * .006f);
                }
                mesh.Tube(rail, t => .034f, 8, light, .72f);
                for (int i = 0; i < 11; i++)
                {
                    float z = -1.62f + i * .31f;
                    var rib = new List<Vector3>();
                    for (int k = 0; k <= 9; k++) rib.Add(Skin(side, z, Mathf.Lerp(.12f, .985f, k / 9f), -.036f));
                    mesh.Tube(rib, t => .017f, 6, dim);
                }
                // Seat risers run along both sides under the benches.
                var riser = new List<Vector3>();
                for (int i = 0; i <= 14; i++) riser.Add(Skin(side, Mathf.Lerp(-1.6f, 1.15f, i / 14f), .72f, -.05f));
                mesh.Tube(riser, t => .02f, 6, dim);
                mesh.Board(new Vector3(side * .925f, .105f, -.25f), new Vector3(.075f, .05f, .30f), Quaternion.identity, light, .01f);
            }
            for (int i = -3; i <= 3; i++)
            {
                float length = 2.75f - Mathf.Abs(i) * .22f;
                mesh.Board(new Vector3(i * .112f, -.435f, -.30f - Mathf.Abs(i) * .04f), new Vector3(.102f, .018f, length), Quaternion.identity, dim, .004f);
            }
            foreach (float z in new[] { -1.02f, .42f })
                for (int plank = 0; plank < 2; plank++)
                {
                    float at = z + (plank - .5f) * .142f;
                    mesh.Board(new Vector3(0f, -.11f, at), new Vector3(Width(at) * 1.80f, .028f, .136f), Quaternion.identity, light);
                }
            mesh.Board(new Vector3(0f, -.27f, .42f), new Vector3(.045f, .30f, .06f), Quaternion.identity, dim);
            // Small deck in the bow, cut to the shape of the hull.
            for (int i = 0; i < 6; i++)
            {
                float z = 1.32f + i * .092f;
                mesh.Board(new Vector3(0f, Sheer(z) - .035f, z), new Vector3(Mathf.Max(.05f, Width(z + .03f) * 1.88f), .022f, .086f), Quaternion.Euler(-7f, 0f, 0f), light, .005f);
            }
            var stem = new List<Vector3>();
            for (int i = 0; i <= 9; i++)
            {
                float t = i / 9f;
                stem.Add(new Vector3(0f, Mathf.Lerp(-.60f, Sheer(Bow) + .07f, t), Mathf.Lerp(1.12f, Bow + .02f, Mathf.Sqrt(t))));
            }
            mesh.Tube(stem, t => .032f, 7, light);
            // Transom: horizontal planks trimmed to the stern section.
            for (int k = 0; k < 6; k++)
            {
                float y = Mathf.Lerp(-.56f, .15f, (k + .5f) / 6f);
                float u = Mathf.Pow(Mathf.InverseLerp(Keel(Stern), Sheer(Stern), y), 1f / 1.6f);
                mesh.Board(new Vector3(0f, y, Stern + .015f), new Vector3(Skin(1f, Stern, u, .015f).x * 2f, .121f, .034f), Quaternion.identity, light, .004f);
            }
            return mesh.ToMesh("Boat Fittings");
        }

        public static Mesh Rope()
        {
            var mesh = new RowingMeshBuilder();
            var path = new List<Vector3>();
            for (int i = 0; i <= 150; i++)
            {
                float angle = i * .22f, radius = .20f - .0007f * i + .008f * Mathf.Sin(i * .7f);
                path.Add(new Vector3(.06f + Mathf.Cos(angle) * radius, -.405f + (i / 29) * .019f, .86f + Mathf.Sin(angle) * radius));
            }
            path.Add(new Vector3(.05f, -.2f, 1.15f));
            path.Add(new Vector3(0f, .05f, 1.30f));
            path.Add(new Vector3(0f, .16f, 1.36f));
            mesh.Tube(path, t => .0125f, 7, new Color(1f, 0f, .5f));
            return mesh.ToMesh("Rope");
        }

        public static Mesh Rowlocks()
        {
            var mesh = new RowingMeshBuilder();
            for (int side = -1; side <= 1; side += 2)
            {
                var fork = new List<Vector3>();
                for (int i = 0; i <= 12; i++)
                {
                    float angle = Mathf.Lerp(-200f, 20f, i / 12f) * Mathf.Deg2Rad;
                    fork.Add(new Vector3(side * .955f, .175f + Mathf.Sin(angle) * .042f, -.25f + Mathf.Cos(angle) * .042f));
                }
                mesh.Tube(fork, t => .008f, 7, Color.white);
                mesh.Tube(new[] { new Vector3(side * .955f, .10f, -.25f), new Vector3(side * .955f, .135f, -.25f) }, t => .012f, 8, Color.white);
            }
            return mesh.ToMesh("Rowlocks");
        }

        // Points out along +X from the rowlock, for the right-hand oar.
        public static Mesh Oar(float side)
        {
            var mesh = new RowingMeshBuilder();
            var shaft = new List<Vector3>();
            for (int i = 0; i <= 24; i++) shaft.Add(new Vector3(side * Mathf.Lerp(-.80f, 1.36f, i / 24f), 0f, 0f));
            mesh.Tube(shaft, t => t < .085f ? .0185f : t > .33f && t < .43f ? .031f : Mathf.Lerp(.027f, .021f, t), 12, Color.white);
            // The blade is a thin, slightly cupped spoon.
            int start = mesh.Vertices.Count;
            const int rows = 16, columns = 8;
            for (int face = 0; face < 2; face++)
                for (int r = 0; r <= rows; r++)
                    for (int c = 0; c <= columns; c++)
                    {
                        float t = r / (float)rows, w = c / (float)columns * 2f - 1f;
                        float half = Mathf.Lerp(.022f, .092f, Mathf.SmoothStep(0f, 1f, t * 2.2f)) * (t > .94f ? .93f : 1f);
                        float cup = -.022f * (1f - w * w) * Mathf.Sin(t * Mathf.PI * .8f);
                        float thick = .0045f + .016f * Mathf.Exp(-w * w * 14f) * (1f - t);
                        mesh.Add(new Vector3(side * (1.30f + t * .52f), w * half, cup + (face == 0 ? thick : -thick) * (1f - .7f * w * w)),
                            Vector3.forward, new Vector2(t * .52f + 2f, w * half), Color.white);
                    }
            int ring = columns + 1, sheet = (rows + 1) * ring;
            for (int face = 0; face < 2; face++)
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < columns; c++)
                    {
                        int a = start + face * sheet + r * ring + c;
                        if (face == 0 == side > 0f) mesh.Quad(a, a + ring, a + ring + 1, a + 1);
                        else mesh.Quad(a, a + 1, a + ring + 1, a + ring);
                    }
            return mesh.ToMesh("Oar", true);
        }
    }
}
