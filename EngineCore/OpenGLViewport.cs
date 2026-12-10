using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Silk.NET.Input;
using StbImageSharp;

namespace VRKO_3D_ENGINE.EngineCore
{
    public class GizmoHandleDef
    {
        public GizmoAxisId Id;
        public string Label;
        public Vector3 Direction;
        public Vector3 Color;
        public MeshData Mesh;
        public float TipDistance;
    }

    public class EmbeddedUnityViewport
    {
        private GL _gl;
        private Shader _shader;
        private Shader _depthShader;
        private uint _shadowFbo, _shadowTex;
        private bool _shadowsReady;
        private const uint ShadowSize = 2048;
        private Matrix4x4 _lightSpace = Matrix4x4.Identity;
        private MeshData _cubeMesh;
        private MeshData _pyramidMesh;
        private MeshData _sphereMesh;
        private MeshData _cylinderMesh;
        private MeshData _coneMesh;
        private MeshData _gridMesh;
        private readonly Dictionary<string, MeshData> _customMeshes = new Dictionary<string, MeshData>();
        private readonly List<GizmoHandleDef> _gizmoHandles = new List<GizmoHandleDef>();

        public List<SceneObject> SceneObjects { get; } = new List<SceneObject>();
        public PhysicsEngine Physics { get; } = new PhysicsEngine();
        public PythonScriptingEngine PythonEngine { get; } = new PythonScriptingEngine();

        public SceneObject SelectedObject { get; set; }
        public GizmoToolMode ActiveTool { get; set; } = GizmoToolMode.AllInOne;
        public GizmoAxisId HoveredAxis { get; private set; } = GizmoAxisId.None;
        public GizmoAxisId ActiveDragAxis { get; private set; } = GizmoAxisId.None;

        public bool IsPlaying { get; set; } = false;
        public bool Paused { get; set; } = false;
        public float TimeScale { get; set; } = 1f;
        public bool SnapEnabled { get; set; } = false;
        public float SnapMove { get; set; } = 0.5f;
        public float SnapAngle { get; set; } = 15f;
        public float SnapScale { get; set; } = 0.25f;
        private bool _stepRequest;
        public void StepFrame() { _stepRequest = true; }
        private static float SnapTo(float v, float step) => step <= 0f ? v : (float)Math.Round(v / step) * step;
        private void SnapSelected()
        {
            var o = SelectedObject;
            if (o == null || o.Name == "Zemin Platformu") return;
            o.Position = new Vector3(SnapTo(o.Position.X, SnapMove), SnapTo(o.Position.Y, SnapMove), SnapTo(o.Position.Z, SnapMove));
            o.Rotation = new Vector3(SnapTo(o.Rotation.X, SnapAngle), SnapTo(o.Rotation.Y, SnapAngle), SnapTo(o.Rotation.Z, SnapAngle));
            var sc = new Vector3(SnapTo(o.Scale.X, SnapScale), SnapTo(o.Scale.Y, SnapScale), SnapTo(o.Scale.Z, SnapScale));
            o.Scale = Vector3.Max(new Vector3(0.05f), sc);
        }
        public bool WireframeMode { get; set; } = false;
        public float CameraFov { get; set; } = 60.0f;
        public Vector3 CameraPosition { get; private set; } = new Vector3(0f, 4.5f, 11.0f);
        public Vector3 CameraTarget { get; set; } = Vector3.Zero;
        public Vector3 LightPosition { get; set; } = new Vector3(6.0f, 12.0f, 8.0f);
        public Vector3 LightColor { get; set; } = new Vector3(1.0f, 0.98f, 1.0f);
        public Vector3 BackgroundColor { get; set; } = new Vector3(0.055f, 0.055f, 0.075f);
        public bool ShadowsEnabled { get; set; } = true;
        public bool ShowEditorOverlays { get; set; } = true;   // izgara; oyun modunda kapali
        public float ShadowSoftness { get; set; } = 1.0f;
        public string ShadowError { get; private set; }

        private float _camYaw = -90f;
        private float _camPitch = -22f;
        private float _camDistance = 12.0f;

        private bool _isRightMouseDown = false;
        private bool _isMiddleMouseDown = false;
        private bool _isLeftMouseDown = false;
        private Vector2 _lastMousePos;
        private SceneObject _draggedObject = null;

        public Action<SceneObject> OnObjectSelected;
        public Action<SceneObject> OnObjectTransformed;
        public Action<GizmoAxisId, string> OnGizmoAxisChanged;
        public Action<string> OnScriptError;

        // 3D gorunumun pencere icindeki alani (pencere koordinatlari). EditorApp her karede ayarlar.
        public Vector2 ViewOrigin { get; set; } = Vector2.Zero;
        public Vector2 ViewSize { get; set; } = new Vector2(800, 600);

        private int ViewWidth => Math.Max(1, (int)ViewSize.X);
        private int ViewHeight => Math.Max(1, (int)ViewSize.Y);

        public float CameraYaw => _camYaw;
        public float CameraPitch => _camPitch;
        public float CameraDistance => _camDistance;

        public void SetCamera(float yaw, float pitch, float distance, Vector3 target)
        {
            _camYaw = yaw;
            _camPitch = Math.Clamp(pitch, -85f, 85f);
            _camDistance = Math.Clamp(distance, 2.0f, 65f);
            CameraTarget = target;
            UpdateCameraOrbit();
        }

        public EmbeddedUnityViewport()
        {
            var mainCube = new SceneObject
            {
                Name = "Astra Station Core",
                Shape = ShapeType.Cube,
                Position = new Vector3(0f, 0.0f, 0f),
                Scale = new Vector3(1.6f, 1.6f, 1.6f),
                Color = new Vector3(0.54f, 0.26f, 0.96f),
                UseGravity = true,
                Mass = 2.0f,
                Restitution = 0.65f
            };
            SceneObjects.Add(mainCube);
            SelectedObject = mainCube;

            SceneObjects.Add(new SceneObject
            {
                Name = "Zemin Platformu",
                Shape = ShapeType.Cube,
                Position = new Vector3(0f, -2.25f, 0f),
                Scale = new Vector3(24.0f, 0.5f, 24.0f),
                Color = new Vector3(0.16f, 0.15f, 0.23f),
                IsStatic = true,
                TextureTiling = 8.0f,
                PythonScript = ""
            });
        }

