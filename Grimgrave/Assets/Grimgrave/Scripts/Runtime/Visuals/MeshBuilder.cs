using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Grimgrave.Visuals
{
    /// <summary>
    /// Builds flat-shaded, vertex-coloured meshes from simple primitives. Emission strength is stored in
    /// UV1.x so glowing details (windows, eyes, embers) need no extra materials.
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector2> emission = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();
        private readonly Stack<Matrix4x4> stack = new Stack<Matrix4x4>();
        private Matrix4x4 matrix = Matrix4x4.identity;

        public int VertexCount => vertices.Count;

        // ---- Transform stack -------------------------------------------------------------------

        public void Push(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            stack.Push(matrix);
            matrix *= Matrix4x4.TRS(position, rotation, scale);
        }

        public void Push(Vector3 position, Quaternion rotation) => Push(position, rotation, Vector3.one);
        public void Push(Vector3 position) => Push(position, Quaternion.identity, Vector3.one);

        public void Pop() => matrix = stack.Pop();

        // ---- Low level --------------------------------------------------------------------------

        /// <summary>Adds a quad. Winding is corrected so the face points along <paramref name="outward"/>.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color color, float glow = 0f)
        {
            a = matrix.MultiplyPoint3x4(a);
            b = matrix.MultiplyPoint3x4(b);
            c = matrix.MultiplyPoint3x4(c);
            d = matrix.MultiplyPoint3x4(d);
            outward = matrix.MultiplyVector(outward);

            Vector3 normal = Vector3.Cross(c - a, d - b);
            if (normal.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(normal, outward) < 0f)
            {
                (b, d) = (d, b);
                normal = -normal;
            }
            normal.Normalize();

            int start = vertices.Count;
            AddVertex(a, normal, color, glow);
            AddVertex(b, normal, color, glow);
            AddVertex(c, normal, color, glow);
            AddVertex(d, normal, color, glow);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color color, float glow = 0f)
        {
            a = matrix.MultiplyPoint3x4(a);
            b = matrix.MultiplyPoint3x4(b);
            c = matrix.MultiplyPoint3x4(c);
            outward = matrix.MultiplyVector(outward);

            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(normal, outward) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            normal.Normalize();

            int start = vertices.Count;
            AddVertex(a, normal, color, glow);
            AddVertex(b, normal, color, glow);
            AddVertex(c, normal, color, glow);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        private void AddVertex(Vector3 position, Vector3 normal, Color color, float glow)
        {
            vertices.Add(position);
            normals.Add(normal);
            colors.Add(color.linear);
            emission.Add(new Vector2(glow, 0f));
        }

        // ---- Primitives -------------------------------------------------------------------------

        public void Box(Vector3 center, Vector3 size, Color color, float glow = 0f) =>
            Box(center, size, Quaternion.identity, color, glow);

        public void Box(Vector3 center, Vector3 size, Quaternion rotation, Color color, float glow = 0f)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rotation * new Vector3(x * h.x, y * h.y, z * h.z);
            Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward;

            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), right, color, glow);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), -right, color, glow);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), up, color, glow);
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), -up, color, glow);
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), forward, color, glow);
            Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), -forward, color, glow);
        }

        /// <summary>A frustum standing on <paramref name="baseCenter"/>. A top radius of zero makes a cone.</summary>
        public void Cylinder(Vector3 baseCenter, float bottomRadius, float topRadius, float height, int sides,
            Color color, float glow = 0f, bool capTop = true, bool capBottom = false, float angleOffset = 0f)
        {
            float step = Mathf.PI * 2f / sides;
            float offset = angleOffset * Mathf.Deg2Rad;
            Vector3 top = baseCenter + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = offset + i * step, a1 = offset + (i + 1) * step;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = baseCenter + d0 * bottomRadius, b1 = baseCenter + d1 * bottomRadius;
                Vector3 t0 = top + d0 * topRadius, t1 = top + d1 * topRadius;
                Vector3 outward = (d0 + d1).normalized + Vector3.up * (bottomRadius - topRadius) / Mathf.Max(height, 0.001f);

                if (topRadius <= 0.0001f) Triangle(b0, top, b1, outward, color, glow);
                else Quad(b0, t0, t1, b1, outward, color, glow);

                if (capTop && topRadius > 0.0001f) Triangle(top, t1, t0, Vector3.up, color, glow);
                if (capBottom && bottomRadius > 0.0001f) Triangle(baseCenter, b0, b1, Vector3.down, color, glow);
            }
        }

        public void Cone(Vector3 baseCenter, float radius, float height, int sides, Color color, float glow = 0f,
            float angleOffset = 0f) =>
            Cylinder(baseCenter, radius, 0f, height, sides, color, glow, false, false, angleOffset);

        /// <summary>A low-poly ellipsoid.</summary>
        public void Sphere(Vector3 center, Vector3 radii, int rings, int segments, Color color, float glow = 0f)
        {
            for (int r = 0; r < rings; r++)
            {
                float v0 = Mathf.PI * r / rings - Mathf.PI * 0.5f;
                float v1 = Mathf.PI * (r + 1) / rings - Mathf.PI * 0.5f;
                for (int s = 0; s < segments; s++)
                {
                    float u0 = Mathf.PI * 2f * s / segments;
                    float u1 = Mathf.PI * 2f * (s + 1) / segments;
                    Vector3 p00 = SpherePoint(u0, v0), p10 = SpherePoint(u1, v0);
                    Vector3 p01 = SpherePoint(u0, v1), p11 = SpherePoint(u1, v1);
                    Vector3 outward = (p00 + p11) * 0.5f;
                    Quad(center + Vector3.Scale(p00, radii), center + Vector3.Scale(p01, radii),
                        center + Vector3.Scale(p11, radii), center + Vector3.Scale(p10, radii), outward, color, glow);
                }
            }
        }

        private static Vector3 SpherePoint(float u, float v) =>
            new Vector3(Mathf.Cos(v) * Mathf.Cos(u), Mathf.Sin(v), Mathf.Cos(v) * Mathf.Sin(u));

        /// <summary>A tapered limb between two points.</summary>
        public void Beam(Vector3 from, Vector3 to, float startRadius, float endRadius, int sides, Color color,
            float glow = 0f)
        {
            Vector3 direction = to - from;
            float length = direction.magnitude;
            if (length < 1e-5f) return;
            Push(from, Quaternion.FromToRotation(Vector3.up, direction / length));
            Cylinder(Vector3.zero, startRadius, endRadius, length, sides, color, glow, endRadius > 0f, true);
            Pop();
        }

        /// <summary>A flat torus lying in the XZ plane.</summary>
        public void Torus(Vector3 center, float radius, float tube, int segments, int sides, Color color, float glow = 0f)
        {
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * 2f * i / segments, a1 = Mathf.PI * 2f * (i + 1) / segments;
                for (int j = 0; j < sides; j++)
                {
                    float b0 = Mathf.PI * 2f * j / sides, b1 = Mathf.PI * 2f * (j + 1) / sides;
                    Vector3 p00 = TorusPoint(a0, b0, radius, tube), p10 = TorusPoint(a1, b0, radius, tube);
                    Vector3 p01 = TorusPoint(a0, b1, radius, tube), p11 = TorusPoint(a1, b1, radius, tube);
                    Vector3 ringCenter = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0f, Mathf.Sin((a0 + a1) * 0.5f)) * radius;
                    Vector3 outward = (p00 + p11) * 0.5f - ringCenter;
                    Quad(center + p00, center + p01, center + p11, center + p10, outward, color, glow);
                }
            }
        }

        private static Vector3 TorusPoint(float a, float b, float radius, float tube)
        {
            float r = radius + Mathf.Cos(b) * tube;
            return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(b) * tube, Mathf.Sin(a) * r);
        }

        /// <summary>A flat disc facing up.</summary>
        public void Disc(Vector3 center, float radius, int sides, Color color, float glow = 0f)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                Triangle(center, center + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius,
                    center + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius, Vector3.up, color, glow);
            }
        }

        /// <summary>A flat ring facing up, for selection and range indicators.</summary>
        public void FlatRing(Vector3 center, float innerRadius, float outerRadius, int sides, Color color, float glow = 0f)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Quad(center + d0 * innerRadius, center + d0 * outerRadius, center + d1 * outerRadius,
                    center + d1 * innerRadius, Vector3.up, color, glow);
            }
        }

        /// <summary>A gothic pointed arch panel facing -Z (used for windows and doors).</summary>
        public void PointedArch(Vector3 bottomCenter, float width, float height, float depth, Color color, float glow = 0f)
        {
            float shoulder = height - width * 0.75f;
            Box(bottomCenter + Vector3.up * shoulder * 0.5f, new Vector3(width, shoulder, depth), color, glow);
            const int steps = 4;
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps;
                float w = width * Mathf.Sqrt(1f - t * t * 0.95f) * (1f - t * 0.35f);
                float h = (height - shoulder) / steps;
                Box(bottomCenter + Vector3.up * (shoulder + h * (i + 0.5f)), new Vector3(w, h, depth), color, glow);
            }
        }

        public void Append(MeshBuilder other)
        {
            for (int i = 0; i < other.vertices.Count; i++)
            {
                vertices.Add(matrix.MultiplyPoint3x4(other.vertices[i]));
                normals.Add(matrix.MultiplyVector(other.normals[i]).normalized);
                colors.Add(other.colors[i]);
                emission.Add(other.emission[i]);
            }
            int offset = vertices.Count - other.vertices.Count;
            foreach (int index in other.triangles)
                triangles.Add(index + offset);
        }

        /// <summary>Copies a finished mesh into this builder under the current transform.</summary>
        public void Append(Mesh mesh, Matrix4x4 transform)
        {
            var srcVerts = mesh.vertices;
            var srcNormals = mesh.normals;
            var srcColors = mesh.colors;
            var srcGlow = new List<Vector2>();
            mesh.GetUVs(1, srcGlow);
            Matrix4x4 full = matrix * transform;
            int offset = vertices.Count;
            for (int i = 0; i < srcVerts.Length; i++)
            {
                vertices.Add(full.MultiplyPoint3x4(srcVerts[i]));
                normals.Add(full.MultiplyVector(srcNormals[i]).normalized);
                colors.Add(srcColors.Length > i ? srcColors[i] : Color.white);
                emission.Add(srcGlow.Count > i ? srcGlow[i] : Vector2.zero);
            }
            foreach (int index in mesh.triangles)
                triangles.Add(index + offset);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(1, emission);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }

        public void Clear()
        {
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            emission.Clear();
            triangles.Clear();
            stack.Clear();
            matrix = Matrix4x4.identity;
        }
    }
}
