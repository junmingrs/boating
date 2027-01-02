using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rowing.Realism
{
    // Collects geometry. Vertex colour is r: occlusion, g: wind sway, b: per-plant tone.
    public sealed class RowingMeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();
        public bool Empty => triangles.Count == 0;

        // Copies an imported model so many of them can share one mesh.
        public static RowingMeshBuilder From(Mesh mesh)
        {
            var copy = new RowingMeshBuilder();
            copy.Vertices.AddRange(mesh.vertices);
            copy.Normals.AddRange(mesh.normals);
            copy.uvs.AddRange(mesh.uv);
            copy.colors.AddRange(mesh.colors32);
            copy.triangles.AddRange(mesh.triangles);
            return copy;
        }

        public int Add(Vector3 position, Vector3 normal, Vector2 uv, Color color)
        {
            Vertices.Add(position);
            Normals.Add(normal);
            uvs.Add(uv);
            colors.Add(color);
            return Vertices.Count - 1;
        }

        public void Triangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        public void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        public void Append(RowingMeshBuilder other, Matrix4x4 matrix, float tone = 0f)
        {
            int start = Vertices.Count;
            for (int i = 0; i < other.Vertices.Count; i++)
            {
                Color color = other.colors[i];
                if (tone > 0f) color.b = tone;
                Add(matrix.MultiplyPoint3x4(other.Vertices[i]),
                    matrix.MultiplyVector(other.Normals[i]).normalized, other.uvs[i], color);
            }
            foreach (int index in other.triangles) triangles.Add(start + index);
        }

        // A round bar through a list of points. UV.x runs along its length in metres.
        public void Tube(IReadOnlyList<Vector3> path, System.Func<float, float> radius, int sides,
            Color color, float flatten = 1f, float sway = 0f)
        {
            int start = Vertices.Count;
            float length = 0f;
            Vector3 side = Vector3.zero;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 forward = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                if (i == 0) side = Vector3.Cross(forward, Mathf.Abs(forward.y) > .9f ? Vector3.right : Vector3.up).normalized;
                else length += Vector3.Distance(path[i], path[i - 1]);
                side = Vector3.ProjectOnPlane(side, forward).normalized;
                Vector3 up = Vector3.Cross(side, forward);
                float t = i / (float)(path.Count - 1);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    Vector3 offset = side * Mathf.Cos(angle) + up * (Mathf.Sin(angle) * flatten);
                    color.g = sway * t * t;
                    Add(path[i] + offset * radius(t), offset.normalized,
                        new Vector2(length, s / (float)sides * radius(0f) * 6.28f), color);
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < path.Count - 1; i++)
                for (int s = 0; s < sides; s++)
                    Quad(start + i * ring + s, start + (i + 1) * ring + s,
                        start + (i + 1) * ring + s + 1, start + i * ring + s + 1);
            foreach (int end in new[] { 0, path.Count - 1 })
            {
                Vector3 normal = (path[end] - path[end == 0 ? 1 : end - 1]).normalized;
                int center = Add(path[end], normal, Vector2.zero, color);
                for (int s = 0; s < sides; s++)
                {
                    int a = start + end * ring + s;
                    if (end == 0) Triangle(center, a, a + 1);
                    else Triangle(center, a + 1, a);
                }
            }
        }

        // A board with chamfered edges, so close-up edges catch the light.
        public void Board(Vector3 center, Vector3 size, Quaternion rotation, Color color, float bevel = .008f)
        {
            Vector3 h = size * .5f;
            int along = size.x >= size.y && size.x >= size.z ? 0 : size.z >= size.y ? 2 : 1;
            float shift = Mathf.Abs(center.x * 3.1f + center.y * 5.3f + center.z * 7.7f);
            void Face(params Vector3[] p)
            {
                Vector3 normal = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                if (Vector3.Dot(normal, p[0] + p[1] + p[2]) < 0f)
                {
                    System.Array.Reverse(p);
                    normal = -normal;
                }
                int first = Vertices.Count;
                foreach (Vector3 v in p)
                    Add(center + rotation * v, rotation * normal,
                        new Vector2(v[along] + shift, v[(along + 1) % 3] + v[(along + 2) % 3] + shift), color);
                for (int i = 1; i < p.Length - 1; i++) Triangle(first, first + i, first + i + 1);
            }
            Vector3 Corner(int axis, float x, float y, float z)
            {
                var v = new Vector3(x * h.x, y * h.y, z * h.z);
                for (int i = 0; i < 3; i++) if (i != axis) v[i] -= Mathf.Sign(v[i]) * bevel;
                return v;
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Face(Corner(0, s, -1, -1), Corner(0, s, 1, -1), Corner(0, s, 1, 1), Corner(0, s, -1, 1));
                Face(Corner(1, -1, s, -1), Corner(1, 1, s, -1), Corner(1, 1, s, 1), Corner(1, -1, s, 1));
                Face(Corner(2, -1, -1, s), Corner(2, 1, -1, s), Corner(2, 1, 1, s), Corner(2, -1, 1, s));
                for (int t = -1; t <= 1; t += 2)
                {
                    Face(Corner(0, s, t, -1), Corner(0, s, t, 1), Corner(1, s, t, 1), Corner(1, s, t, -1));
                    Face(Corner(0, s, -1, t), Corner(0, s, 1, t), Corner(2, s, 1, t), Corner(2, s, -1, t));
                    Face(Corner(1, -1, s, t), Corner(1, 1, s, t), Corner(2, 1, s, t), Corner(2, -1, s, t));
                    for (int u = -1; u <= 1; u += 2)
                        Face(Corner(0, s, t, u), Corner(1, s, t, u), Corner(2, s, t, u));
                }
            }
        }

        public Mesh ToMesh(string name, bool smoothNormals = false)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            if (smoothNormals) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