        public void ResetEnvironment()
        {
            CameraFov = 60.0f;
            LightPosition = new Vector3(6.0f, 12.0f, 8.0f);
            LightColor = new Vector3(1.0f, 0.98f, 1.0f);
            BackgroundColor = new Vector3(0.055f, 0.055f, 0.075f);
            ShadowsEnabled = true;
            ShadowSoftness = 1.0f;
        }

        // Golge haritasi: isigin bakis acisindan alinan derinlik goruntusu.
        private unsafe void CreateShadowResources()
        {
            try
            {
                _depthShader = new Shader(_gl, Shader.DepthVertexShader, Shader.DepthFragmentShader);

                _shadowTex = _gl.GenTexture();
                _gl.BindTexture(TextureTarget.Texture2D, _shadowTex);
                _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.DepthComponent24, ShadowSize, ShadowSize, 0,
                    PixelFormat.DepthComponent, PixelType.Float, (void*)0);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Nearest);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Nearest);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);

                _shadowFbo = _gl.GenFramebuffer();
                _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _shadowFbo);
                _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment,
                    TextureTarget.Texture2D, _shadowTex, 0);
                _gl.DrawBuffer(DrawBufferMode.None);
                _gl.ReadBuffer(ReadBufferMode.None);

                _shadowsReady = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) == GLEnum.FramebufferComplete;
                if (!_shadowsReady) ShadowError = "Golgeler bu ekran kartinda baslatilamadi (framebuffer eksik).";
            }
            catch (Exception ex)
            {
                _shadowsReady = false;
                ShadowError = "Golgeler baslatilamadi: " + ex.Message;
            }
            finally
            {
                _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
                _gl.BindTexture(TextureTarget.Texture2D, 0);
            }
        }

        private Matrix4x4 ComputeLightSpace()
        {
            Vector3 dir = CameraTarget - LightPosition;
            if (dir.LengthSquared() < 0.01f) dir = -Vector3.UnitY;
            Vector3 forward = Vector3.Normalize(dir);
            Vector3 up = Math.Abs(forward.Y) > 0.98f ? Vector3.UnitZ : Vector3.UnitY;

            var view = Matrix4x4.CreateLookAt(LightPosition, LightPosition + forward, up);
            float far = Math.Max(80f, LightPosition.Length() + 60f);
            var projection = Matrix4x4.CreatePerspectiveFieldOfView(110f * (MathF.PI / 180f), 1.0f, 1.0f, far);
            return view * projection;
        }

        private void RenderShadowMap()
        {
            _lightSpace = ComputeLightSpace();

            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _shadowFbo);
            _gl.Viewport(0, 0, ShadowSize, ShadowSize);
            _gl.Disable(EnableCap.ScissorTest);
            _gl.Disable(EnableCap.Blend);
            _gl.Enable(EnableCap.DepthTest);
            _gl.DepthMask(true);
            _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
            _gl.Clear((uint)ClearBufferMask.DepthBufferBit);
            _gl.Enable(EnableCap.PolygonOffsetFill);
            _gl.PolygonOffset(2.0f, 4.0f);

            _depthShader.Use();
            _depthShader.SetMatrix4("lightSpace", _lightSpace);

            for (int i = 0; i < SceneObjects.Count; i++)
            {
                var obj = SceneObjects[i];
                // Zemin yalnizca golge alir; kendi uzerine golge dusurmez.
                if (obj.Name == "Zemin Platformu") continue;

                _depthShader.SetMatrix4("model", obj.GetModelMatrix());
                GetMeshForObject(obj).Draw();
            }

            _gl.Disable(EnableCap.PolygonOffsetFill);
            _gl.Enable(EnableCap.Blend);
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        }

        // ---------- Hiyerarsi (ust / alt nesne) ----------

        public SceneObject FindObject(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < SceneObjects.Count; i++)
                if (SceneObjects[i].Id == id) return SceneObjects[i];
            return null;
        }

        // node'un ust zincirinde ancestor var mi?
        public bool IsAncestor(SceneObject ancestor, SceneObject node)
        {
            var current = node;
            for (int guard = 0; current != null && guard < 64; guard++)
            {
                current = FindObject(current.ParentId);
                if (current == ancestor) return true;
            }
            return false;
        }

        public bool SetParent(SceneObject child, SceneObject parent)
        {
            if (child == null) return false;
            if (parent == null)
            {
                child.ParentId = null;
                return true;
            }
            if (parent == child || IsAncestor(child, parent)) return false;   // dongu olmasin

            child.ParentId = parent.Id;
            child.Velocity = Vector3.Zero;
            child.LastParentPosition = parent.Position;
            child.LastParentRotation = parent.Rotation;
            child.LastParentScale = parent.Scale;
            return true;
        }

        // Ust nesneler once, altlari sonra gelecek sekilde sirali liste.
        public List<(SceneObject Obj, int Depth)> GetHierarchyOrder()
        {
            var result = new List<(SceneObject Obj, int Depth)>();
            var added = new HashSet<SceneObject>();

            void Visit(SceneObject node, int depth)
            {
                if (depth > 32 || !added.Add(node)) return;
                result.Add((node, depth));
                for (int i = 0; i < SceneObjects.Count; i++)
                    if (SceneObjects[i] != node && SceneObjects[i].ParentId == node.Id) Visit(SceneObjects[i], depth + 1);
            }

            foreach (var o in SceneObjects)
                if (FindObject(o.ParentId) == null) Visit(o, 0);
            foreach (var o in SceneObjects)
                if (!added.Contains(o)) Visit(o, 0);
            return result;
        }

        // Sahne degisince (yukleme, geri alma) alt nesnelerin referans noktasini yeniler.
        public void RebindHierarchy()
        {
            foreach (var child in SceneObjects)
            {
                var parent = FindObject(child.ParentId);
                if (parent == null) continue;
                child.LastParentPosition = parent.Position;
                child.LastParentRotation = parent.Rotation;
                child.LastParentScale = parent.Scale;
            }
        }

        private static Vector3 SafeScale(Vector3 s)
        {
            return new Vector3(
                Math.Abs(s.X) < 1e-4f ? 1f : s.X,
                Math.Abs(s.Y) < 1e-4f ? 1f : s.Y,
                Math.Abs(s.Z) < 1e-4f ? 1f : s.Z);
        }

        private static Matrix4x4 RotationOf(Vector3 degrees)
        {
            const float k = MathF.PI / 180f;
            return Matrix4x4.CreateRotationX(degrees.X * k) * Matrix4x4.CreateRotationY(degrees.Y * k) * Matrix4x4.CreateRotationZ(degrees.Z * k);
        }

        // Ust nesnenin son kareden beri degisimini alt nesneye uygular.
        // Tek eksenli donuslerde tam dogrudur; cok eksenli donuslerde yaklasiktir.
        public void UpdateHierarchy()
        {
            foreach (var (child, _) in GetHierarchyOrder())
            {
                var parent = FindObject(child.ParentId);
                if (parent == null) continue;

                Vector3 p0 = child.LastParentPosition, r0 = child.LastParentRotation, s0 = child.LastParentScale;
                Vector3 p1 = parent.Position, r1 = parent.Rotation, s1 = parent.Scale;
                if (p0 == p1 && r0 == r1 && s0 == s1) continue;

                Vector3 offset = child.Position - p0;
                if (Matrix4x4.Invert(RotationOf(r0), out Matrix4x4 inverse))
                {
                    Vector3 local = Vector3.Transform(offset, inverse) / SafeScale(s0);
                    offset = Vector3.Transform(local * SafeScale(s1), RotationOf(r1));
                }

                child.Position = p1 + offset;
                child.Rotation += r1 - r0;
                child.Scale = Vector3.Max(new Vector3(0.05f), child.Scale * SafeScale(s1) / SafeScale(s0));
                child.Velocity = Vector3.Zero;

                child.LastParentPosition = p1;
                child.LastParentRotation = r1;
                child.LastParentScale = s1;
            }
        }

        public void FocusOnSelected()
        {
            if (SelectedObject != null)
            {
                CameraTarget = SelectedObject.Position;
                _camDistance = Math.Max(4.5f, SelectedObject.Scale.Length() * 2.5f);
                UpdateCameraOrbit();
            }
        }

        public void Initialize(GL gl)
        {
            _gl = gl;
            _gl.Enable(EnableCap.DepthTest);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            _shader = new Shader(_gl, Shader.DefaultVertexShader, Shader.DefaultFragmentShader);
            CreateShadowResources();
            _cubeMesh = new MeshData(_gl, MeshData.CreateCubeVertices());
            _pyramidMesh = new MeshData(_gl, MeshData.CreatePyramidVertices());
            _sphereMesh = new MeshData(_gl, MeshData.CreateSphereVertices());
            _cylinderMesh = new MeshData(_gl, MeshData.CreateCylinderVertices());
            _coneMesh = new MeshData(_gl, MeshData.CreateConeVertices());
            _gridMesh = new MeshData(_gl, MeshData.CreateGridVertices(30, 1.0f, Physics.GroundY), PrimitiveType.Lines);

            Build3DGizmoHandles();

            UpdateCameraOrbit();
        }

        // Konumlar 3D gorunumun sol ust kosesine goredir.
        public void MouseDown(MouseButton btn, Vector2 position)
        {
            _lastMousePos = position;
            if (btn == MouseButton.Right) _isRightMouseDown = true;
            if (btn == MouseButton.Middle) _isMiddleMouseDown = true;
            if (btn != MouseButton.Left) return;

            _isLeftMouseDown = true;

            var gizmoHit = PickGizmoHandleAtScreen(position.X, position.Y);
            if (gizmoHit != GizmoAxisId.None && SelectedObject != null)
            {
                ActiveDragAxis = gizmoHit;
                _draggedObject = SelectedObject;
                _draggedObject.Velocity = Vector3.Zero;
                OnGizmoAxisChanged?.Invoke(gizmoHit, GetAxisTurkishName(gizmoHit));
                return;
            }

            var hit = PickObjectAtScreen(position.X, position.Y);
            if (hit != null)
            {
                SelectedObject = hit;
                _draggedObject = hit;
                ActiveDragAxis = GizmoAxisId.None;
                _draggedObject.Velocity = Vector3.Zero;
                OnObjectSelected?.Invoke(hit);
            }
            else
            {
                _isLeftMouseDown = false;
            }
        }

        public void MouseUp(MouseButton btn)
        {
            if (btn == MouseButton.Right) _isRightMouseDown = false;
            if (btn == MouseButton.Middle) _isMiddleMouseDown = false;
            if (btn == MouseButton.Left)
            {
                _isLeftMouseDown = false;
                if (SnapEnabled && !IsPlaying && ActiveDragAxis != GizmoAxisId.None) SnapSelected();
                _draggedObject = null;
                ActiveDragAxis = GizmoAxisId.None;
            }
        }

        public void MouseMove(Vector2 pos, bool overView)
        {
            float dx = pos.X - _lastMousePos.X;
            float dy = pos.Y - _lastMousePos.Y;
            _lastMousePos = pos;

            if (_isRightMouseDown)
            {
                _camYaw += dx * 0.35f;
                _camPitch = Math.Clamp(_camPitch - dy * 0.35f, -85f, 85f);
                UpdateCameraOrbit();
            }
            else if (_isMiddleMouseDown)
            {
                Vector3 forward = Vector3.Normalize(CameraTarget - CameraPosition);
                Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
                Vector3 up = Vector3.Cross(right, forward);
                CameraTarget -= right * (dx * 0.02f);
                CameraTarget += up * (dy * 0.02f);
                UpdateCameraOrbit();
            }
            else if (_isLeftMouseDown && SelectedObject != null)
            {
                if (ActiveDragAxis != GizmoAxisId.None) ApplyGizmoDrag(ActiveDragAxis, dx, dy);
                else ApplyFreeHorizontalDrag(dx, dy);
            }
            else
            {
                var hover = overView ? PickGizmoHandleAtScreen(pos.X, pos.Y) : GizmoAxisId.None;
                if (hover != HoveredAxis)
                {
                    HoveredAxis = hover;
                    if (hover != GizmoAxisId.None) OnGizmoAxisChanged?.Invoke(hover, GetAxisTurkishName(hover));
                }
            }
        }

        public bool IsOrbiting => _isRightMouseDown;

        // Ucan kamera: sag tik basiliyken WASD/QE. move: x=sag, y=yukari, z=ileri.
        public void FlyMove(Vector3 move, float dt, bool fast)
        {
            if (move == Vector3.Zero) return;
            Vector3 forward = Vector3.Normalize(CameraTarget - CameraPosition);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
            float speed = (fast ? 24f : 8f) * dt;
            CameraTarget += (forward * move.Z + right * move.X + Vector3.UnitY * move.Y) * speed;
            UpdateCameraOrbit();
        }

        public void Scroll(float amount)
        {
            _camDistance = Math.Clamp(_camDistance - amount * 0.9f, 2.0f, 65f);
            UpdateCameraOrbit();
        }

        // Proje acilirken ya da yeni sahne kurulurken tum nesneleri degistirir.
        public void ReplaceScene(IEnumerable<SceneObject> objects)
        {
            foreach (var old in SceneObjects)
                if (old.TextureId != 0) _gl.DeleteTexture(old.TextureId);
            foreach (var mesh in _customMeshes.Values) mesh.Dispose();
            _customMeshes.Clear();

            SceneObjects.Clear();
            SceneObjects.AddRange(objects);
            SelectedObject = SceneObjects.Count > 0 ? SceneObjects[0] : null;
            _draggedObject = null;
            ActiveDragAxis = GizmoAxisId.None;
            HoveredAxis = GizmoAxisId.None;
            IsPlaying = false;
        }

        private void Build3DGizmoHandles()
        {
            float mainLen = 1.65f;
            float diagLen = 1.45f;
            float scaleLen = 1.35f;

            void AddMoveArrow(GizmoAxisId id, string label, Vector3 dir, Vector3 color, float len)
            {
                _gizmoHandles.Add(new GizmoHandleDef
                {
                    Id = id,
                    Label = label,
                    Direction = Vector3.Normalize(dir),
                    Color = color,
                    Mesh = new MeshData(_gl, MeshData.CreateSingleArrowVertices(dir, len), PrimitiveType.Lines),
                    TipDistance = len
                });
            }

            AddMoveArrow(GizmoAxisId.MoveRight, "Sag (+X)", new Vector3(1, 0, 0), new Vector3(0.95f, 0.22f, 0.22f), mainLen);
            AddMoveArrow(GizmoAxisId.MoveLeft,  "Sol (-X)", new Vector3(-1, 0, 0), new Vector3(0.85f, 0.35f, 0.35f), mainLen);
            AddMoveArrow(GizmoAxisId.MoveUp,    "Yukari (+Y)", new Vector3(0, 1, 0), new Vector3(0.22f, 0.92f, 0.32f), mainLen);
            AddMoveArrow(GizmoAxisId.MoveDown,  "Asagi (-Y)",  new Vector3(0, -1, 0), new Vector3(0.32f, 0.78f, 0.42f), mainLen);
            AddMoveArrow(GizmoAxisId.MoveFront, "On (+Z)",   new Vector3(0, 0, 1), new Vector3(0.25f, 0.55f, 0.98f), mainLen);
            AddMoveArrow(GizmoAxisId.MoveBack,  "Arka (-Z)", new Vector3(0, 0, -1), new Vector3(0.35f, 0.65f, 0.90f), mainLen);

            AddMoveArrow(GizmoAxisId.MoveFrontRight, "On Sag Capraz (+X,+Z)",   new Vector3(1, 0, 1),   new Vector3(0.98f, 0.82f, 0.18f), diagLen);
            AddMoveArrow(GizmoAxisId.MoveFrontLeft,  "On Sol Capraz (-X,+Z)",   new Vector3(-1, 0, 1),  new Vector3(0.98f, 0.82f, 0.18f), diagLen);
            AddMoveArrow(GizmoAxisId.MoveBackRight,  "Arka Sag Capraz (+X,-Z)", new Vector3(1, 0, -1),  new Vector3(0.95f, 0.68f, 0.15f), diagLen);
            AddMoveArrow(GizmoAxisId.MoveBackLeft,   "Arka Sol Capraz (-X,-Z)", new Vector3(-1, 0, -1), new Vector3(0.95f, 0.68f, 0.15f), diagLen);

            void AddScaleHandle(GizmoAxisId id, string label, Vector3 dir, Vector3 color, float len)
            {
                _gizmoHandles.Add(new GizmoHandleDef
                {
                    Id = id,
                    Label = label,
                    Direction = Vector3.Normalize(dir),
                    Color = color,
                    Mesh = new MeshData(_gl, MeshData.CreateScaleHandleVertices(dir, len), PrimitiveType.Lines),
                    TipDistance = len
                });
            }

            AddScaleHandle(GizmoAxisId.ScaleX, "Genislet/Daralt (X)", new Vector3(1, 0.45f, 0), new Vector3(1.0f, 0.35f, 0.75f), scaleLen);
            AddScaleHandle(GizmoAxisId.ScaleY, "Yukselt/Alcalt (Y)",  new Vector3(0, 1, 0.45f), new Vector3(0.35f, 1.0f, 0.85f), scaleLen);
            AddScaleHandle(GizmoAxisId.ScaleZ, "Derinlik Buyut/Kucult (Z)", new Vector3(0.45f, 0, 1), new Vector3(0.45f, 0.75f, 1.0f), scaleLen);
            AddScaleHandle(GizmoAxisId.ScaleUniform, "Orantili Buyut/Kucult (Tum Eks.)", new Vector3(1, 1, 1), new Vector3(1.0f, 1.0f, 1.0f), scaleLen * 1.15f);

            void AddRotateRing(GizmoAxisId id, string label, Vector3 axis, Vector3 color)
            {
                _gizmoHandles.Add(new GizmoHandleDef
                {
                    Id = id,
                    Label = label,
                    Direction = Vector3.Normalize(axis),
                    Color = color,
                    Mesh = new MeshData(_gl, MeshData.CreateRotationRingVertices(axis, 1.35f), PrimitiveType.Lines),
                    TipDistance = 1.35f
                });
            }

            AddRotateRing(GizmoAxisId.RotateX, "Kendi Ekseninde Dondur (X Ekseni)", Vector3.UnitX, new Vector3(0.95f, 0.25f, 0.25f));
            AddRotateRing(GizmoAxisId.RotateY, "Kendi Ekseninde Dondur (Y Ekseni)", Vector3.UnitY, new Vector3(0.25f, 0.95f, 0.35f));
            AddRotateRing(GizmoAxisId.RotateZ, "Kendi Ekseninde Dondur (Z Ekseni)", Vector3.UnitZ, new Vector3(0.30f, 0.60f, 0.98f));
        }

        private bool IsHandleVisibleInCurrentTool(GizmoAxisId id)
        {
            if (ActiveTool == GizmoToolMode.AllInOne) return true;
            if (ActiveTool == GizmoToolMode.Move)
                return id >= GizmoAxisId.MoveRight && id <= GizmoAxisId.MoveBackLeft;
            if (ActiveTool == GizmoToolMode.Rotate)
                return id >= GizmoAxisId.RotateX && id <= GizmoAxisId.RotateZ;
            if (ActiveTool == GizmoToolMode.Scale)
                return id >= GizmoAxisId.ScaleX && id <= GizmoAxisId.ScaleUniform;
            return true;
        }

        private float GetGizmoScaleFactor()
        {
            if (SelectedObject == null) return 1.0f;
            float objRadius = Math.Max(0.8f, SelectedObject.Scale.Length() * 0.45f);
            float camFactor = _camDistance * 0.085f;
            return Math.Max(objRadius, camFactor);
        }

        private GizmoAxisId PickGizmoHandleAtScreen(float mouseX, float mouseY)
        {
            if (SelectedObject == null) return GizmoAxisId.None;

            int w = ViewWidth;
            int h = ViewHeight;
            var view = Matrix4x4.CreateLookAt(CameraPosition, CameraTarget, Vector3.UnitY);
            var projection = Matrix4x4.CreatePerspectiveFieldOfView(CameraFov * (MathF.PI / 180f), (float)w / h, 0.1f, 1000f);
            var vp = view * projection;

            Vector2 WorldToScreen(Vector3 worldPos)
            {
                Vector4 clip = Vector4.Transform(new Vector4(worldPos, 1.0f), vp);
                if (clip.W <= 0.001f) return new Vector2(-9999, -9999);
                float ndcX = clip.X / clip.W;
                float ndcY = clip.Y / clip.W;
                return new Vector2((ndcX + 1f) * 0.5f * w, (1f - ndcY) * 0.5f * h);
            }

            float gScale = GetGizmoScaleFactor();
            Vector2 center2D = WorldToScreen(SelectedObject.Position);
            Vector2 mousePt = new Vector2(mouseX, mouseY);

            GizmoAxisId bestId = GizmoAxisId.None;
            float bestDist = 24.0f;

            foreach (var handle in _gizmoHandles)
            {
                if (!IsHandleVisibleInCurrentTool(handle.Id)) continue;

                if (handle.Id >= GizmoAxisId.RotateX && handle.Id <= GizmoAxisId.RotateZ)
                {
                    Vector3 n = handle.Direction;
                    Vector3 refVec = Math.Abs(n.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
                    Vector3 u = Vector3.Normalize(Vector3.Cross(n, refVec));
                    Vector3 v = Vector3.Normalize(Vector3.Cross(n, u));

                    for (int s = 0; s < 24; s++)
                    {
                        float ang = (s / 24f) * MathF.PI * 2f;
                        Vector3 ptWorld = SelectedObject.Position + (u * MathF.Cos(ang) + v * MathF.Sin(ang)) * (handle.TipDistance * gScale);
                        float d = Vector2.Distance(mousePt, WorldToScreen(ptWorld));
                        if (d < bestDist * 0.65f)
                        {
                            bestDist = d;
                            bestId = handle.Id;
                        }
                    }
                }
                else
                {
                    Vector3 tipWorld = SelectedObject.Position + handle.Direction * (handle.TipDistance * gScale);
                    Vector2 tip2D = WorldToScreen(tipWorld);

                    float distToTip = Vector2.Distance(mousePt, tip2D);
                    float distToSeg = DistancePointToSegment(mousePt, Vector2.Lerp(center2D, tip2D, 0.25f), tip2D);
                    float d = Math.Min(distToTip, distToSeg);

                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestId = handle.Id;
                    }
                }
            }

            return bestId;
        }

        private float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
            return Vector2.Distance(p, a + ab * t);
        }

        private void ApplyGizmoDrag(GizmoAxisId axis, float dx, float dy)
        {
            if (SelectedObject == null) return;

            int w = ViewWidth;
            int h = ViewHeight;
            var view = Matrix4x4.CreateLookAt(CameraPosition, CameraTarget, Vector3.UnitY);
            var projection = Matrix4x4.CreatePerspectiveFieldOfView(CameraFov * (MathF.PI / 180f), (float)w / h, 0.1f, 1000f);
            var vp = view * projection;

            Vector2 WorldToScreen(Vector3 worldPos)
            {
                Vector4 clip = Vector4.Transform(new Vector4(worldPos, 1.0f), vp);
                if (clip.W <= 0.001f) return Vector2.Zero;
                return new Vector2(((clip.X / clip.W) + 1f) * 0.5f * w, (1f - (clip.Y / clip.W)) * 0.5f * h);
            }

            Vector2 mouseDelta = new Vector2(dx, dy);
            float speed = _camDistance * 0.0025f;

            if (axis >= GizmoAxisId.MoveRight && axis <= GizmoAxisId.MoveBackLeft)
            {
                var def = _gizmoHandles.Find(x => x.Id == axis);
                if (def != null)
                {
                    Vector2 p0 = WorldToScreen(SelectedObject.Position);
                    Vector2 p1 = WorldToScreen(SelectedObject.Position + def.Direction);
                    Vector2 screenDir = p1 - p0;
                    if (screenDir.LengthSquared() > 0.001f)
                    {
                        screenDir = Vector2.Normalize(screenDir);
                        float projectedMove = Vector2.Dot(mouseDelta, screenDir) * speed;
                        SelectedObject.Position += def.Direction * projectedMove;
                        SelectedObject.Velocity = Vector3.Zero;
                    }
                }
            }
            else if (axis == GizmoAxisId.RotateX)
            {
                SelectedObject.Rotation += new Vector3((dx - dy) * 0.6f, 0f, 0f);
            }
            else if (axis == GizmoAxisId.RotateY)
            {
                SelectedObject.Rotation += new Vector3(0f, dx * 0.7f, 0f);
            }
            else if (axis == GizmoAxisId.RotateZ)
            {
                SelectedObject.Rotation += new Vector3(0f, 0f, (dx + dy) * 0.6f);
            }
            else if (axis >= GizmoAxisId.ScaleX && axis <= GizmoAxisId.ScaleUniform)
            {
                var def = _gizmoHandles.Find(x => x.Id == axis);
                if (def != null)
                {
                    Vector2 p0 = WorldToScreen(SelectedObject.Position);
                    Vector2 p1 = WorldToScreen(SelectedObject.Position + def.Direction);
                    Vector2 screenDir = p1 - p0;
                    float deltaScale = (screenDir.LengthSquared() > 0.001f)
                        ? Vector2.Dot(mouseDelta, Vector2.Normalize(screenDir)) * speed
                        : (dx - dy) * speed;

                    if (axis == GizmoAxisId.ScaleX)
                        SelectedObject.Scale = Vector3.Max(new Vector3(0.1f), SelectedObject.Scale + new Vector3(deltaScale, 0f, 0f));
                    else if (axis == GizmoAxisId.ScaleY)
                        SelectedObject.Scale = Vector3.Max(new Vector3(0.1f), SelectedObject.Scale + new Vector3(0f, deltaScale, 0f));
                    else if (axis == GizmoAxisId.ScaleZ)
                        SelectedObject.Scale = Vector3.Max(new Vector3(0.1f), SelectedObject.Scale + new Vector3(0f, 0f, deltaScale));
                    else if (axis == GizmoAxisId.ScaleUniform)
                        SelectedObject.Scale = Vector3.Max(new Vector3(0.1f), SelectedObject.Scale + new Vector3(deltaScale, deltaScale, deltaScale));
                }
            }

            OnObjectTransformed?.Invoke(SelectedObject);
        }

        private void ApplyFreeHorizontalDrag(float dx, float dy)
        {
            if (SelectedObject == null) return;
            Vector3 forward = Vector3.Normalize(CameraTarget - CameraPosition);
            Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
            Vector3 flatForward = Vector3.Normalize(new Vector3(forward.X, 0f, forward.Z));
            if (float.IsNaN(flatForward.X)) flatForward = -Vector3.UnitZ;

            float speed = _camDistance * 0.0022f;
            SelectedObject.Position += right * (dx * speed) - flatForward * (dy * speed);
            SelectedObject.Velocity = Vector3.Zero;
            OnObjectTransformed?.Invoke(SelectedObject);
        }

        private string GetAxisTurkishName(GizmoAxisId id)
        {
            return id switch
            {
                GizmoAxisId.MoveRight => "Sag (+X Oku)",
                GizmoAxisId.MoveLeft => "Sol (-X Oku)",
                GizmoAxisId.MoveUp => "Yukari (+Y Oku)",
                GizmoAxisId.MoveDown => "Asagi (-Y Oku)",
                GizmoAxisId.MoveFront => "On (+Z Oku)",
                GizmoAxisId.MoveBack => "Arka (-Z Oku)",
                GizmoAxisId.MoveFrontRight => "On Sag Capraz (+X, +Z Oku)",
                GizmoAxisId.MoveFrontLeft => "On Sol Capraz (-X, +Z Oku)",
                GizmoAxisId.MoveBackRight => "Arka Sag Capraz (+X, -Z Oku)",
                GizmoAxisId.MoveBackLeft => "Arka Sol Capraz (-X, -Z Oku)",
                GizmoAxisId.RotateX => "Kendi Ekseninde Donme (X Halkasi)",
                GizmoAxisId.RotateY => "Kendi Ekseninde Donme (Y Halkasi)",
                GizmoAxisId.RotateZ => "Kendi Ekseninde Donme (Z Halkasi)",
                GizmoAxisId.ScaleX => "Genislik Buyutme / Kucultme (X Kolu)",
                GizmoAxisId.ScaleY => "Yukseklik Buyutme / Kucultme (Y Kolu)",
                GizmoAxisId.ScaleZ => "Derinlik Buyutme / Kucultme (Z Kolu)",
                GizmoAxisId.ScaleUniform => "Orantili Buyutme / Kucultme (Merkez Kolu)",
                _ => ""
            };
        }

        private SceneObject PickObjectAtScreen(float mouseX, float mouseY)
        {
            int w = ViewWidth;
            int h = ViewHeight;

            float ndcX = (2.0f * mouseX) / w - 1.0f;
            float ndcY = 1.0f - (2.0f * mouseY) / h;

            var view = Matrix4x4.CreateLookAt(CameraPosition, CameraTarget, Vector3.UnitY);
            var projection = Matrix4x4.CreatePerspectiveFieldOfView(CameraFov * (MathF.PI / 180f), (float)w / h, 0.1f, 1000f);

            if (!Matrix4x4.Invert(view * projection, out Matrix4x4 invVP)) return null;

            Vector4 nearPoint = Vector4.Transform(new Vector4(ndcX, ndcY, -1f, 1f), invVP);
            Vector4 farPoint = Vector4.Transform(new Vector4(ndcX, ndcY, 1f, 1f), invVP);
            Vector3 rayOrigin = new Vector3(nearPoint.X, nearPoint.Y, nearPoint.Z) / nearPoint.W;
            Vector3 rayEnd = new Vector3(farPoint.X, farPoint.Y, farPoint.Z) / farPoint.W;
            Vector3 rayDir = Vector3.Normalize(rayEnd - rayOrigin);

            SceneObject closest = null;
            float minDist = float.MaxValue;

            for (int i = 0; i < SceneObjects.Count; i++)
            {
                var obj = SceneObjects[i];
                if (obj.Name == "Zemin Platformu" && Physics.BoundaryMode == WorldBoundaryMode.InfiniteVoid) continue;

                // Isini nesnenin yerel uzayina cevir; donmus nesneler de dogru secilir.
                float t;
                bool rayHit;
                if (Matrix4x4.Invert(obj.GetModelMatrix(), out Matrix4x4 invModel))
                {
                    Vector3 localOrigin = Vector3.Transform(rayOrigin, invModel);
                    Vector3 localDir = Vector3.TransformNormal(rayDir, invModel);
                    rayHit = RayIntersectsAABB(localOrigin, localDir, new Vector3(-0.5f), new Vector3(0.5f), out t);
                }
                else
                {
                    rayHit = RayIntersectsAABB(rayOrigin, rayDir, obj.Position - obj.Scale * 0.5f, obj.Position + obj.Scale * 0.5f, out t);
                }

                if (rayHit && t < minDist)
                {
                    minDist = t;
                    closest = obj;
                }
            }
            return closest;
        }

        private bool RayIntersectsAABB(Vector3 origin, Vector3 dir, Vector3 min, Vector3 max, out float tMin)
        {
            tMin = 0f;
            float tMax = float.MaxValue;

            for (int i = 0; i < 3; i++)
            {
                float o = i == 0 ? origin.X : (i == 1 ? origin.Y : origin.Z);
                float d = i == 0 ? dir.X : (i == 1 ? dir.Y : dir.Z);
                float bMin = i == 0 ? min.X : (i == 1 ? min.Y : min.Z);
                float bMax = i == 0 ? max.X : (i == 1 ? max.Y : max.Z);

                if (Math.Abs(d) < 1e-6f)
                {
                    if (o < bMin || o > bMax) return false;
                }
                else
                {
                    float t1 = (bMin - o) / d;
                    float t2 = (bMax - o) / d;
                    if (t1 > t2) (t1, t2) = (t2, t1);
                    tMin = Math.Max(tMin, t1);
                    tMax = Math.Min(tMax, t2);
                    if (tMin > tMax) return false;
                }
            }
            return true;
        }

        private void UpdateCameraOrbit()
        {
            float yawRad = _camYaw * (MathF.PI / 180f);
            float pitchRad = _camPitch * (MathF.PI / 180f);

            float x = _camDistance * MathF.Cos(pitchRad) * MathF.Cos(yawRad);
            float y = _camDistance * MathF.Sin(pitchRad);
            float z = _camDistance * MathF.Cos(pitchRad) * MathF.Sin(yawRad);

            CameraPosition = CameraTarget + new Vector3(x, -y, z);
        }

        private unsafe uint UploadTextureFromFile(string path)
        {
            if (!File.Exists(path)) return 0;

            ImageResult image;
            try
            {
                StbImage.stbi_set_flip_vertically_on_load(1);
                using var stream = File.OpenRead(path);
                image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            }
            catch (Exception ex)
            {
                OnScriptError?.Invoke($"Gorsel yuklenemedi ({Path.GetFileName(path)}): {ex.Message}");
                return 0;
            }

            uint texId = _gl.GenTexture();
            _gl.BindTexture(TextureTarget.Texture2D, texId);
            fixed (byte* data = image.Data)
            {
                _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba,
                    (uint)image.Width, (uint)image.Height, 0,
                    PixelFormat.Rgba, PixelType.UnsignedByte, data);
            }

            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.Repeat);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.Repeat);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
            _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
            _gl.GenerateMipmap(TextureTarget.Texture2D);

            return texId;
        }

        private MeshData GetMeshForObject(SceneObject obj)
        {
            if (obj.Shape == ShapeType.Pyramid) return _pyramidMesh;
            if (obj.Shape == ShapeType.Sphere) return _sphereMesh;
            if (obj.Shape == ShapeType.Cylinder) return _cylinderMesh;
            if (obj.Shape == ShapeType.Cone) return _coneMesh;
            if (obj.Shape == ShapeType.CustomObjModel && !string.IsNullOrEmpty(obj.CustomObjPath))
            {
                if (!_customMeshes.TryGetValue(obj.CustomObjPath, out var customMesh))
                {
                    try
                    {
                        customMesh = new MeshData(_gl, MeshData.LoadModelFile(obj.CustomObjPath));
                    }
                    catch (Exception ex)
                    {
                        OnScriptError?.Invoke($"Model yuklenemedi ({Path.GetFileName(obj.CustomObjPath)}): {ex.Message}");
                        customMesh = new MeshData(_gl, MeshData.CreateCubeVertices());
                    }
                    _customMeshes[obj.CustomObjPath] = customMesh;
                }
                return customMesh;
            }
            return _cubeMesh;
        }

        public void Update(double dt)
        {
            if (!IsPlaying)
            {
                PythonEngine.Input.EndFrame();
                return;
            }
            if (Paused && !_stepRequest)
            {
                PythonEngine.Input.EndFrame();
                return;
            }
            float deltaTime = (_stepRequest ? 1f / 60f : (float)dt) * TimeScale;
            _stepRequest = false;

            Physics.Step(SceneObjects, deltaTime, _draggedObject);
            foreach (var (ca, cb) in Physics.Entered.ToArray())
            {
                string e1 = PythonEngine.ExecuteCollision(ca, cb);
                string e2 = PythonEngine.ExecuteCollision(cb, ca);
                if (e1 != null) OnScriptError?.Invoke(e1);
                if (e2 != null) OnScriptError?.Invoke(e2);
            }

            for (int i = 0; i < SceneObjects.Count; i++)
            {
                string err = PythonEngine.ExecuteUpdate(SceneObjects[i], deltaTime);
                if (err != null) OnScriptError?.Invoke(err);
            }

            UpdateHierarchy();
            PythonEngine.Input.EndFrame();
        }

        // x, y, width, height: framebuffer pikselleri (y asagidan yukari).
        public void Render(int x, int y, uint width, uint height)
        {
            UpdateHierarchy();
            bool shadowsOn = ShadowsEnabled && _shadowsReady;
            if (shadowsOn) RenderShadowMap();

            _gl.Enable(EnableCap.DepthTest);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            _gl.Viewport(x, y, width, height);
            _gl.Enable(EnableCap.ScissorTest);
            _gl.Scissor(x, y, width, height);
            _gl.ClearColor(BackgroundColor.X, BackgroundColor.Y, BackgroundColor.Z, 1.0f);
            _gl.Clear((uint)(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));

            _shader.Use();
            _shader.SetVector3("lightPos", LightPosition);
            _shader.SetVector3("viewPos", CameraPosition);
            _shader.SetVector3("lightColor", LightColor);
            _shader.SetInt("uTexture", 0);
            _shader.SetBool("uShadowsOn", shadowsOn);
            if (shadowsOn)
            {
                _shader.SetMatrix4("lightSpace", _lightSpace);
                _shader.SetInt("uShadowMap", 1);
                _shader.SetFloat("uShadowSoft", ShadowSoftness);
                _gl.ActiveTexture(TextureUnit.Texture1);
                _gl.BindTexture(TextureTarget.Texture2D, _shadowTex);
                _gl.ActiveTexture(TextureUnit.Texture0);
            }

            var view = Matrix4x4.CreateLookAt(CameraPosition, CameraTarget, Vector3.UnitY);
            float aspect = (float)ViewWidth / ViewHeight;
            var projection = Matrix4x4.CreatePerspectiveFieldOfView(CameraFov * (MathF.PI / 180f), aspect, 0.1f, 1000f);

            _shader.SetMatrix4("view", view);
            _shader.SetMatrix4("projection", projection);

            _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
            _shader.SetBool("uIsUnlit", true);
            _shader.SetBool("uUseTexture", false);
            _shader.SetMatrix4("model", Matrix4x4.Identity);
            _shader.SetVector3("objectColor", new Vector3(0.22f, 0.20f, 0.30f));
            if (ShowEditorOverlays) _gridMesh.Draw();

            _shader.SetBool("uIsUnlit", false);
            _gl.PolygonMode(TriangleFace.FrontAndBack, WireframeMode ? PolygonMode.Line : PolygonMode.Fill);

            for (int i = 0; i < SceneObjects.Count; i++)
            {
                var obj = SceneObjects[i];
                if (obj.Name == "Zemin Platformu" && Physics.BoundaryMode == WorldBoundaryMode.InfiniteVoid) continue;

                if (obj.TextureNeedsUpload && !string.IsNullOrEmpty(obj.TexturePath))
                {
                    if (obj.TextureId != 0) _gl.DeleteTexture(obj.TextureId);
                    obj.TextureId = UploadTextureFromFile(obj.TexturePath);
                    obj.TextureNeedsUpload = false;
                }

                if (obj.TextureId != 0)
                {
                    _gl.ActiveTexture(TextureUnit.Texture0);
                    _gl.BindTexture(TextureTarget.Texture2D, obj.TextureId);
                    _shader.SetBool("uUseTexture", true);
                    _shader.SetFloat("uTiling", obj.TextureTiling);
                }
                else
                {
                    _shader.SetBool("uUseTexture", false);
                }

                _shader.SetMatrix4("model", obj.GetModelMatrix());
                _shader.SetVector3("objectColor", obj.Color);

                MeshData mesh = GetMeshForObject(obj);
                mesh.Draw();

                if (obj == SelectedObject)
                {
                    _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
                    _shader.SetBool("uIsUnlit", true);
                    _shader.SetBool("uUseTexture", false);
                    var outlineScale = Matrix4x4.CreateScale(obj.Scale * 1.015f);
                    var rotX = Matrix4x4.CreateRotationX(obj.Rotation.X * (MathF.PI / 180f));
                    var rotY = Matrix4x4.CreateRotationY(obj.Rotation.Y * (MathF.PI / 180f));
                    var rotZ = Matrix4x4.CreateRotationZ(obj.Rotation.Z * (MathF.PI / 180f));
                    var trans = Matrix4x4.CreateTranslation(obj.Position);
                    _shader.SetMatrix4("model", outlineScale * rotX * rotY * rotZ * trans);
                    _shader.SetVector3("objectColor", new Vector3(1.0f, 0.55f, 0.1f));
                    mesh.Draw();

                    _shader.SetBool("uIsUnlit", false);
                    _gl.PolygonMode(TriangleFace.FrontAndBack, WireframeMode ? PolygonMode.Line : PolygonMode.Fill);
                }
            }

            if (SelectedObject != null)
            {
                _gl.Disable(EnableCap.DepthTest);
                _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
                _shader.SetBool("uIsUnlit", true);
                _shader.SetBool("uUseTexture", false);

                float gScale = GetGizmoScaleFactor();
                Matrix4x4 gizmoModel = Matrix4x4.CreateScale(gScale) * Matrix4x4.CreateTranslation(SelectedObject.Position);
                _shader.SetMatrix4("model", gizmoModel);

                foreach (var handle in _gizmoHandles)
                {
                    if (!IsHandleVisibleInCurrentTool(handle.Id)) continue;

                    bool isHighlighted = (handle.Id == HoveredAxis || handle.Id == ActiveDragAxis);
                    if (!OperatingSystem.IsMacOS()) _gl.LineWidth(isHighlighted ? 4.5f : 2.2f);
                    Vector3 drawColor = isHighlighted ? new Vector3(1.0f, 1.0f, 1.0f) : handle.Color;
                    _shader.SetVector3("objectColor", drawColor);
                    handle.Mesh.Draw();
                }

                _gl.LineWidth(1.0f);
                _gl.Enable(EnableCap.DepthTest);
            }

            // Arayuz cizimi icin durumu geri al
            _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
            _gl.Disable(EnableCap.ScissorTest);
        }

        public void Dispose()
        {
            foreach (var h in _gizmoHandles) h.Mesh?.Dispose();
            _gridMesh?.Dispose();
            _cubeMesh?.Dispose();
            _pyramidMesh?.Dispose();
            _sphereMesh?.Dispose();
            _cylinderMesh?.Dispose();
            _coneMesh?.Dispose();
            foreach (var m in _customMeshes.Values) m.Dispose();
            _shader?.Dispose();
            _depthShader?.Dispose();
            if (_shadowFbo != 0) _gl.DeleteFramebuffer(_shadowFbo);
            if (_shadowTex != 0) _gl.DeleteTexture(_shadowTex);
        }
    }
}
