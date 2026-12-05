using System;
using System.Collections.Generic;
using System.Numerics;

namespace VRKO_3D_ENGINE.EngineCore
{
    public enum WorldBoundaryMode
    {
        InfiniteGround,
        BoundedArena,
        InfiniteVoid
    }

    public class PhysicsEngine
    {
        public Vector3 Gravity { get; set; } = new Vector3(0f, -9.81f, 0f);
        public WorldBoundaryMode BoundaryMode { get; set; } = WorldBoundaryMode.InfiniteGround;

        public float GroundY { get; set; } = -2.0f;
        public float ArenaHalfSizeX { get; set; } = 10.0f;
        public float ArenaHalfSizeZ { get; set; } = 10.0f;
        public float ArenaCeilingY { get; set; } = 15.0f;

        public void Step(List<SceneObject> objects, float deltaTime, SceneObject draggedObject = null)
        {
            float dt = Math.Min(deltaTime, 0.05f);

            for (int i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];
                if (obj.IsStatic || obj == draggedObject) continue;

                if (obj.UseGravity)
                {
                    obj.Velocity += Gravity * dt;
                }

                obj.Velocity *= Math.Max(0f, 1.0f - obj.LinearDrag * dt);
                obj.Position += obj.Velocity * dt;

                if (BoundaryMode == WorldBoundaryMode.InfiniteGround || BoundaryMode == WorldBoundaryMode.BoundedArena)
                {
                    float halfHeight = obj.Scale.Y * 0.5f;
                    if (obj.Position.Y - halfHeight <= GroundY)
                    {
                        obj.Position = new Vector3(obj.Position.X, GroundY + halfHeight, obj.Position.Z);

                        float vy = obj.Velocity.Y;
                        if (vy < -0.4f)
                            vy = -vy * obj.Restitution;
                        else
                            vy = 0f;

                        float vx = obj.Velocity.X * (1.0f - (1.0f - obj.Friction) * 5.0f * dt);
                        float vz = obj.Velocity.Z * (1.0f - (1.0f - obj.Friction) * 5.0f * dt);

                        if (Math.Abs(vx) < 0.02f) vx = 0f;
                        if (Math.Abs(vz) < 0.02f) vz = 0f;

                        obj.Velocity = new Vector3(vx, vy, vz);
                    }
                }

                if (BoundaryMode == WorldBoundaryMode.BoundedArena)
                {
                    Vector3 half = obj.Scale * 0.5f;
                    Vector3 pos = obj.Position;
                    Vector3 vel = obj.Velocity;

                    if (pos.X + half.X > ArenaHalfSizeX)
                    {
                        pos.X = ArenaHalfSizeX - half.X;
                        vel.X = -Math.Abs(vel.X) * obj.Restitution;
                    }
                    else if (pos.X - half.X < -ArenaHalfSizeX)
                    {
                        pos.X = -ArenaHalfSizeX + half.X;
                        vel.X = Math.Abs(vel.X) * obj.Restitution;
                    }

                    if (pos.Z + half.Z > ArenaHalfSizeZ)
                    {
                        pos.Z = ArenaHalfSizeZ - half.Z;
                        vel.Z = -Math.Abs(vel.Z) * obj.Restitution;
                    }
                    else if (pos.Z - half.Z < -ArenaHalfSizeZ)
                    {
                        pos.Z = -ArenaHalfSizeZ + half.Z;
                        vel.Z = Math.Abs(vel.Z) * obj.Restitution;
                    }

                    if (pos.Y + half.Y > ArenaCeilingY)
                    {
                        pos.Y = ArenaCeilingY - half.Y;
                        vel.Y = -Math.Abs(vel.Y) * obj.Restitution;
                    }

                    obj.Position = pos;
                    obj.Velocity = vel;
                }
            }

            for (int i = 0; i < objects.Count; i++)
            {
                for (int j = i + 1; j < objects.Count; j++)
                {
                    ResolveAABBCollision(objects[i], objects[j], draggedObject);
                }
            }
        }

        private void ResolveAABBCollision(SceneObject a, SceneObject b, SceneObject draggedObject)
        {
            if ((a.IsStatic || a == draggedObject) && (b.IsStatic || b == draggedObject)) return;

            Vector3 halfA = a.Scale * 0.5f;
            Vector3 halfB = b.Scale * 0.5f;

            Vector3 delta = b.Position - a.Position;
            float overlapX = (halfA.X + halfB.X) - Math.Abs(delta.X);
            float overlapY = (halfA.Y + halfB.Y) - Math.Abs(delta.Y);
            float overlapZ = (halfA.Z + halfB.Z) - Math.Abs(delta.Z);

            if (overlapX > 0 && overlapY > 0 && overlapZ > 0)
            {
                Vector3 normal;
                float penetration;

                if (overlapX < overlapY && overlapX < overlapZ)
                {
                    penetration = overlapX;
                    normal = new Vector3(delta.X < 0 ? -1f : 1f, 0f, 0f);
                }
                else if (overlapY < overlapZ)
                {
                    penetration = overlapY;
                    normal = new Vector3(0f, delta.Y < 0 ? -1f : 1f, 0f);
                }
                else
                {
                    penetration = overlapZ;
                    normal = new Vector3(0f, 0f, delta.Z < 0 ? -1f : 1f);
                }

                bool aFixed = a.IsStatic || a == draggedObject;
                bool bFixed = b.IsStatic || b == draggedObject;

                float invMassA = aFixed ? 0f : 1f / Math.Max(0.01f, a.Mass);
                float invMassB = bFixed ? 0f : 1f / Math.Max(0.01f, b.Mass);
                float totalInvMass = invMassA + invMassB;
                if (totalInvMass <= 0f) return;

                Vector3 correction = normal * (penetration / totalInvMass);
                if (!aFixed) a.Position -= correction * invMassA;
                if (!bFixed) b.Position += correction * invMassB;

                Vector3 relVel = b.Velocity - a.Velocity;
                float velAlongNormal = Vector3.Dot(relVel, normal);
                if (velAlongNormal > 0) return;

                float e = Math.Min(a.Restitution, b.Restitution);
                float jImpulse = -(1f + e) * velAlongNormal / totalInvMass;

                Vector3 impulse = jImpulse * normal;
                if (!aFixed) a.Velocity -= impulse * invMassA;
                if (!bFixed) b.Velocity += impulse * invMassB;
            }
        }
    }
}