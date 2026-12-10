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

        // Bu adimda yeni baslayan temaslar (on_collision icin).
        public List<(SceneObject A, SceneObject B)> Entered { get; } = new();
        private HashSet<(SceneObject, SceneObject)> _contacts = new();
        public void ResetContacts() { _contacts = new(); Entered.Clear(); }

        private static bool Touching(SceneObject a, SceneObject b)
        {
            Vector3 d = b.Position - a.Position;
            Vector3 h = (a.Scale + b.Scale) * 0.5f + new Vector3(0.03f);
            return Math.Abs(d.X) < h.X && Math.Abs(d.Y) < h.Y && Math.Abs(d.Z) < h.Z;
        }

        public void Step(List<SceneObject> objects, float deltaTime, SceneObject draggedObject = null)
        {
            Entered.Clear();
            var now = new HashSet<(SceneObject, SceneObject)>();
            float dt = Math.Min(deltaTime, 0.05f);

            for (int i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];
                if (obj.IsStatic || obj == draggedObject || obj.ParentId != null) continue;

                if (obj.UseGravity)
                {
                    obj.Velocity += Gravity * dt;
                }

                obj.Velocity *= Math.Max(0f, 1.0f - obj.LinearDrag * dt);
                obj.Position += obj.Velocity * dt;

                if (BoundaryMode == WorldBoundaryMode.InfiniteGround || BoundaryMode == WorldBoundaryMode.BoundedArena)
                {
                    float halfHeight = WorldHalfExtents(obj).Y;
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
                    Vector3 half = WorldHalfExtents(obj);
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
                    var a = objects[i]; var b = objects[j];
                    if (a.IsTrigger || b.IsTrigger)
                    {
                        if (Touching(a, b)) now.Add((a, b));
                        continue;
                    }
                    ResolveAABBCollision(a, b, draggedObject);
                    bool aFix = a.IsStatic || a.ParentId != null, bFix = b.IsStatic || b.ParentId != null;
                    if (!(aFix && bFix) && Touching(a, b)) now.Add((a, b));
                }
            }

            foreach (var pair in now)
                if (!_contacts.Contains(pair)) Entered.Add(pair);
            _contacts = now;
        }

        private static bool IsZeroAngle(float degrees)
        {
            float r = Math.Abs(degrees % 360f);
            return r < 0.01f || r > 359.99f;
        }

        private static bool IsAligned(SceneObject o)
        {
            return IsZeroAngle(o.Rotation.X) && IsZeroAngle(o.Rotation.Y) && IsZeroAngle(o.Rotation.Z);
        }

        private static (Vector3, Vector3, Vector3) Axes(SceneObject o)
        {
            Matrix4x4 r = o.GetRotationMatrix();
            return (Vector3.TransformNormal(Vector3.UnitX, r),
                    Vector3.TransformNormal(Vector3.UnitY, r),
                    Vector3.TransformNormal(Vector3.UnitZ, r));
        }

        // Donmus kutuyu saran eksen hizali kutunun yari boyutlari.
        public static Vector3 WorldHalfExtents(SceneObject o)
        {
            Vector3 half = o.Scale * 0.5f;
            if (IsAligned(o)) return half;

            var (ax, ay, az) = Axes(o);
            return Vector3.Abs(ax) * half.X + Vector3.Abs(ay) * half.Y + Vector3.Abs(az) * half.Z;
        }

        // Iki donmus kutu icin ayirici eksen testi (SAT). Normal a'dan b'ye bakar.
        private static bool TryObbOverlap(SceneObject a, SceneObject b, out Vector3 normal, out float penetration)
        {
            normal = Vector3.UnitY;
            penetration = 0f;

            var (a0, a1, a2) = Axes(a);
            var (b0, b1, b2) = Axes(b);
            Vector3 ha = a.Scale * 0.5f;
            Vector3 hb = b.Scale * 0.5f;
            Vector3 d = b.Position - a.Position;

            Vector3 bestNormal = Vector3.UnitY;
            float bestPen = float.MaxValue;
            float bestScore = float.MaxValue;

            bool Test(Vector3 axis, float weight)
            {
                float len = axis.Length();
                if (len < 1e-4f) return true;
                axis /= len;

                float ra = Math.Abs(Vector3.Dot(a0, axis)) * ha.X + Math.Abs(Vector3.Dot(a1, axis)) * ha.Y + Math.Abs(Vector3.Dot(a2, axis)) * ha.Z;
                float rb = Math.Abs(Vector3.Dot(b0, axis)) * hb.X + Math.Abs(Vector3.Dot(b1, axis)) * hb.Y + Math.Abs(Vector3.Dot(b2, axis)) * hb.Z;
                float dist = Vector3.Dot(d, axis);
                float pen = ra + rb - Math.Abs(dist);
                if (pen <= 0f) return false;

                float score = pen * weight;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestPen = pen;
                    bestNormal = dist < 0f ? -axis : axis;
                }
                return true;
            }

            Vector3[] axesA = { a0, a1, a2 };
            Vector3[] axesB = { b0, b1, b2 };

            foreach (var faceA in axesA) if (!Test(faceA, 1f)) return false;
            foreach (var faceB in axesB) if (!Test(faceB, 1f)) return false;
            // Kenar-kenar eksenleri biraz geri planda tutulur; titreme azalir.
            foreach (var edgeA in axesA)
                foreach (var edgeB in axesB)
                    if (!Test(Vector3.Cross(edgeA, edgeB), 1.1f)) return false;

            if (bestPen == float.MaxValue) return false;
            normal = bestNormal;
            penetration = bestPen;
            return true;
        }

        private void ResolveAABBCollision(SceneObject a, SceneObject b, SceneObject draggedObject)
        {
            bool aFixed = a.IsStatic || a == draggedObject || a.ParentId != null;
            bool bFixed = b.IsStatic || b == draggedObject || b.ParentId != null;
            if (aFixed && bFixed) return;

            Vector3 normal;
            float penetration;

            if (IsAligned(a) && IsAligned(b))
            {
                Vector3 halfA = a.Scale * 0.5f;
                Vector3 halfB = b.Scale * 0.5f;

                Vector3 delta = b.Position - a.Position;
                float overlapX = (halfA.X + halfB.X) - Math.Abs(delta.X);
                float overlapY = (halfA.Y + halfB.Y) - Math.Abs(delta.Y);
                float overlapZ = (halfA.Z + halfB.Z) - Math.Abs(delta.Z);

                if (!(overlapX > 0 && overlapY > 0 && overlapZ > 0)) return;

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
            }
            else if (!TryObbOverlap(a, b, out normal, out penetration))
            {
                return;
            }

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
