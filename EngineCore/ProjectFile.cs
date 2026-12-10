using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;

namespace VRKO_3D_ENGINE.EngineCore
{
    public class ObjectData
    {
        public string Id { get; set; }
        public string ParentId { get; set; }
        public string Name { get; set; }
        public string Shape { get; set; }
        public string Model { get; set; }
        public string Texture { get; set; }
        public string Sound { get; set; }
        public float SoundVolume { get; set; } = 1f;
        public bool SoundLoop { get; set; }
        public bool SoundAutoPlay { get; set; }
        public float TextureTiling { get; set; } = 1f;
        public float[] Position { get; set; }
        public float[] Rotation { get; set; }
        public float[] Scale { get; set; }
        public float[] Color { get; set; }
        public float[] Velocity { get; set; }
        public bool UseGravity { get; set; }
        public bool IsStatic { get; set; }
        public bool IsTrigger { get; set; }
        public float Mass { get; set; } = 1f;
        public float Restitution { get; set; } = 0.55f;
        public float Friction { get; set; } = 0.85f;
        public float LinearDrag { get; set; } = 0.02f;
        public string PythonScript { get; set; }
    }

    public class CameraData
    {
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public float Distance { get; set; }
        public float[] Target { get; set; }
    }

    public class SceneSettings
    {
        public float Fov { get; set; } = 60f;
        public float[] LightPosition { get; set; }
        public float[] LightColor { get; set; }
        public float[] Background { get; set; }
        public bool Shadows { get; set; } = true;
        public float ShadowSoftness { get; set; } = 1f;
    }

    public class ProjectData
    {
        public int FormatVersion { get; set; } = 1;
        public string WorldMode { get; set; }
        public CameraData Camera { get; set; }
        public SceneSettings Settings { get; set; }
        public List<ObjectData> Objects { get; set; } = new();
    }

    public static class ProjectFile
    {
        public const string FileName = "project.vrko";
        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

        private static float[] A(Vector3 v) => new[] { Finite(v.X), Finite(v.Y), Finite(v.Z) };
        private static float Finite(float f) => float.IsFinite(f) ? f : 0f;
        private static Vector3 V(float[] a, Vector3 fallback) =>
            a != null && a.Length == 3 ? new Vector3(a[0], a[1], a[2]) : fallback;

        // Sahnenin kaydedilmemis degisiklik kontrolunde kullanilan metin hali (kamera haric).
        public static string Snapshot(EmbeddedUnityViewport viewport) =>
            JsonSerializer.Serialize(Capture(viewport, null, false), Options);

        public static void Save(string folder, EmbeddedUnityViewport viewport)
        {
            folder = Path.GetFullPath(folder);
            Directory.CreateDirectory(folder);

            // Dis dosyalari proje icine kopyala; proje baska bilgisayara tasinabilsin.
            foreach (var obj in viewport.SceneObjects)
            {
                obj.TexturePath = Import(folder, obj.TexturePath);
                obj.CustomObjPath = Import(folder, obj.CustomObjPath);
                obj.SoundPath = Import(folder, obj.SoundPath);
            }

            string json = JsonSerializer.Serialize(Capture(viewport, folder, true), Options);
            string target = Path.Combine(folder, FileName);
            string temp = target + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, target, true);
        }

        // Dosyayi tamamen okuyup dogrular; hata olursa mevcut sahneye dokunulmaz.
        public static (ProjectData data, List<SceneObject> objects, List<string> missing) Load(string folder)
        {
            folder = Path.GetFullPath(folder);
            string json = File.ReadAllText(Path.Combine(folder, FileName));
            if (!json.TrimStart().StartsWith("{"))
                throw new InvalidDataException("Bu dosyada kayitli sahne yok (eski surum proje dosyasi).");

            var data = JsonSerializer.Deserialize<ProjectData>(json, Options);
            if (data?.Objects == null) throw new InvalidDataException("Proje dosyasi okunamadi.");
            if (data.FormatVersion > 1) throw new InvalidDataException("Proje daha yeni bir surumle kaydedilmis.");

            var missing = new List<string>();
            var objects = data.Objects.Select(d =>
            {
                string texture = Resolve(folder, d.Texture, missing);
                return new SceneObject
                {
                    Id = string.IsNullOrEmpty(d.Id) ? Guid.NewGuid().ToString("N") : d.Id,
                    ParentId = d.ParentId,
                    Name = d.Name ?? "Nesne",
                    Shape = Enum.TryParse(d.Shape, out ShapeType shape) ? shape : ShapeType.Cube,
                    CustomObjPath = Resolve(folder, d.Model, missing),
                    TexturePath = texture,
                    SoundPath = Resolve(folder, d.Sound, missing),
                    SoundVolume = d.SoundVolume,
                    SoundLoop = d.SoundLoop,
                    SoundAutoPlay = d.SoundAutoPlay,
                    TextureNeedsUpload = texture != null,
                    TextureTiling = d.TextureTiling,
                    Position = V(d.Position, Vector3.Zero),
                    Rotation = V(d.Rotation, Vector3.Zero),
                    Scale = V(d.Scale, Vector3.One),
                    Color = V(d.Color, Vector3.One),
                    Velocity = V(d.Velocity, Vector3.Zero),
                    UseGravity = d.UseGravity,
                    IsStatic = d.IsStatic,
                    IsTrigger = d.IsTrigger,
                    Mass = d.Mass,
                    Restitution = d.Restitution,
                    Friction = d.Friction,
                    LinearDrag = d.LinearDrag,
                    PythonScript = d.PythonScript ?? ""
                };
            }).ToList();

            // Gecersiz ust nesne baglantilarini temizle.
            var ids = new HashSet<string>(objects.Select(o => o.Id));
            foreach (var o in objects)
                if (o.ParentId != null && (o.ParentId == o.Id || !ids.Contains(o.ParentId))) o.ParentId = null;

            return (data, objects, missing);
        }

