using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Silk.NET.Input;
using Silk.NET.Maths;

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
        private IWindow _window;
        private GL _gl;
        private Shader _shader;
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
        public bool WireframeMode { get; set; } = false;
        public float CameraFov { get; set; } = 60.0f;
        public Vector3 CameraPosition { get; private set; } = new Vector3(0f, 4.5f, 11.0f);
        public Vector3 CameraTarget { get; set; } = Vector3.Zero;
        public Vector3 LightPosition { get; set; } = new Vector3(6.0f, 12.0f, 8.0f);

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

        public void RunEmbeddedInHandle(IntPtr parentHandle, int width, int height)
        {
            var options = WindowOptions.Default;
            options.Size = new Vector2D<int>(Math.Max(100, width), Math.Max(100, height));
            options.Title = "VRKO Unity Viewport";
            options.WindowBorder = WindowBorder.Hidden;
            options.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.Default, new APIVersion(3, 3));

            _window = Window.Create(options);
            _window.Load += () =>
            {
                if (_window.Native?.Win32 != null && parentHandle != IntPtr.Zero)
                {
                    IntPtr childHwnd = _window.Native.Win32.Value.Hwnd;
                    NativeMethods.EmbedWindow(childHwnd, parentHandle, width, height);
                }
                OnLoad();
            };
            _window.Update += OnUpdate;
            _window.Render += OnRender;
            _window.Closing += OnClose;

            _window.Run();
        }

        public void ResizeViewport(int width, int height)
        {
            if (_window != null && width > 0 && height > 0)
            {
                _window.Size = new Vector2D<int>(width, height);
                if (_window.Native?.Win32 != null)
                {
                    NativeMethods.ResizeWindow(_window.Native.Win32.Value.Hwnd, width, height);
                }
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

        private void OnLoad()
        {
            _gl = GL.GetApi(_window);
            _gl.Enable(EnableCap.DepthTest);
            _gl.Enable(EnableCap.Blend);
            _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            _shader = new Shader(_gl, Shader.DefaultVertexShader, Shader.DefaultFragmentShader);
            _cubeMesh = new MeshData(_gl, MeshData.CreateCubeVertices());
            _pyramidMesh = new MeshData(_gl, MeshData.CreatePyramidVertices());
            _sphereMesh = new MeshData(_gl, MeshData.CreateSphereVertices());
            _cylinderMesh = new MeshData(_gl, MeshData.CreateCylinderVertices());
            _coneMesh = new MeshData(_gl, MeshData.CreateConeVertices());
            _gridMesh = new MeshData(_gl, MeshData.CreateGridVertices(30, 1.0f, Physics.GroundY), PrimitiveType.Lines);

            Build3DGizmoHandles();

            var input = _window.CreateInput();
            foreach (var kb in input.Keyboards)
            {
                kb.KeyDown += (k, key, sc) => {
                    if (key == Key.F) FocusOnSelected();
                };
            }

            foreach (var mouse in input.Mice)
            {
                mouse.MouseDown += (m, btn) => {
                    _lastMousePos = m.Position;
                    if (btn == MouseButton.Right) _isRightMouseDown = true;
                    if (btn == MouseButton.Middle) _isMiddleMouseDown = true;
                    if (btn == MouseButton.Left)
                    {
                        _isLeftMouseDown = true;

                        var gizmoHit = PickGizmoHandleAtScreen(m.Position.X, m.Position.Y);
                        if (gizmoHit != GizmoAxisId.None && SelectedObject != null)
                        {
                            ActiveDragAxis = gizmoHit;
                            _draggedObject = SelectedObject;
                            _draggedObject.Velocity = Vector3.Zero;
                            OnGizmoAxisChanged?.Invoke(gizmoHit, GetAxisTurkishName(gizmoHit));
                            return;
                        }

                        var hit = PickObjectAtScreen(m.Position.X, m.Position.Y);
                        if (hit != null)
                        {
                            SelectedObject = hit;
                            _draggedObject = hit;
                            ActiveDragAxis = GizmoAxisId.None;
                            _draggedObject.Velocity = Vector3.Zero;
                            OnObjectSelected?.Invoke(hit);
                        }
                    }
                };

                mouse.MouseUp += (m, btn) => {
                    if (btn == MouseButton.Right) _isRightMouseDown = false;
                    if (btn == MouseButton.Middle) _isMiddleMouseDown = false;
                    if (btn == MouseButton.Left)
                    {
                        _isLeftMouseDown = false;
                        _draggedObject = null;
                        ActiveDragAxis = GizmoAxisId.None;
                    }
                };

                mouse.MouseMove += (m, pos) => {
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
                        if (ActiveDragAxis != GizmoAxisId.None)
                        {
                            ApplyGizmoDrag(ActiveDragAxis, dx, dy);
                        }
                        else
                        {
                            ApplyFreeHorizontalDrag(dx, dy);
                        }
                    }
                    else
                    {
                        var hover = PickGizmoHandleAtScreen(pos.X, pos.Y);
                        if (hover != HoveredAxis)
                        {
                            HoveredAxis = hover;
                            if (hover != GizmoAxisId.None)
                                OnGizmoAxisChanged?.Invoke(hover, GetAxisTurkishName(hover));
                        }
                    }
                };

                mouse.Scroll += (m, wheel) => {
                    _camDistance = Math.Clamp(_camDistance - wheel.Y * 0.9f, 2.0f, 65f);
                    UpdateCameraOrbit();
                };
            }
            UpdateCameraOrbit();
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

            int w = Math.Max(1, _window.Size.X);
            int h = Math.Max(1, _window.Size.Y);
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

            int w = Math.Max(1, _window.Size.X);
            int h = Math.Max(1, _window.Size.Y);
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
            int w = Math.Max(1, _window.Size.X);
            int h = Math.Max(1, _window.Size.Y);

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

                Vector3 min = obj.Position - obj.Scale * 0.5f;
                Vector3 max = obj.Position + obj.Scale * 0.5f;

                if (RayIntersectsAABB(rayOrigin, rayDir, min, max, out float t) && t < minDist)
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

            using (Bitmap bmp = new Bitmap(path))
            {
                bmp.RotateFlip(RotateFlipType.RotateNoneFlipY);
                uint texId = _gl.GenTexture();
                _gl.BindTexture(TextureTarget.Texture2D, texId);

                BitmapData data = bmp.LockBits(
                    new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height),
                    ImageLockMode.ReadOnly,
                    System.Drawing.Imaging.PixelFormat.Format32bppArgb);

                _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba,
                    (uint)bmp.Width, (uint)bmp.Height, 0,
                    Silk.NET.OpenGL.PixelFormat.Bgra, PixelType.UnsignedByte, (void*)data.Scan0);

                bmp.UnlockBits(data);

                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.Repeat);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.Repeat);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
                _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
                _gl.GenerateMipmap(TextureTarget.Texture2D);

                return texId;
            }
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
                    float[] verts = MeshData.LoadFromObjFile(obj.CustomObjPath);
                    customMesh = new MeshData(_gl, verts);
                    _customMeshes[obj.CustomObjPath] = customMesh;
                }
                return customMesh;
            }
            return _cubeMesh;
        }

        private void OnUpdate(double dt)
        {
            if (!IsPlaying) return;
            float deltaTime = (float)dt;

            Physics.Step(SceneObjects, deltaTime, _draggedObject);

            for (int i = 0; i < SceneObjects.Count; i++)
            {
                string err = PythonEngine.ExecuteUpdate(SceneObjects[i], deltaTime);
                if (err != null) OnScriptError?.Invoke(err);
            }
        }

        private void OnRender(double dt)
        {
            _gl.Viewport(0, 0, (uint)Math.Max(1, _window.Size.X), (uint)Math.Max(1, _window.Size.Y));
            _gl.ClearColor(0.055f, 0.055f, 0.075f, 1.0f);
            _gl.Clear((uint)(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));

            _shader.Use();
            _shader.SetVector3("lightPos", LightPosition);
            _shader.SetVector3("viewPos", CameraPosition);
            _shader.SetVector3("lightColor", new Vector3(1.0f, 0.98f, 1.0f));
            _shader.SetInt("uTexture", 0);

            var view = Matrix4x4.CreateLookAt(CameraPosition, CameraTarget, Vector3.UnitY);
            float aspect = (float)_window.Size.X / Math.Max(1, _window.Size.Y);
            var projection = Matrix4x4.CreatePerspectiveFieldOfView(CameraFov * (MathF.PI / 180f), aspect, 0.1f, 1000f);

            _shader.SetMatrix4("view", view);
            _shader.SetMatrix4("projection", projection);

            _gl.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
            _shader.SetBool("uIsUnlit", true);
            _shader.SetBool("uUseTexture", false);
            _shader.SetMatrix4("model", Matrix4x4.Identity);
            _shader.SetVector3("objectColor", new Vector3(0.22f, 0.20f, 0.30f));
            _gridMesh.Draw();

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
                    _gl.LineWidth(isHighlighted ? 4.5f : 2.2f);
                    Vector3 drawColor = isHighlighted ? new Vector3(1.0f, 1.0f, 1.0f) : handle.Color;
                    _shader.SetVector3("objectColor", drawColor);
                    handle.Mesh.Draw();
                }

                _gl.LineWidth(1.0f);
                _gl.Enable(EnableCap.DepthTest);
            }
        }

        private void OnClose()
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
        }
    }

    internal static class NativeMethods
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        private const int GWL_STYLE = -16;
        private const int WS_CHILD = 0x40000000;
        private const int WS_VISIBLE = 0x10000000;
        private const int WS_POPUP = unchecked((int)0x80000000);

        public static void EmbedWindow(IntPtr childHwnd, IntPtr parentHwnd, int width, int height)
        {
            int style = GetWindowLong(childHwnd, GWL_STYLE);
            style = (style & ~WS_POPUP) | WS_CHILD | WS_VISIBLE;
            SetWindowLong(childHwnd, GWL_STYLE, style);
            SetParent(childHwnd, parentHwnd);
            MoveWindow(childHwnd, 0, 0, width, height, true);
        }

        public static void ResizeWindow(IntPtr childHwnd, int width, int height)
        {
            MoveWindow(childHwnd, 0, 0, width, height, true);
        }
    }
}