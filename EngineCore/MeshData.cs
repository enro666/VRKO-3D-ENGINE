using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;

namespace VRKO_3D_ENGINE.EngineCore
{
    public class MeshData : IDisposable
    {
        public uint Vao { get; private set; }
        public uint Vbo { get; private set; }
        public int VertexCount { get; private set; }
        public PrimitiveType DrawPrimitive { get; private set; }
        private readonly GL _gl;

        public unsafe MeshData(GL gl, float[] vertices, PrimitiveType primitive = PrimitiveType.Triangles)
        {
            _gl = gl;
            DrawPrimitive = primitive;
            VertexCount = vertices.Length / 8;

            Vao = _gl.GenVertexArray();
            Vbo = _gl.GenBuffer();

            _gl.BindVertexArray(Vao);
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, Vbo);

            fixed (void* v = &vertices[0])
            {
                _gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(vertices.Length * sizeof(float)), v, BufferUsageARB.StaticDraw);
            }

            uint stride = 8 * sizeof(float);
            _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
            _gl.EnableVertexAttribArray(0);
            _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));
            _gl.EnableVertexAttribArray(1);
            _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)(6 * sizeof(float)));
            _gl.EnableVertexAttribArray(2);
        }

        public void Draw()
        {
            _gl.BindVertexArray(Vao);
            _gl.DrawArrays(DrawPrimitive, 0, (uint)VertexCount);
        }

        public void Dispose()
        {
            _gl.DeleteBuffer(Vbo);
            _gl.DeleteVertexArray(Vao);
        }

        public static float[] CreateGridVertices(int halfExtent = 30, float step = 1.0f, float yLevel = -2.0f)
        {
            var list = new List<float>();
            void AddLine(Vector3 a, Vector3 b)
            {
                list.AddRange(new float[] { a.X, a.Y, a.Z, 0, 1, 0, 0, 0 });
                list.AddRange(new float[] { b.X, b.Y, b.Z, 0, 1, 0, 0, 0 });
            }

            float max = halfExtent * step;
            for (int i = -halfExtent; i <= halfExtent; i++)
            {
                float pos = i * step;
                AddLine(new Vector3(pos, yLevel, -max), new Vector3(pos, yLevel, max));
                AddLine(new Vector3(-max, yLevel, pos), new Vector3(max, yLevel, pos));
            }
            return list.ToArray();
        }

        public static float[] CreateSingleArrowVertices(Vector3 dir, float length = 1.6f)
        {
            var list = new List<float>();
            Vector3 d = Vector3.Normalize(dir);
            Vector3 tip = d * length;

            void AddLine(Vector3 a, Vector3 b)
            {
                list.AddRange(new float[] { a.X, a.Y, a.Z, 0, 1, 0, 0, 0 });
                list.AddRange(new float[] { b.X, b.Y, b.Z, 0, 1, 0, 0, 0 });
            }

            AddLine(Vector3.Zero, tip);

            Vector3 upRef = Math.Abs(d.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
            Vector3 side1 = Vector3.Normalize(Vector3.Cross(d, upRef));
            Vector3 side2 = Vector3.Normalize(Vector3.Cross(d, side1));

            float headLen = 0.24f;
            float headWid = 0.09f;
            Vector3 basePt = tip - d * headLen;

            Vector3 p1 = basePt + side1 * headWid;
            Vector3 p2 = basePt - side1 * headWid;
            Vector3 p3 = basePt + side2 * headWid;
            Vector3 p4 = basePt - side2 * headWid;

            AddLine(tip, p1); AddLine(tip, p2); AddLine(tip, p3); AddLine(tip, p4);
            AddLine(p1, p3); AddLine(p3, p2); AddLine(p2, p4); AddLine(p4, p1);

            return list.ToArray();
        }

        public static float[] CreateRotationRingVertices(Vector3 axis, float radius = 1.45f, int segments = 48)
        {
            var list = new List<float>();
            Vector3 n = Vector3.Normalize(axis);
            Vector3 refVec = Math.Abs(n.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
            Vector3 u = Vector3.Normalize(Vector3.Cross(n, refVec));
            Vector3 v = Vector3.Normalize(Vector3.Cross(n, u));

            for (int i = 0; i < segments; i++)
            {
                float a1 = (i / (float)segments) * MathF.PI * 2f;
                float a2 = ((i + 1) / (float)segments) * MathF.PI * 2f;

                Vector3 pt1 = (u * MathF.Cos(a1) + v * MathF.Sin(a1)) * radius;
                Vector3 pt2 = (u * MathF.Cos(a2) + v * MathF.Sin(a2)) * radius;

                list.AddRange(new float[] { pt1.X, pt1.Y, pt1.Z, 0, 1, 0, 0, 0 });
                list.AddRange(new float[] { pt2.X, pt2.Y, pt2.Z, 0, 1, 0, 0, 0 });
            }
            return list.ToArray();
        }

        public static float[] CreateScaleHandleVertices(Vector3 dir, float length = 1.55f)
        {
            var list = new List<float>();
            Vector3 d = Vector3.Normalize(dir);
            Vector3 end = d * length;

            void AddLine(Vector3 a, Vector3 b)
            {
                list.AddRange(new float[] { a.X, a.Y, a.Z, 0, 1, 0, 0, 0 });
                list.AddRange(new float[] { b.X, b.Y, b.Z, 0, 1, 0, 0, 0 });
            }

            AddLine(Vector3.Zero, end);
            float s = 0.08f;
            Vector3[] c = {
                end + new Vector3(-s,-s,-s), end + new Vector3(s,-s,-s),
                end + new Vector3(s, s,-s),  end + new Vector3(-s, s,-s),
                end + new Vector3(-s,-s, s), end + new Vector3(s,-s, s),
                end + new Vector3(s, s, s),  end + new Vector3(-s, s, s)
            };
            AddLine(c[0], c[1]); AddLine(c[1], c[2]); AddLine(c[2], c[3]); AddLine(c[3], c[0]);
            AddLine(c[4], c[5]); AddLine(c[5], c[6]); AddLine(c[6], c[7]); AddLine(c[7], c[4]);
            AddLine(c[0], c[4]); AddLine(c[1], c[5]); AddLine(c[2], c[6]); AddLine(c[3], c[7]);

            return list.ToArray();
        }

        public static float[] CreateCubeVertices()
        {
            return new float[] {
                -0.5f, -0.5f, -0.5f,  0f,  0f, -1f,  0f, 0f,
                 0.5f, -0.5f, -0.5f,  0f,  0f, -1f,  1f, 0f,
                 0.5f,  0.5f, -0.5f,  0f,  0f, -1f,  1f, 1f,
                 0.5f,  0.5f, -0.5f,  0f,  0f, -1f,  1f, 1f,
                -0.5f,  0.5f, -0.5f,  0f,  0f, -1f,  0f, 1f,
                -0.5f, -0.5f, -0.5f,  0f,  0f, -1f,  0f, 0f,

                -0.5f, -0.5f,  0.5f,  0f,  0f,  1f,  0f, 0f,
                 0.5f, -0.5f,  0.5f,  0f,  0f,  1f,  1f, 0f,
                 0.5f,  0.5f,  0.5f,  0f,  0f,  1f,  1f, 1f,
                 0.5f,  0.5f,  0.5f,  0f,  0f,  1f,  1f, 1f,
                -0.5f,  0.5f,  0.5f,  0f,  0f,  1f,  0f, 1f,
                -0.5f, -0.5f,  0.5f,  0f,  0f,  1f,  0f, 0f,

                -0.5f,  0.5f,  0.5f, -1f,  0f,  0f,  1f, 0f,
                -0.5f,  0.5f, -0.5f, -1f,  0f,  0f,  1f, 1f,
                -0.5f, -0.5f, -0.5f, -1f,  0f,  0f,  0f, 1f,
                -0.5f, -0.5f, -0.5f, -1f,  0f,  0f,  0f, 1f,
                -0.5f, -0.5f,  0.5f, -1f,  0f,  0f,  0f, 0f,
                -0.5f,  0.5f,  0.5f, -1f,  0f,  0f,  1f, 0f,

                 0.5f,  0.5f,  0.5f,  1f,  0f,  0f,  1f, 0f,
                 0.5f,  0.5f, -0.5f,  1f,  0f,  0f,  1f, 1f,
                 0.5f, -0.5f, -0.5f,  1f,  0f,  0f,  0f, 1f,
                 0.5f, -0.5f, -0.5f,  1f,  0f,  0f,  0f, 1f,
                 0.5f, -0.5f,  0.5f,  1f,  0f,  0f,  0f, 0f,
                 0.5f,  0.5f,  0.5f,  1f,  0f,  0f,  1f, 0f,

                -0.5f, -0.5f, -0.5f,  0f, -1f,  0f,  0f, 1f,
                 0.5f, -0.5f, -0.5f,  0f, -1f,  0f,  1f, 1f,
                 0.5f, -0.5f,  0.5f,  0f, -1f,  0f,  1f, 0f,
                 0.5f, -0.5f,  0.5f,  0f, -1f,  0f,  1f, 0f,
                -0.5f, -0.5f,  0.5f,  0f, -1f,  0f,  0f, 0f,
                -0.5f, -0.5f, -0.5f,  0f, -1f,  0f,  0f, 1f,

                -0.5f,  0.5f, -0.5f,  0f,  1f,  0f,  0f, 1f,
                 0.5f,  0.5f, -0.5f,  0f,  1f,  0f,  1f, 1f,
                 0.5f,  0.5f,  0.5f,  0f,  1f,  0f,  1f, 0f,
                 0.5f,  0.5f,  0.5f,  0f,  1f,  0f,  1f, 0f,
                -0.5f,  0.5f,  0.5f,  0f,  1f,  0f,  0f, 0f,
                -0.5f,  0.5f, -0.5f,  0f,  1f,  0f,  0f, 1f
            };
        }

        public static float[] CreatePyramidVertices()
        {
            return new float[] {
                -0.5f, -0.5f, -0.5f,  0f, -1f, 0f,  0f, 0f,
                 0.5f, -0.5f, -0.5f,  0f, -1f, 0f,  1f, 0f,
                 0.5f, -0.5f,  0.5f,  0f, -1f, 0f,  1f, 1f,
                 0.5f, -0.5f,  0.5f,  0f, -1f, 0f,  1f, 1f,
                -0.5f, -0.5f,  0.5f,  0f, -1f, 0f,  0f, 1f,
                -0.5f, -0.5f, -0.5f,  0f, -1f, 0f,  0f, 0f,

                -0.5f, -0.5f,  0.5f,  0f, 0.44f, 0.89f,  0f, 0f,
                 0.5f, -0.5f,  0.5f,  0f, 0.44f, 0.89f,  1f, 0f,
                 0.0f,  0.5f,  0.0f,  0f, 0.44f, 0.89f,  0.5f, 1f,

                 0.5f, -0.5f,  0.5f,  0.89f, 0.44f, 0f,  0f, 0f,
                 0.5f, -0.5f, -0.5f,  0.89f, 0.44f, 0f,  1f, 0f,
                 0.0f,  0.5f,  0.0f,  0.89f, 0.44f, 0f,  0.5f, 1f,

                 0.5f, -0.5f, -0.5f,  0f, 0.44f, -0.89f,  0f, 0f,
                -0.5f, -0.5f, -0.5f,  0f, 0.44f, -0.89f,  1f, 0f,
                 0.0f,  0.5f,  0.0f,  0f, 0.44f, -0.89f,  0.5f, 1f,

                -0.5f, -0.5f, -0.5f, -0.89f, 0.44f, 0f,  0f, 0f,
                -0.5f, -0.5f,  0.5f, -0.89f, 0.44f, 0f,  1f, 0f,
                 0.0f,  0.5f,  0.0f, -0.89f, 0.44f, 0f,  0.5f, 1f
            };
        }

        public static float[] CreateSphereVertices(int latitudes = 16, int longitudes = 16)
        {
            var list = new List<float>();
            for (int i = 0; i <= latitudes; i++)
            {
                float theta1 = i * MathF.PI / latitudes;
                float theta2 = (i + 1) * MathF.PI / latitudes;

                for (int j = 0; j <= longitudes; j++)
                {
                    float phi = j * 2f * MathF.PI / longitudes;

                    float x1 = MathF.Sin(theta1) * MathF.Cos(phi);
                    float y1 = MathF.Cos(theta1);
                    float z1 = MathF.Sin(theta1) * MathF.Sin(phi);
                    Vector3 p1 = new Vector3(x1, y1, z1) * 0.5f;
                    Vector3 n1 = Vector3.Normalize(new Vector3(x1, y1, z1));
                    Vector2 uv1 = new Vector2((float)j / longitudes, (float)i / latitudes);

                    float x2 = MathF.Sin(theta2) * MathF.Cos(phi);
                    float y2 = MathF.Cos(theta2);
                    float z2 = MathF.Sin(theta2) * MathF.Sin(phi);
                    Vector3 p2 = new Vector3(x2, y2, z2) * 0.5f;
                    Vector3 n2 = Vector3.Normalize(new Vector3(x2, y2, z2));
                    Vector2 uv2 = new Vector2((float)j / longitudes, (float)(i + 1) / latitudes);

                    float phiNext = (j + 1) * 2f * MathF.PI / longitudes;
                    float x3 = MathF.Sin(theta1) * MathF.Cos(phiNext);
                    float y3 = MathF.Cos(theta1);
                    float z3 = MathF.Sin(theta1) * MathF.Sin(phiNext);
                    Vector3 p3 = new Vector3(x3, y3, z3) * 0.5f;
                    Vector3 n3 = Vector3.Normalize(new Vector3(x3, y3, z3));
                    Vector2 uv3 = new Vector2((float)(j + 1) / longitudes, (float)i / latitudes);

                    float x4 = MathF.Sin(theta2) * MathF.Cos(phiNext);
                    float y4 = MathF.Cos(theta2);
                    float z4 = MathF.Sin(theta2) * MathF.Sin(phiNext);
                    Vector3 p4 = new Vector3(x4, y4, z4) * 0.5f;
                    Vector3 n4 = Vector3.Normalize(new Vector3(x4, y4, z4));
                    Vector2 uv4 = new Vector2((float)(j + 1) / longitudes, (float)(i + 1) / latitudes);

                    list.AddRange(new float[] { p1.X, p1.Y, p1.Z, n1.X, n1.Y, n1.Z, uv1.X, uv1.Y });
                    list.AddRange(new float[] { p3.X, p3.Y, p3.Z, n3.X, n3.Y, n3.Z, uv3.X, uv3.Y });
                    list.AddRange(new float[] { p2.X, p2.Y, p2.Z, n2.X, n2.Y, n2.Z, uv2.X, uv2.Y });

                    list.AddRange(new float[] { p3.X, p3.Y, p3.Z, n3.X, n3.Y, n3.Z, uv3.X, uv3.Y });
                    list.AddRange(new float[] { p4.X, p4.Y, p4.Z, n4.X, n4.Y, n4.Z, uv4.X, uv4.Y });
                    list.AddRange(new float[] { p2.X, p2.Y, p2.Z, n2.X, n2.Y, n2.Z, uv2.X, uv2.Y });
                }
            }
            return list.ToArray();
        }

        public static float[] CreateCylinderVertices(int segments = 24)
        {
            var list = new List<float>();
            float halfH = 0.5f;

            for (int i = 0; i < segments; i++)
            {
                float a1 = (i / (float)segments) * MathF.PI * 2f;
                float a2 = ((i + 1) / (float)segments) * MathF.PI * 2f;

                float x1 = MathF.Cos(a1), z1 = MathF.Sin(a1);
                float x2 = MathF.Cos(a2), z2 = MathF.Sin(a2);

                Vector3 n1 = new Vector3(x1, 0, z1);
                Vector3 n2 = new Vector3(x2, 0, z2);

                list.AddRange(new float[] { x1*0.5f, -halfH, z1*0.5f, n1.X, 0, n1.Z, (float)i/segments, 0f });
                list.AddRange(new float[] { x2*0.5f, -halfH, z2*0.5f, n2.X, 0, n2.Z, (float)(i+1)/segments, 0f });
                list.AddRange(new float[] { x1*0.5f,  halfH, z1*0.5f, n1.X, 0, n1.Z, (float)i/segments, 1f });

                list.AddRange(new float[] { x2*0.5f, -halfH, z2*0.5f, n2.X, 0, n2.Z, (float)(i+1)/segments, 0f });
                list.AddRange(new float[] { x2*0.5f,  halfH, z2*0.5f, n2.X, 0, n2.Z, (float)(i+1)/segments, 1f });
                list.AddRange(new float[] { x1*0.5f,  halfH, z1*0.5f, n1.X, 0, n1.Z, (float)i/segments, 1f });

                list.AddRange(new float[] { 0, -halfH, 0, 0, -1, 0, 0.5f, 0.5f });
                list.AddRange(new float[] { x2*0.5f, -halfH, z2*0.5f, 0, -1, 0, x2, z2 });
                list.AddRange(new float[] { x1*0.5f, -halfH, z1*0.5f, 0, -1, 0, x1, z1 });

                list.AddRange(new float[] { 0, halfH, 0, 0, 1, 0, 0.5f, 0.5f });
                list.AddRange(new float[] { x1*0.5f, halfH, z1*0.5f, 0, 1, 0, x1, z1 });
                list.AddRange(new float[] { x2*0.5f, halfH, z2*0.5f, 0, 1, 0, x2, z2 });
            }
            return list.ToArray();
        }

        public static float[] CreateConeVertices(int segments = 24)
        {
            var list = new List<float>();
            float halfH = 0.5f;
            Vector3 tip = new Vector3(0, halfH, 0);

            for (int i = 0; i < segments; i++)
            {
                float a1 = (i / (float)segments) * MathF.PI * 2f;
                float a2 = ((i + 1) / (float)segments) * MathF.PI * 2f;

                float x1 = MathF.Cos(a1)*0.5f, z1 = MathF.Sin(a1)*0.5f;
                float x2 = MathF.Cos(a2)*0.5f, z2 = MathF.Sin(a2)*0.5f;

                Vector3 n1 = Vector3.Normalize(new Vector3(x1, 0.5f, z1));
                Vector3 n2 = Vector3.Normalize(new Vector3(x2, 0.5f, z2));

                list.AddRange(new float[] { x1, -halfH, z1, n1.X, n1.Y, n1.Z, (float)i/segments, 0 });
                list.AddRange(new float[] { x2, -halfH, z2, n2.X, n2.Y, n2.Z, (float)(i+1)/segments, 0 });
                list.AddRange(new float[] { tip.X, tip.Y, tip.Z, 0, 1, 0, 0.5f, 1 });

                list.AddRange(new float[] { 0, -halfH, 0, 0, -1, 0, 0.5f, 0.5f });
                list.AddRange(new float[] { x2, -halfH, z2, 0, -1, 0, x2, z2 });
                list.AddRange(new float[] { x1, -halfH, z1, 0, -1, 0, x1, z1 });
            }
            return list.ToArray();
        }

        // Uzantiya gore .obj, .glb ya da .gltf yukler.
        public static float[] LoadModelFile(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext == ".glb" || ext == ".gltf") return GltfLoader.Load(filePath);
            return LoadFromObjFile(filePath);
        }

        public static float[] LoadFromObjFile(string filePath)
        {
            var positions = new List<Vector3>();
            var uvs = new List<Vector2>();
            var normals = new List<Vector3>();
            var result = new List<float>();

            Vector3 min = new Vector3(float.MaxValue);
            Vector3 max = new Vector3(float.MinValue);

            foreach (var rawLine in File.ReadLines(filePath))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;

                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts[0] == "v" && parts.Length >= 4)
                {
                    float x = float.Parse(parts[1], CultureInfo.InvariantCulture);
                    float y = float.Parse(parts[2], CultureInfo.InvariantCulture);
                    float z = float.Parse(parts[3], CultureInfo.InvariantCulture);
                    var v = new Vector3(x, y, z);
                    positions.Add(v);
                    min = Vector3.Min(min, v);
                    max = Vector3.Max(max, v);
                }
                else if (parts[0] == "vt" && parts.Length >= 3)
                {
                    float u = float.Parse(parts[1], CultureInfo.InvariantCulture);
                    float v = float.Parse(parts[2], CultureInfo.InvariantCulture);
                    uvs.Add(new Vector2(u, v));
                }
                else if (parts[0] == "vn" && parts.Length >= 4)
                {
                    float nx = float.Parse(parts[1], CultureInfo.InvariantCulture);
                    float ny = float.Parse(parts[2], CultureInfo.InvariantCulture);
                    float nz = float.Parse(parts[3], CultureInfo.InvariantCulture);
                    normals.Add(Vector3.Normalize(new Vector3(nx, ny, nz)));
                }
            }

            if (positions.Count == 0) return CreateCubeVertices();

            Vector3 center = (min + max) * 0.5f;
            Vector3 size = max - min;
            float maxDim = Math.Max(0.001f, Math.Max(size.X, Math.Max(size.Y, size.Z)));

            for (int i = 0; i < positions.Count; i++)
                positions[i] = (positions[i] - center) / maxDim;

            foreach (var rawLine in File.ReadLines(filePath))
            {
                string line = rawLine.Trim();
                if (!line.StartsWith("f ")) continue;

                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4) continue;

                for (int i = 2; i < parts.Length - 1; i++)
                {
                    string[] triTokens = { parts[1], parts[i], parts[i + 1] };
                    Vector3[] triPos = new Vector3[3];
                    Vector2[] triUv = new Vector2[3];
                    Vector3[] triNorm = new Vector3[3];
                    bool hasFileNormal = false;

                    for (int k = 0; k < 3; k++)
                    {
                        var indices = triTokens[k].Split('/');
                        int vIdx = int.Parse(indices[0]) - 1;
                        if (vIdx < 0) vIdx += positions.Count;
                        triPos[k] = (vIdx >= 0 && vIdx < positions.Count) ? positions[vIdx] : Vector3.Zero;

                        if (indices.Length > 1 && !string.IsNullOrEmpty(indices[1]))
                        {
                            int uvIdx = int.Parse(indices[1]) - 1;
                            if (uvIdx < 0) uvIdx += uvs.Count;
                            triUv[k] = (uvIdx >= 0 && uvIdx < uvs.Count) ? uvs[uvIdx] : Vector2.Zero;
                        }
                        else
                        {
                            triUv[k] = new Vector2(triPos[k].X + 0.5f, triPos[k].Y + 0.5f);
                        }

                        if (indices.Length > 2 && !string.IsNullOrEmpty(indices[2]))
                        {
                            int nIdx = int.Parse(indices[2]) - 1;
                            if (nIdx < 0) nIdx += normals.Count;
                            if (nIdx >= 0 && nIdx < normals.Count)
                            {
                                triNorm[k] = normals[nIdx];
                                hasFileNormal = true;
                            }
                        }
                    }

                    if (!hasFileNormal)
                    {
                        Vector3 edge1 = triPos[1] - triPos[0];
                        Vector3 edge2 = triPos[2] - triPos[0];
                        Vector3 faceNormal = Vector3.Normalize(Vector3.Cross(edge1, edge2));
                        if (float.IsNaN(faceNormal.X)) faceNormal = Vector3.UnitY;
                        triNorm[0] = triNorm[1] = triNorm[2] = faceNormal;
                    }

                    for (int k = 0; k < 3; k++)
                    {
                        result.Add(triPos[k].X);
                        result.Add(triPos[k].Y);
                        result.Add(triPos[k].Z);
                        result.Add(triNorm[k].X);
                        result.Add(triNorm[k].Y);
                        result.Add(triNorm[k].Z);
                        result.Add(triUv[k].X);
                        result.Add(triUv[k].Y);
                    }
                }
            }

            return result.Count > 0 ? result.ToArray() : CreateCubeVertices();
        }
    }
}