        public static void ApplyEnvironment(SceneSettings settings, EmbeddedUnityViewport viewport)
        {
            viewport.ResetEnvironment();
            if (settings == null) return;
            if (settings.Fov >= 10f && settings.Fov <= 150f) viewport.CameraFov = settings.Fov;
            viewport.LightPosition = V(settings.LightPosition, viewport.LightPosition);
            viewport.LightColor = V(settings.LightColor, viewport.LightColor);
            viewport.BackgroundColor = V(settings.Background, viewport.BackgroundColor);
            viewport.ShadowsEnabled = settings.Shadows;
            if (settings.ShadowSoftness >= 0.1f && settings.ShadowSoftness <= 10f) viewport.ShadowSoftness = settings.ShadowSoftness;
        }

        private static ProjectData Capture(EmbeddedUnityViewport viewport, string folder, bool camera) => new()
        {
            WorldMode = viewport.Physics.BoundaryMode.ToString(),
            Settings = new SceneSettings
            {
                Fov = viewport.CameraFov,
                LightPosition = A(viewport.LightPosition),
                LightColor = A(viewport.LightColor),
                Background = A(viewport.BackgroundColor),
                Shadows = viewport.ShadowsEnabled,
                ShadowSoftness = viewport.ShadowSoftness
            },
            Camera = camera ? new CameraData
            {
                Yaw = viewport.CameraYaw,
                Pitch = viewport.CameraPitch,
                Distance = viewport.CameraDistance,
                Target = A(viewport.CameraTarget)
            } : null,
            Objects = viewport.SceneObjects.Select(o => new ObjectData
            {
                Id = o.Id,
                ParentId = o.ParentId,
                Name = o.Name,
                Shape = o.Shape.ToString(),
                Model = Relative(folder, o.CustomObjPath),
                Texture = Relative(folder, o.TexturePath),
                Sound = Relative(folder, o.SoundPath),
                SoundVolume = o.SoundVolume,
                SoundLoop = o.SoundLoop,
                SoundAutoPlay = o.SoundAutoPlay,
                TextureTiling = o.TextureTiling,
                Position = A(o.Position),
                Rotation = A(o.Rotation),
                Scale = A(o.Scale),
                Color = A(o.Color),
                Velocity = A(o.Velocity),
                UseGravity = o.UseGravity,
                IsStatic = o.IsStatic,
                IsTrigger = o.IsTrigger,
                Mass = o.Mass,
                Restitution = o.Restitution,
                Friction = o.Friction,
                LinearDrag = o.LinearDrag,
                PythonScript = o.PythonScript
            }).ToList()
        };

        private static string Relative(string folder, string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (folder == null) return path;
            return Path.GetRelativePath(folder, path).Replace('\\', '/');
        }

        private static string Resolve(string folder, string stored, List<string> missing)
        {
            if (string.IsNullOrEmpty(stored)) return null;
            string full = Path.GetFullPath(Path.Combine(folder, stored));
            if (!File.Exists(full)) missing.Add(stored);
            return full;
        }

        private static string Import(string folder, string source)
        {
            if (string.IsNullOrEmpty(source) || !File.Exists(source)) return source;

            string assets = Path.Combine(folder, "assets");
            string full = Path.GetFullPath(source);
            if (full.StartsWith(assets + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return full;

            Directory.CreateDirectory(assets);
            string name = Path.GetFileNameWithoutExtension(full);
            string ext = Path.GetExtension(full);
            string target = Path.Combine(assets, name + ext);
            for (int i = 2; File.Exists(target); i++)
            {
                if (File.ReadAllBytes(target).AsSpan().SequenceEqual(File.ReadAllBytes(full))) return target;
                target = Path.Combine(assets, $"{name}_{i}{ext}");
            }
            File.Copy(full, target);
            if (ext.Equals(".gltf", StringComparison.OrdinalIgnoreCase)) CopyGltfDependencies(full, assets);
            return target;
        }

        // .gltf dosyasi ayri .bin ve gorsel dosyalari kullanir; bunlar da projeye kopyalanir.
        private static void CopyGltfDependencies(string gltfPath, string assets)
        {
            try
            {
                string sourceDir = Path.GetDirectoryName(gltfPath);
                using var doc = JsonDocument.Parse(File.ReadAllBytes(gltfPath));
                foreach (string section in new[] { "buffers", "images" })
                {
                    if (!doc.RootElement.TryGetProperty(section, out var items) || items.ValueKind != JsonValueKind.Array) continue;
                    foreach (var item in items.EnumerateArray())
                    {
                        if (!item.TryGetProperty("uri", out var uriElement) || uriElement.ValueKind != JsonValueKind.String) continue;
                        string uri = uriElement.GetString();
                        if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;

                        string relative = Uri.UnescapeDataString(uri);
                        string source = Path.GetFullPath(Path.Combine(sourceDir, relative));
                        string destination = Path.GetFullPath(Path.Combine(assets, relative));
                        if (!destination.StartsWith(assets + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
                        if (!File.Exists(source) || File.Exists(destination)) continue;

                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        File.Copy(source, destination);
                    }
                }
            }
            catch { }
        }
    }
}
