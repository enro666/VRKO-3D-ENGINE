using System;
using System.Numerics;

namespace VRKO_3D_ENGINE.EngineCore
{
    public enum ShapeType
    {
        Cube,
        Pyramid,
        Sphere,
        Cylinder,
        Cone,
        CustomObjModel,
        ImageCard2_5D
    }

    public enum GizmoToolMode
    {
        AllInOne,
        Move,
        Rotate,
        Scale
    }

    public enum GizmoAxisId
    {
        None = 0,
        MoveRight,
        MoveLeft,
        MoveUp,
        MoveDown,
        MoveFront,
        MoveBack,
        MoveFrontRight,
        MoveFrontLeft,
        MoveBackRight,
        MoveBackLeft,
        RotateX,
        RotateY,
        RotateZ,
        ScaleX,
        ScaleY,
        ScaleZ,
        ScaleUniform
    }

    public class SceneObject
    {
        public string Name { get; set; }

        // Hiyerarsi: ParentId bos degilse bu nesne ustundeki nesneyi izler.
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string ParentId { get; set; } = null;
        public Vector3 LastParentPosition { get; set; }
        public Vector3 LastParentRotation { get; set; }
        public Vector3 LastParentScale { get; set; } = Vector3.One;
        public ShapeType Shape { get; set; } = ShapeType.Cube;
        public string CustomObjPath { get; set; } = null;

        public string TexturePath { get; set; } = null;
        public uint TextureId { get; set; } = 0;
        public bool TextureNeedsUpload { get; set; } = false;
        public float TextureTiling { get; set; } = 1.0f;

        public Vector3 Position { get; set; } = Vector3.Zero;
        public Vector3 Rotation { get; set; } = Vector3.Zero;
        public Vector3 Scale { get; set; } = Vector3.One;
        public Vector3 Color { get; set; } = new Vector3(1.0f, 1.0f, 1.0f);

        public bool UseGravity { get; set; } = false;
        public bool IsStatic { get; set; } = false;
        public bool IsTrigger { get; set; } = false;
        public Vector3 Velocity { get; set; } = Vector3.Zero;
        public float Mass { get; set; } = 1.0f;
        public float Restitution { get; set; } = 0.55f;
        public float Friction { get; set; } = 0.85f;
        public float LinearDrag { get; set; } = 0.02f;

        public string SoundPath { get; set; } = null;
        public float SoundVolume { get; set; } = 1.0f;
        public bool SoundLoop { get; set; } = false;
        public bool SoundAutoPlay { get; set; } = false;

        public void AddForce(Vector3 force)
        {
            if (IsStatic || Mass <= 0f) return;
            Velocity += force / Mass;
        }

        public string PythonScript { get; set; } = @"# VRKO 3D Engine - Python Scripting
import System.Numerics

def on_update(obj, dt):
    # Ornek: Nesneyi kendi ekseninde dondur
    # obj.Rotation = System.Numerics.Vector3(obj.Rotation.X, obj.Rotation.Y + 45.0 * dt, obj.Rotation.Z)
    pass
";

        // Geri alma, Play/Stop ve cogaltma icin. Tum alanlar deger tipi ya da string.
        public SceneObject Clone() => (SceneObject)MemberwiseClone();

        public void CopyFrom(SceneObject s)
        {
            Id = s.Id; ParentId = s.ParentId;
            LastParentPosition = s.LastParentPosition; LastParentRotation = s.LastParentRotation; LastParentScale = s.LastParentScale;
            Name = s.Name; Shape = s.Shape; CustomObjPath = s.CustomObjPath;
            TexturePath = s.TexturePath; TextureId = s.TextureId;
            TextureNeedsUpload = s.TextureNeedsUpload; TextureTiling = s.TextureTiling;
            Position = s.Position; Rotation = s.Rotation; Scale = s.Scale; Color = s.Color;
            UseGravity = s.UseGravity; IsStatic = s.IsStatic; IsTrigger = s.IsTrigger; Velocity = s.Velocity;
            Mass = s.Mass; Restitution = s.Restitution; Friction = s.Friction; LinearDrag = s.LinearDrag;
            PythonScript = s.PythonScript;
            SoundPath = s.SoundPath; SoundVolume = s.SoundVolume; SoundLoop = s.SoundLoop; SoundAutoPlay = s.SoundAutoPlay;
        }

        // Donusu cogu yerde ayni sirayla (X, Y, Z) uygulariz; cizim, secim ve fizik ayni matrisi kullanir.
        public Matrix4x4 GetRotationMatrix()
        {
            return Matrix4x4.CreateRotationX(Rotation.X * (MathF.PI / 180f)) *
                   Matrix4x4.CreateRotationY(Rotation.Y * (MathF.PI / 180f)) *
                   Matrix4x4.CreateRotationZ(Rotation.Z * (MathF.PI / 180f));
        }

        public Matrix4x4 GetModelMatrix()
        {
            var scaleMat = Matrix4x4.CreateScale(Scale);
            var rotX = Matrix4x4.CreateRotationX(Rotation.X * (MathF.PI / 180f));
            var rotY = Matrix4x4.CreateRotationY(Rotation.Y * (MathF.PI / 180f));
            var rotZ = Matrix4x4.CreateRotationZ(Rotation.Z * (MathF.PI / 180f));
            var transMat = Matrix4x4.CreateTranslation(Position);

            return scaleMat * rotX * rotY * rotZ * transMat;
        }
    }
}