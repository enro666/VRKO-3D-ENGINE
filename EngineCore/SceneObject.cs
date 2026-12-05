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
        public Vector3 Velocity { get; set; } = Vector3.Zero;
        public float Mass { get; set; } = 1.0f;
        public float Restitution { get; set; } = 0.55f;
        public float Friction { get; set; } = 0.85f;
        public float LinearDrag { get; set; } = 0.02f;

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