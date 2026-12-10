using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace VRKO_3D_ENGINE.EngineCore
{
    // .glb ve .gltf dosyalarindan govde (konum, normal, uv) okur. Malzeme, doku ve animasyon okunmaz.
    public static class GltfLoader
    {
        public static float[] Load(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            byte[] glbBin = null;
            JsonDocument doc;

            if (file.Length >= 12 && file[0] == 'g' && file[1] == 'l' && file[2] == 'T' && file[3] == 'F')
            {
                string json = null;
                int pos = 12;
                while (pos + 8 <= file.Length)
                {
                    int len = BitConverter.ToInt32(file, pos);
                    uint type = BitConverter.ToUInt32(file, pos + 4);
                    pos += 8;
                    if (len < 0 || pos + len > file.Length) len = file.Length - pos;
                    if (type == 0x4E4F534A) json = Encoding.UTF8.GetString(file, pos, len);
                    else if (type == 0x004E4942)
                    {
                        glbBin = new byte[len];
                        Buffer.BlockCopy(file, pos, glbBin, 0, len);
                    }
                    pos += len;
                }
                if (json == null) throw new InvalidDataException("GLB dosyasinda model verisi yok.");
                doc = JsonDocument.Parse(json);
            }
            else
            {
                doc = JsonDocument.Parse(file);
            }

            using (doc)
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                return new Reader(doc.RootElement, dir, glbBin).Build();
            }
        }

        private sealed class Reader
        {
            private readonly JsonElement _root;
            private readonly string _dir;
            private readonly byte[] _glbBin;
            private readonly Dictionary<int, byte[]> _buffers = new Dictionary<int, byte[]>();
            private readonly List<float> _verts = new List<float>();
            private Vector3 _min = new Vector3(float.MaxValue);
            private Vector3 _max = new Vector3(float.MinValue);

            public Reader(JsonElement root, string dir, byte[] glbBin)
            {
                _root = root;
                _dir = dir;
                _glbBin = glbBin;
            }

            private bool TryArray(string name, out JsonElement array)
            {
                return _root.TryGetProperty(name, out array) && array.ValueKind == JsonValueKind.Array;
            }

            public float[] Build()
            {
                if (TryArray("extensionsRequired", out var required))
                {
                    foreach (var e in required.EnumerateArray())
                    {
                        string name = e.GetString();
                        if (name == "KHR_draco_mesh_compression" || name == "EXT_meshopt_compression")
                            throw new InvalidDataException("Model sikistirilmis (" + name + "); sikistirmasiz disa aktarin.");
                    }
                }

                var roots = new List<int>();
                bool hasNodes = TryArray("nodes", out var nodes);

                if (hasNodes && TryArray("scenes", out var scenes) && scenes.GetArrayLength() > 0)
                {
                    int sceneIndex = _root.TryGetProperty("scene", out var si) && si.ValueKind == JsonValueKind.Number ? si.GetInt32() : 0;
                    if (sceneIndex < 0 || sceneIndex >= scenes.GetArrayLength()) sceneIndex = 0;
                    if (scenes[sceneIndex].TryGetProperty("nodes", out var sceneNodes))
                        foreach (var n in sceneNodes.EnumerateArray()) roots.Add(n.GetInt32());
                }
                else if (hasNodes)
                {
                    var children = new HashSet<int>();
                    foreach (var node in nodes.EnumerateArray())
                        if (node.TryGetProperty("children", out var kids))
                            foreach (var k in kids.EnumerateArray()) children.Add(k.GetInt32());
                    for (int i = 0; i < nodes.GetArrayLength(); i++)
                        if (!children.Contains(i)) roots.Add(i);
                }

                if (roots.Count > 0)
                {
                    foreach (int r in roots) Visit(nodes, r, Matrix4x4.Identity, 0);
                }
                else if (TryArray("meshes", out var meshes))
                {
                    for (int i = 0; i < meshes.GetArrayLength(); i++) AddMesh(i, Matrix4x4.Identity);
                }

                if (_verts.Count == 0) throw new InvalidDataException("Modelde ucgen bulunamadi.");

                // OBJ yukleyicisi gibi: merkezle ve en uzun kenari 1 olacak sekilde olcekle.
                Vector3 center = (_min + _max) * 0.5f;
                Vector3 size = _max - _min;
                float maxDim = Math.Max(0.001f, Math.Max(size.X, Math.Max(size.Y, size.Z)));
                for (int i = 0; i < _verts.Count; i += 8)
                {
                    _verts[i] = (_verts[i] - center.X) / maxDim;
                    _verts[i + 1] = (_verts[i + 1] - center.Y) / maxDim;
                    _verts[i + 2] = (_verts[i + 2] - center.Z) / maxDim;
                }
                return _verts.ToArray();
            }

            private void Visit(JsonElement nodes, int index, Matrix4x4 parentWorld, int depth)
            {
                if (depth > 64 || index < 0 || index >= nodes.GetArrayLength()) return;
                var node = nodes[index];

                Matrix4x4 local = Matrix4x4.Identity;
                if (node.TryGetProperty("matrix", out var m) && m.ValueKind == JsonValueKind.Array && m.GetArrayLength() == 16)
                {
                    float[] f = new float[16];
                    for (int i = 0; i < 16; i++) f[i] = m[i].GetSingle();
                    local = new Matrix4x4(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7],
                                          f[8], f[9], f[10], f[11], f[12], f[13], f[14], f[15]);
                }
                else
                {
                    Vector3 t = Vector3.Zero, s = Vector3.One;
                    Quaternion q = Quaternion.Identity;
                    if (node.TryGetProperty("translation", out var tr) && tr.GetArrayLength() == 3)
                        t = new Vector3(tr[0].GetSingle(), tr[1].GetSingle(), tr[2].GetSingle());
                    if (node.TryGetProperty("rotation", out var ro) && ro.GetArrayLength() == 4)
                        q = new Quaternion(ro[0].GetSingle(), ro[1].GetSingle(), ro[2].GetSingle(), ro[3].GetSingle());
                    if (node.TryGetProperty("scale", out var sc) && sc.GetArrayLength() == 3)
                        s = new Vector3(sc[0].GetSingle(), sc[1].GetSingle(), sc[2].GetSingle());
                    local = Matrix4x4.CreateScale(s) * Matrix4x4.CreateFromQuaternion(q) * Matrix4x4.CreateTranslation(t);
                }

                Matrix4x4 world = local * parentWorld;
                if (node.TryGetProperty("mesh", out var mesh) && mesh.ValueKind == JsonValueKind.Number)
                    AddMesh(mesh.GetInt32(), world);
                if (node.TryGetProperty("children", out var kids))
                    foreach (var k in kids.EnumerateArray()) Visit(nodes, k.GetInt32(), world, depth + 1);
            }

            private void AddMesh(int meshIndex, Matrix4x4 world)
            {
                if (!TryArray("meshes", out var meshes) || meshIndex < 0 || meshIndex >= meshes.GetArrayLength()) return;
                if (!meshes[meshIndex].TryGetProperty("primitives", out var primitives)) return;

                foreach (var prim in primitives.EnumerateArray())
                {
                    if (prim.TryGetProperty("mode", out var mode) && mode.GetInt32() != 4) continue;   // yalnizca ucgenler
                    if (!prim.TryGetProperty("attributes", out var attrs) || !attrs.TryGetProperty("POSITION", out var posAcc)) continue;

                    float[] pos = ReadFloats(posAcc.GetInt32(), out int posComps);
                    if (posComps != 3) continue;
                    float[] nor = null, uv = null;
                    int norComps = 0, uvComps = 0;
                    if (attrs.TryGetProperty("NORMAL", out var norAcc)) nor = ReadFloats(norAcc.GetInt32(), out norComps);
                    if (attrs.TryGetProperty("TEXCOORD_0", out var uvAcc)) uv = ReadFloats(uvAcc.GetInt32(), out uvComps);
                    if (norComps != 3) nor = null;
                    if (uvComps != 2) uv = null;

                    int vertexCount = pos.Length / 3;
                    float[] indexValues = null;
                    if (prim.TryGetProperty("indices", out var idxAcc) && idxAcc.ValueKind == JsonValueKind.Number)
                        indexValues = ReadFloats(idxAcc.GetInt32(), out _);
                    int indexCount = indexValues != null ? indexValues.Length : vertexCount;

                    for (int i = 0; i + 2 < indexCount; i += 3)
                    {
                        int[] vi = new int[3];
                        bool valid = true;
                        for (int k = 0; k < 3; k++)
                        {
                            vi[k] = indexValues != null ? (int)indexValues[i + k] : i + k;
                            if (vi[k] < 0 || vi[k] >= vertexCount) valid = false;
                        }
                        if (!valid) continue;

                        Vector3[] p = new Vector3[3];
                        for (int k = 0; k < 3; k++)
                            p[k] = Vector3.Transform(new Vector3(pos[vi[k] * 3], pos[vi[k] * 3 + 1], pos[vi[k] * 3 + 2]), world);

                        Vector3 face = Vector3.Normalize(Vector3.Cross(p[1] - p[0], p[2] - p[0]));
                        if (float.IsNaN(face.X)) face = Vector3.UnitY;

                        for (int k = 0; k < 3; k++)
                        {
                            Vector3 n = face;
                            if (nor != null)
                            {
                                Vector3 fromFile = Vector3.Normalize(Vector3.TransformNormal(
                                    new Vector3(nor[vi[k] * 3], nor[vi[k] * 3 + 1], nor[vi[k] * 3 + 2]), world));
                                if (!float.IsNaN(fromFile.X)) n = fromFile;
                            }

                            float u = 0f, v = 0f;
                            if (uv != null)
                            {
                                u = uv[vi[k] * 2];
                                v = 1f - uv[vi[k] * 2 + 1];   // glTF uv'si ustten baslar
                            }
                            else
                            {
                                u = p[k].X; v = p[k].Y;
                            }

                            _verts.Add(p[k].X); _verts.Add(p[k].Y); _verts.Add(p[k].Z);
                            _verts.Add(n.X); _verts.Add(n.Y); _verts.Add(n.Z);
                            _verts.Add(u); _verts.Add(v);
                            _min = Vector3.Min(_min, p[k]);
                            _max = Vector3.Max(_max, p[k]);
                        }
                    }
                }
            }

            private float[] ReadFloats(int accessorIndex, out int components)
            {
                if (!TryArray("accessors", out var accessors) || accessorIndex < 0 || accessorIndex >= accessors.GetArrayLength())
                    throw new InvalidDataException("Gecersiz accessor: " + accessorIndex);

                var acc = accessors[accessorIndex];
                int count = acc.GetProperty("count").GetInt32();
                components = acc.GetProperty("type").GetString() switch
                {
                    "SCALAR" => 1,
                    "VEC2" => 2,
                    "VEC3" => 3,
                    "VEC4" => 4,
                    _ => throw new InvalidDataException("Desteklenmeyen veri tipi: " + acc.GetProperty("type").GetString())
                };

                int componentType = acc.GetProperty("componentType").GetInt32();
                int componentSize = (componentType == 5120 || componentType == 5121) ? 1
                                  : (componentType == 5122 || componentType == 5123) ? 2 : 4;
                bool normalized = acc.TryGetProperty("normalized", out var nm) && nm.ValueKind == JsonValueKind.True;

                float[] result = new float[count * components];
                if (!acc.TryGetProperty("bufferView", out var bvIndex)) return result;   // sifirlarla dolu

                var view = _root.GetProperty("bufferViews")[bvIndex.GetInt32()];
                byte[] data = GetBuffer(view.GetProperty("buffer").GetInt32());
                int viewOffset = view.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0;
                int accOffset = acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
                int stride = view.TryGetProperty("byteStride", out var bs) ? bs.GetInt32() : 0;
                if (stride <= 0) stride = components * componentSize;

                for (int i = 0; i < count; i++)
                {
                    for (int c = 0; c < components; c++)
                    {
                        int at = viewOffset + accOffset + i * stride + c * componentSize;
                        if (at < 0 || at + componentSize > data.Length) throw new InvalidDataException("Model verisi eksik ya da bozuk.");
                        result[i * components + c] = ReadComponent(data, at, componentType, normalized);
                    }
                }
                return result;
            }

            private static float ReadComponent(byte[] d, int at, int type, bool normalized)
            {
                switch (type)
                {
                    case 5120: { float v = (sbyte)d[at]; return normalized ? Math.Max(v / 127f, -1f) : v; }
                    case 5121: { float v = d[at]; return normalized ? v / 255f : v; }
                    case 5122: { float v = BitConverter.ToInt16(d, at); return normalized ? Math.Max(v / 32767f, -1f) : v; }
                    case 5123: { float v = BitConverter.ToUInt16(d, at); return normalized ? v / 65535f : v; }
                    case 5125: return BitConverter.ToUInt32(d, at);
                    case 5126: return BitConverter.ToSingle(d, at);
                    default: throw new InvalidDataException("Bilinmeyen veri tipi: " + type);
                }
            }

            private byte[] GetBuffer(int index)
            {
                if (_buffers.TryGetValue(index, out byte[] cached)) return cached;
                if (!TryArray("buffers", out var buffers) || index < 0 || index >= buffers.GetArrayLength())
                    throw new InvalidDataException("Gecersiz buffer: " + index);

                var buffer = buffers[index];
                byte[] data;
                if (buffer.TryGetProperty("uri", out var uriElement) && uriElement.ValueKind == JsonValueKind.String)
                {
                    string uri = uriElement.GetString();
                    if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                    {
                        int comma = uri.IndexOf(',');
                        data = Convert.FromBase64String(uri.Substring(comma + 1));
                    }
                    else
                    {
                        string relative = Uri.UnescapeDataString(uri);
                        string full = Path.GetFullPath(Path.Combine(_dir, relative));
                        if (!File.Exists(full)) throw new FileNotFoundException("Model dosyasi eksik: " + relative);
                        data = File.ReadAllBytes(full);
                    }
                }
                else if (_glbBin != null) data = _glbBin;
                else throw new InvalidDataException("Model verisi bulunamadi.");

                _buffers[index] = data;
                return data;
            }
        }
    }
}
