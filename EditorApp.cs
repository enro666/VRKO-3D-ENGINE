using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using ImGuiNET;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.OpenGL.Extensions.ImGui;
using Silk.NET.Windowing;
using StbImageSharp;
using VRKO_3D_ENGINE.EngineCore;

namespace VRKO_3D_ENGINE
{
    internal sealed class EditorApp
    {
        private const float LeftWidth = 270, RightWidth = 350, TopHeight = 84, BottomHeight = 34, ConsoleHeight = 150;
        private const ImGuiWindowFlags PanelFlags =
            ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse;

        private readonly string _playFolder;       // doluysa oyun modu: arayuz yok, proje otomatik calisir
        private readonly bool _player;
        private string _playerError;

        public EditorApp(string playFolder = null)
        {
            _playFolder = playFolder;
            _player = playFolder != null;
        }

        private IWindow _window;
        private GL _gl;
        private IInputContext _input;
        private ImGuiController _imgui;
        private EmbeddedUnityViewport _viewport;
        private readonly FileBrowser _browser = new();
        private readonly Random _rng = new();

        private string _projectFolder;          // null: henuz kaydedilmedi
        private string _savedSnapshot = "";
        private string _status = "Hazir. Kisayollar: Ctrl+S kaydet, Ctrl+Z geri al, Ctrl+Y yinele, Ctrl+D cogalt, Delete sil, Bosluk Play, Esc Stop, Q W E R araclar, F odaklan.";
        private readonly EditorHistory _history = new();
        private SceneState _beforePlay;
        private double _historyTimer;
        private bool _showConsole = true;
        private int _consoleVersion;

        private float ConsoleH => _showConsole ? ConsoleHeight : 0f;

        private const string KeyboardExample =
            "import System.Numerics\n\nspeed = 6.0\njump = 8.0\n\ndef on_update(obj, dt):\n" +
            "    x = input.Axis('A', 'D') + input.Axis('Left', 'Right')\n" +
            "    z = input.Axis('W', 'S') + input.Axis('Up', 'Down')\n" +
            "    x = max(-1.0, min(1.0, x))\n" +
            "    z = max(-1.0, min(1.0, z))\n" +
            "    vy = obj.Velocity.Y\n" +
            "    if input.WasPressed('Space') and abs(vy) < 0.2:\n" +
            "        vy = jump\n" +
            "        audio.Play(obj)\n" +
            "        print('Zipladi!')\n" +
            "    obj.Velocity = System.Numerics.Vector3(x * speed, vy, z * speed)\n";
        private Action _pendingAction;          // kaydedilmemis degisiklik onayi bekleyen islem
        private bool _askDiscard, _showStart = true, _forceClose, _closed;
        private List<string> _recent = new();

        private static string ProjectsRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "VRKO_Projects");
        private static string RecentFile =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".vrko_recent.json");

        public void Run()
        {
            var options = WindowOptions.Default;
            options.Size = new Vector2D<int>(1400, 850);
            options.Title = _player ? Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "VRKO") : "VRKO 3D Engine";
            options.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core,
                OperatingSystem.IsMacOS() ? ContextFlags.ForwardCompatible : ContextFlags.Default, new APIVersion(3, 3));

            _window = Window.Create(options);
            _window.Load += OnLoad;
            _window.Update += dt => { if (!_closed) _viewport.Update(dt); };
            _window.Render += OnRender;
            _window.Closing += OnClosing;
            _window.Run();
            _window.Dispose();
        }

        private void OnLoad()
        {
            _gl = GL.GetApi(_window);
            _input = _window.CreateInput();

            string font = FindFont();
            _imgui = font != null
                ? new ImGuiController(_gl, _window, _input, new ImGuiFontConfig(font, 16, _ => TurkishGlyphRange()))
                : new ImGuiController(_gl, _window, _input);
            ApplyTheme();

            _viewport = new EmbeddedUnityViewport();
            _viewport.Initialize(_gl);
            _viewport.OnObjectSelected = obj => _status = "Secildi: " + obj.Name;
            _viewport.OnGizmoAxisChanged = (_, label) => _status = "Aktif eksen: " + label;
            _viewport.OnScriptError = err => { _status = err; _viewport.PythonEngine.Log.Add(err, ConsoleLevel.Error); };
            _savedSnapshot = ProjectFile.Snapshot(_viewport);
            ResetEditing();
            _viewport.PythonEngine.Audio.Initialize();
            if (_viewport.ShadowError != null) _viewport.PythonEngine.Log.Add(_viewport.ShadowError, ConsoleLevel.Error);

            LoadRecent();
            HookInput();
            if (_player) StartPlayer();
        }

        private void StartPlayer()
        {
            LoadProject(_playFolder);
            if (_status.StartsWith("Acilamadi")) _playerError = _status;
            _viewport.SelectedObject = null;
            _viewport.ShowEditorOverlays = false;
            StartPlaying();
        }

        private static string FindFont()
        {
            string[] candidates =
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"),
                "/System/Library/Fonts/Supplemental/Arial.ttf",
                "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
                "/usr/share/fonts/TTF/DejaVuSans.ttf",
                "/usr/share/fonts/dejavu-sans-fonts/DejaVuSans.ttf"
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        private static IntPtr _glyphRange;
        private static IntPtr TurkishGlyphRange()
        {
            if (_glyphRange == IntPtr.Zero)
            {
                short[] range = { 0x0020, 0x017F, 0 };   // Latin + Turkce karakterler
                _glyphRange = Marshal.AllocHGlobal(range.Length * sizeof(short));
                Marshal.Copy(range, 0, _glyphRange, range.Length);
            }
            return _glyphRange;
        }

        private static readonly Vector4 Violet = new Vector4(0.52f, 0.28f, 1.0f, 1f);
        private static readonly Vector4 Cyan = new Vector4(0.25f, 0.85f, 0.95f, 1f);

        private static void ApplyTheme()
        {
            ImGui.StyleColorsDark();
            var st = ImGui.GetStyle();
            st.WindowRounding = 10; st.ChildRounding = 8; st.FrameRounding = 8; st.PopupRounding = 10;
            st.GrabRounding = 8; st.ScrollbarRounding = 10; st.TabRounding = 8;
            st.WindowPadding = new Vector2(12, 10); st.FramePadding = new Vector2(10, 6);
            st.ItemSpacing = new Vector2(8, 7); st.ItemInnerSpacing = new Vector2(8, 6);
            st.WindowBorderSize = 1; st.FrameBorderSize = 0; st.GrabMinSize = 14; st.ScrollbarSize = 12;
            var c = st.Colors;
            c[(int)ImGuiCol.WindowBg] = new Vector4(0.065f, 0.058f, 0.10f, 1f);
            c[(int)ImGuiCol.PopupBg] = new Vector4(0.08f, 0.07f, 0.12f, 0.98f);
            c[(int)ImGuiCol.Border] = new Vector4(0.30f, 0.20f, 0.55f, 0.55f);
            c[(int)ImGuiCol.FrameBg] = new Vector4(0.115f, 0.10f, 0.17f, 1f);
            c[(int)ImGuiCol.FrameBgHovered] = new Vector4(0.17f, 0.13f, 0.27f, 1f);
            c[(int)ImGuiCol.FrameBgActive] = new Vector4(0.22f, 0.15f, 0.36f, 1f);
            c[(int)ImGuiCol.Button] = new Vector4(0.15f, 0.12f, 0.24f, 1f);
            c[(int)ImGuiCol.ButtonHovered] = new Vector4(0.30f, 0.18f, 0.55f, 1f);
            c[(int)ImGuiCol.ButtonActive] = Violet;
            c[(int)ImGuiCol.Header] = new Vector4(0.24f, 0.14f, 0.45f, 1f);
            c[(int)ImGuiCol.HeaderHovered] = new Vector4(0.34f, 0.20f, 0.62f, 1f);
            c[(int)ImGuiCol.HeaderActive] = Violet;
            c[(int)ImGuiCol.SliderGrab] = Cyan;
            c[(int)ImGuiCol.SliderGrabActive] = new Vector4(0.6f, 0.95f, 1f, 1f);
            c[(int)ImGuiCol.CheckMark] = Cyan;
            c[(int)ImGuiCol.Separator] = new Vector4(0.30f, 0.20f, 0.55f, 0.5f);
            c[(int)ImGuiCol.TitleBg] = new Vector4(0.10f, 0.07f, 0.18f, 1f);
            c[(int)ImGuiCol.TitleBgActive] = new Vector4(0.20f, 0.12f, 0.34f, 1f);
            c[(int)ImGuiCol.ScrollbarGrab] = new Vector4(0.30f, 0.20f, 0.55f, 1f);
            c[(int)ImGuiCol.TextSelectedBg] = new Vector4(0.52f, 0.28f, 1f, 0.45f);
        }

        // ---------- Ozel cizim parcalari ----------

        private bool Btn(string label, float w = 0f, bool active = false)
        {
            int h = label.IndexOf("##");
            string text = h >= 0 ? label.Substring(0, h) : label;
            var size = new Vector2(w > 0 ? w : ImGui.CalcTextSize(text).X + 26, 30);
            return DrawBtn(label, text, size, active, null);
        }

        private bool Btn(string label, Vector2 size)
        {
            int h = label.IndexOf("##");
            string text = h >= 0 ? label.Substring(0, h) : label;
            if (size.X <= 0) size.X = ImGui.GetContentRegionAvail().X;
            return DrawBtn(label, text, size, false, null);
        }

        // kind: 0 oynat, 1 durdur, 2 duraklat, 3 tek adim
        private bool IconBtn(string id, int kind, bool active, Vector4 color)
        {
            return DrawBtn("##" + id, null, new Vector2(40, 30), active, (kind, color));
        }

        private bool DrawBtn(string id, string text, Vector2 size, bool active, (int kind, Vector4 color)? icon)
        {
            var p = ImGui.GetCursorScreenPos();
            bool clicked = ImGui.InvisibleButton(id, size);
            bool hover = ImGui.IsItemHovered(), down = ImGui.IsItemActive();
            var dl = ImGui.GetWindowDrawList();
            var top = active ? new Vector4(0.62f, 0.38f, 1f, 1f) : down ? new Vector4(0.36f, 0.22f, 0.66f, 1f)
                    : hover ? new Vector4(0.27f, 0.19f, 0.46f, 1f) : new Vector4(0.17f, 0.14f, 0.27f, 1f);
            var bottom = active ? new Vector4(0.38f, 0.16f, 0.80f, 1f) : down ? new Vector4(0.24f, 0.14f, 0.46f, 1f)
                    : hover ? new Vector4(0.19f, 0.12f, 0.34f, 1f) : new Vector4(0.11f, 0.09f, 0.19f, 1f);
            uint ct = ImGui.GetColorU32(top), cb = ImGui.GetColorU32(bottom);
            dl.AddRectFilledMultiColor(p, p + size, ct, ct, cb, cb);
            // yuvarlak kose gorunumu icin kenar cizgisi
            var border = (active || hover) ? Cyan * new Vector4(1, 1, 1, active ? 0.9f : 0.55f) : new Vector4(0.45f, 0.30f, 0.80f, 0.35f);
            dl.AddRect(p, p + size, ImGui.GetColorU32(border), 8f);
            dl.AddLine(p + new Vector2(6, 1), p + new Vector2(size.X - 6, 1), ImGui.GetColorU32(new Vector4(1, 1, 1, 0.18f)));

            if (icon.HasValue)
            {
                var col = ImGui.GetColorU32(icon.Value.color);
                var m = p + size * 0.5f;
                switch (icon.Value.kind)
                {
                    case 0: dl.AddTriangleFilled(m + new Vector2(-6, -8), m + new Vector2(-6, 8), m + new Vector2(8, 0), col); break;
                    case 1: dl.AddRectFilled(m + new Vector2(-7, -7), m + new Vector2(7, 7), col, 2f); break;
                    case 2:
                        dl.AddRectFilled(m + new Vector2(-7, -8), m + new Vector2(-2, 8), col, 1f);
                        dl.AddRectFilled(m + new Vector2(2, -8), m + new Vector2(7, 8), col, 1f); break;
                    default:
                        dl.AddTriangleFilled(m + new Vector2(-8, -8), m + new Vector2(-8, 8), m + new Vector2(4, 0), col);
                        dl.AddRectFilled(m + new Vector2(5, -8), m + new Vector2(8, 8), col, 1f); break;
                }
            }
            else
            {
                var ts = ImGui.CalcTextSize(text);
                dl.AddText(p + (size - ts) * 0.5f, ImGui.GetColorU32(new Vector4(0.95f, 0.93f, 1f, 1f)), text);
            }
            return clicked;
        }

        private static void PanelTitle(string title)
        {
            var p = ImGui.GetCursorScreenPos();
            var dl = ImGui.GetWindowDrawList();
            dl.AddRectFilled(p, p + new Vector2(4, 18), ImGui.GetColorU32(Cyan), 2f);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 12);
            ImGui.TextColored(Cyan, title.ToUpperInvariant());
            ImGui.Spacing();
        }

        private static void Heading(string title)
        {
            ImGui.Spacing();
            ImGui.TextColored(Violet * 1.35f, title);
            var p = ImGui.GetCursorScreenPos();
            ImGui.GetWindowDrawList().AddLine(p, p + new Vector2(ImGui.GetContentRegionAvail().X, 0),
                ImGui.GetColorU32(new Vector4(0.45f, 0.30f, 0.80f, 0.5f)));
            ImGui.Spacing();
        }


        private bool OverView(Vector2 p) =>
            p.X >= _viewport.ViewOrigin.X && p.Y >= _viewport.ViewOrigin.Y &&
            p.X < _viewport.ViewOrigin.X + _viewport.ViewSize.X &&
            p.Y < _viewport.ViewOrigin.Y + _viewport.ViewSize.Y;

        private void HookInput()
        {
            foreach (var mouse in _input.Mice)
            {
                mouse.MouseDown += (m, btn) =>
                {
                    if (_player && btn == MouseButton.Left) return;
                    if (!ImGui.GetIO().WantCaptureMouse && OverView(m.Position))
                        _viewport.MouseDown(btn, m.Position - _viewport.ViewOrigin);
                };
                mouse.MouseUp += (_, btn) => _viewport.MouseUp(btn);
                mouse.MouseMove += (_, pos) =>
                    _viewport.MouseMove(pos - _viewport.ViewOrigin, !ImGui.GetIO().WantCaptureMouse && OverView(pos));
                mouse.Scroll += (m, wheel) =>
                {
                    if (!ImGui.GetIO().WantCaptureMouse && OverView(m.Position)) _viewport.Scroll(wheel.Y);
                };
            }

            foreach (var keyboard in _input.Keyboards)
            {
                keyboard.KeyDown += (k, key, _) =>
                {
                    if (_player)
                    {
                        if (key == Key.Escape) _window.Close();
                        else if (key == Key.F11)
                            _window.WindowState = _window.WindowState == WindowState.Fullscreen ? WindowState.Normal : WindowState.Fullscreen;
                        else _viewport.PythonEngine.Input.KeyDown(key);
                        return;
                    }
                    if (_browser.IsOpen || _showStart) return;
                    bool command = k.IsKeyPressed(Key.ControlLeft) || k.IsKeyPressed(Key.ControlRight) ||
                                   k.IsKeyPressed(Key.SuperLeft) || k.IsKeyPressed(Key.SuperRight);
                    bool shift = k.IsKeyPressed(Key.ShiftLeft) || k.IsKeyPressed(Key.ShiftRight);
                    if (_viewport.IsPlaying)
                    {
                        // Play sirasinda tuslar oyuna gider; yalnizca Esc ve Ctrl+S editore aittir.
                        if (key == Key.Escape) StopPlaying();
                        else if (command && key == Key.S) Save();
                        else if (!command && !ImGui.GetIO().WantTextInput) _viewport.PythonEngine.Input.KeyDown(key);
                        return;
                    }
                    if (command && key == Key.S) { Save(); return; }

                    // Metin kutusuna yazarken ya da onay penceresi acikken sahneye dokunma.
                    if (ImGui.GetIO().WantTextInput || _askDiscard || _viewport.IsOrbiting) return;
                    if (command && key == Key.N) Guard(NewProject);
                    else if (command && key == Key.O) AskOpen();
                    else if (command) { }
                    else if (key == Key.Q) _viewport.ActiveTool = GizmoToolMode.AllInOne;
                    else if (key == Key.W) _viewport.ActiveTool = GizmoToolMode.Move;
                    else if (key == Key.E) _viewport.ActiveTool = GizmoToolMode.Rotate;
                    else if (key == Key.R) _viewport.ActiveTool = GizmoToolMode.Scale;
                    else if (key == Key.Space) { if (_viewport.IsPlaying) StopPlaying(); else StartPlaying(); }
                    if (command && key == Key.Z) { if (shift) Redo(); else Undo(); }
                    else if (command && key == Key.Y) Redo();
                    else if (command && key == Key.D) DuplicateSelected();
                    else if (key == Key.Delete) DeleteSelected();
                    else if (key == Key.F) _viewport.FocusOnSelected();
                };
                keyboard.KeyUp += (_, key, _) => _viewport.PythonEngine.Input.KeyUp(key);
            }
        }

        private void OnRender(double dt)
        {
            if (_closed) return;

            _imgui.Update((float)dt);
            if (!_player && !_viewport.IsPlaying && _viewport.IsOrbiting && !ImGui.GetIO().WantTextInput && _input.Keyboards.Count > 0)
            {
                var kb = _input.Keyboards[0];
                var mv = Vector3.Zero;
                if (kb.IsKeyPressed(Key.W)) mv.Z += 1;
                if (kb.IsKeyPressed(Key.S)) mv.Z -= 1;
                if (kb.IsKeyPressed(Key.D)) mv.X += 1;
                if (kb.IsKeyPressed(Key.A)) mv.X -= 1;
                if (kb.IsKeyPressed(Key.E)) mv.Y += 1;
                if (kb.IsKeyPressed(Key.Q)) mv.Y -= 1;
                _viewport.FlyMove(mv, (float)dt, kb.IsKeyPressed(Key.ShiftLeft));
            }
            if (_player) { RenderPlayer(); return; }

            var size = _window.Size;
            var framebuffer = _window.FramebufferSize;
            _viewport.ViewOrigin = new Vector2(LeftWidth, TopHeight);
            _viewport.ViewSize = new Vector2(
                Math.Max(1, size.X - LeftWidth - RightWidth),
                Math.Max(1, size.Y - TopHeight - BottomHeight - ConsoleH));

            _gl.Viewport(0, 0, (uint)framebuffer.X, (uint)framebuffer.Y);
            _gl.ClearColor(0.055f, 0.055f, 0.075f, 1f);
            _gl.Clear((uint)(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));

            // HiDPI (Retina) ekranlarda framebuffer pencereden buyuktur.
            float sx = framebuffer.X / (float)Math.Max(1, size.X);
            float sy = framebuffer.Y / (float)Math.Max(1, size.Y);
            _viewport.Render(
                (int)(LeftWidth * sx), (int)((BottomHeight + ConsoleH) * sy),
                (uint)(_viewport.ViewSize.X * sx), (uint)(_viewport.ViewSize.Y * sy));

            DrawToolbar(size.X);
            DrawScenePanel(size.Y);
            DrawInspector(size.X, size.Y);
            DrawStatus(size.X, size.Y);
            DrawConsole(size.X, size.Y);
            DrawStartScreen();
            DrawDiscardDialog();
            _browser.Draw();
            TrackHistory(dt);

            _gl.Viewport(0, 0, (uint)framebuffer.X, (uint)framebuffer.Y);
            _imgui.Render();

            // Pencereyi kare tamamen cizildikten sonra kapat.
            if (_forceClose) _window.Close();
        }

        // Oyun modu: tum pencere 3D gorunumdur; yalnizca hata varsa ustte gosterilir.
        private void RenderPlayer()
        {
            var size = _window.Size;
            var framebuffer = _window.FramebufferSize;
            _viewport.ViewOrigin = Vector2.Zero;
            _viewport.ViewSize = new Vector2(Math.Max(1, size.X), Math.Max(1, size.Y));

            _gl.Viewport(0, 0, (uint)framebuffer.X, (uint)framebuffer.Y);
            _gl.ClearColor(0f, 0f, 0f, 1f);
            _gl.Clear((uint)(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit));
            _viewport.Render(0, 0, (uint)framebuffer.X, (uint)framebuffer.Y);

            string error = _playerError;
            var lines = _viewport.PythonEngine.Log.Lines;
            for (int i = lines.Count - 1; i >= 0 && error == null; i--)
                if (lines[i].Level == ConsoleLevel.Error) error = lines[i].Text;

            if (error != null)
            {
                Place("##playererror", 8, 8, Math.Max(200, size.X - 16), 70, ImGuiWindowFlags.NoTitleBar);
                ImGui.PushTextWrapPos(0f);
                ImGui.TextUnformatted(error);
                ImGui.PopTextWrapPos();
                ImGui.End();
            }

            _gl.Viewport(0, 0, (uint)framebuffer.X, (uint)framebuffer.Y);
            _imgui.Render();
        }

        // ---------- Disa aktarma ----------

        private void ExportGame(bool unity)
        {
            if (!unity && !ExportTools.CanExportPlayer(out string reason))
            {
                _status = reason;
                _viewport.PythonEngine.Log.Add(reason, ConsoleLevel.Error);
                return;
            }

            // Once kaydet; sonra hedef klasoru sor.
            Save(() => _browser.Open(
                unity ? "Unity paketinin kaydedileceği klasörü seçin:" : "Oyunun kaydedileceği klasörü seçin:",
                Directory.Exists(ProjectsRoot) ? ProjectsRoot : null, null, folder => RunExport(folder, unity)));
        }

        private void RunExport(string destRoot, bool unity)
        {
            try
            {
                string name = ExportTools.SafeName(Path.GetFileName(_projectFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
                string result = unity
                    ? ExportTools.ExportUnity(_projectFolder, destRoot, name)
                    : ExportTools.ExportPlayer(_projectFolder, destRoot, name);
                _status = "Dışa aktarıldı: " + result;
                _viewport.PythonEngine.Log.Add(_status);
            }
            catch (Exception ex)
            {
                _status = "Dışa aktarılamadı: " + ex.Message;
                _viewport.PythonEngine.Log.Add(_status, ConsoleLevel.Error);
            }
        }

        // ---------- Proje islemleri ----------

        private bool HasChanges => ProjectFile.Snapshot(_viewport) != _savedSnapshot;

        private void Guard(Action action)
        {
            StopPlaying();
            if (HasChanges) { _pendingAction = action; _askDiscard = true; }
            else action();
        }

        private void Save(Action then = null)
        {
            StopPlaying();
            if (_projectFolder == null) { SaveAs(then); return; }
            SaveTo(_projectFolder, then);
        }

        private void SaveAs(Action then = null)
        {
            StopPlaying();
            Directory.CreateDirectory(ProjectsRoot);
            _browser.Open("Projenin kaydedilecegi klasoru secin (yeni klasor icin Konum kutusuna adini yazin):",
                _projectFolder ?? ProjectsRoot, null, folder =>
                {
                    // Baska bir projenin uzerine yanlislikla yazma
                    if (folder != _projectFolder && File.Exists(Path.Combine(folder, ProjectFile.FileName)))
                    {
                        _status = "Bu klasorde baska bir proje var. Farkli bir klasor secin.";
                        return;
                    }
                    SaveTo(folder, then);
                });
        }

        private void SaveTo(string folder, Action then)
        {
            try
            {
                StopPlaying();
                    CommitHistory();
                ProjectFile.Save(folder, _viewport);
                _history.ReplaceCurrent(SceneState.Capture(_viewport));
                _projectFolder = Path.GetFullPath(folder);
                _savedSnapshot = ProjectFile.Snapshot(_viewport);
                Remember(_projectFolder);
                _status = "Kaydedildi: " + _projectFolder;
                then?.Invoke();
            }
            catch (Exception ex) { _status = "Kaydedilemedi: " + ex.Message; }
        }

        private void LoadProject(string folder)
        {
            try
            {
                var (data, objects, missing) = ProjectFile.Load(folder);
                _viewport.ReplaceScene(objects);
                _viewport.RebindHierarchy();
                _viewport.PythonEngine.Reset();
                if (Enum.TryParse(data.WorldMode, out WorldBoundaryMode mode)) _viewport.Physics.BoundaryMode = mode;
                var c = data.Camera;
                if (c?.Target?.Length == 3)
                    _viewport.SetCamera(c.Yaw, c.Pitch, c.Distance, new Vector3(c.Target[0], c.Target[1], c.Target[2]));

                ProjectFile.ApplyEnvironment(data.Settings, _viewport);
                _projectFolder = Path.GetFullPath(folder);
                _savedSnapshot = ProjectFile.Snapshot(_viewport);
                ResetEditing();
                _showStart = false;
                Remember(_projectFolder);
                _status = missing.Count > 0
                    ? "Acildi, eksik dosyalar: " + string.Join(", ", missing)
                    : "Acildi. Play'e basinca projedeki Python kodlari calisir; yalnizca guvendiginiz projeleri calistirin.";
            }
            catch (Exception ex) { _status = "Acilamadi: " + ex.Message; }
        }

        private void NewProject()
        {
            var fresh = new EmbeddedUnityViewport();
            _viewport.ReplaceScene(fresh.SceneObjects);
            _viewport.PythonEngine.Reset();
            _viewport.Physics.BoundaryMode = WorldBoundaryMode.InfiniteGround;
            _viewport.SetCamera(-90f, -22f, 12f, Vector3.Zero);
            _viewport.ResetEnvironment();
            _projectFolder = null;
            _savedSnapshot = ProjectFile.Snapshot(_viewport);
            ResetEditing();
            _showStart = false;
            _status = "Yeni proje.";
        }

        private void AskOpen() => Guard(() => _browser.Open("Acilacak project.vrko dosyasini secin:",
            Directory.Exists(ProjectsRoot) ? ProjectsRoot : null, new[] { ".vrko" },
            file =>
            {
                if (Path.GetFileName(file) != ProjectFile.FileName) _status = "Lutfen project.vrko adli dosyayi secin.";
                else LoadProject(Path.GetDirectoryName(file));
            }));

        private void LoadRecent()
        {
            try
            {
                if (File.Exists(RecentFile))
                    _recent = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(RecentFile)) ?? new();
            }
            catch { _recent = new(); }
        }

        private void Remember(string folder)
        {
            if (_player) return;
            _recent.Remove(folder);
            _recent.Insert(0, folder);
            if (_recent.Count > 8) _recent.RemoveRange(8, _recent.Count - 8);
            try { File.WriteAllText(RecentFile, JsonSerializer.Serialize(_recent)); } catch { }
        }

        private void OnClosing()
        {
            if (_player) { _closed = true; return; }
            if (!_forceClose)
            {
                StopPlaying();
                }
            if (!_forceClose && HasChanges)
            {
                _window.IsClosing = false;
                _pendingAction = () => _forceClose = true;
                _askDiscard = true;
                _showStart = false;
                return;
            }
            // Kaynaklar burada serbest birakilmaz: pencere dongusu hala onlari kullanabilir
            // (0xc0000005 cokmesi). Surec kapanirken isletim sistemi hepsini geri alir.
            _closed = true;
        }

        // ---------- Play / Stop, geri alma, duzenleme ----------

        private void StartPlaying()
        {
            if (_viewport.IsPlaying) return;
            CommitHistory();
            _beforePlay = SceneState.Capture(_viewport);
            _viewport.PythonEngine.Input.Clear();
            _viewport.PythonEngine.Audio.StopAll();
            _viewport.Physics.ResetContacts();
            _viewport.IsPlaying = true;
            foreach (var sounding in _viewport.SceneObjects)
                if (sounding.SoundAutoPlay) _viewport.PythonEngine.Audio.Play(sounding);
            _viewport.PythonEngine.Log.Add("Play başladı. Durdurmak için Esc.");
        }

        private void StopPlaying()
        {
            if (!_viewport.IsPlaying) return;
            _viewport.IsPlaying = false;
            _viewport.Paused = false;
            _viewport.PythonEngine.Input.Clear();
            _viewport.PythonEngine.Audio.StopAll();
            _viewport.PythonEngine.Reset();
            _viewport.PythonEngine.Log.Add("Stop: sahne Play öncesine döndü.");
            // Play sirasinda uygulanan kodlar kaybolmasin.
            if (_beforePlay != null) Restore(_beforePlay, keepScripts: true);
            _beforePlay = null;
            _status = "Durduruldu. Sahne Play öncesine döndü.";
        }

        private void Restore(SceneState state, bool keepScripts)
        {
            var selected = _viewport.SelectedObject;
            _viewport.SceneObjects.Clear();
            foreach (var (target, copy) in state.Objects)
            {
                uint loadedId = target.TextureId;
                string loadedPath = target.TexturePath;
                bool pending = target.TextureNeedsUpload;
                string script = target.PythonScript;

                target.CopyFrom(copy);
                if (keepScripts) target.PythonScript = script;

                target.TextureId = loadedId;
                if (target.TexturePath == null)
                {
                    if (loadedId != 0) _gl.DeleteTexture(loadedId);
                    target.TextureId = 0;
                    target.TextureNeedsUpload = false;
                }
                else target.TextureNeedsUpload = pending || loadedId == 0 || loadedPath != target.TexturePath;

                _viewport.SceneObjects.Add(target);
            }

            _viewport.SelectedObject =
                _viewport.SceneObjects.Contains(selected) ? selected :
                _viewport.SceneObjects.Contains(state.Selected) ? state.Selected :
                _viewport.SceneObjects.FirstOrDefault();
            _viewport.RebindHierarchy();
        }

        private void ResetEditing()
        {
            _viewport.PythonEngine.Audio.StopAll();
            _beforePlay = null;
            _history.Reset(SceneState.Capture(_viewport));
        }

        private void CommitHistory()
        {
            if (!_viewport.IsPlaying) _history.Commit(_viewport);
        }

        // Surukleme ya da yazma bitince degisikligi tek adim olarak kaydet.
        private void TrackHistory(double dt)
        {
            _historyTimer += dt;
            if (_historyTimer < 0.2) return;
            if (ImGui.IsAnyItemActive() || _input.Mice.Any(m => m.IsButtonPressed(MouseButton.Left))) return;
            _historyTimer = 0;
            CommitHistory();
        }

        private void Undo() => StepHistory(undo: true);
        private void Redo() => StepHistory(undo: false);

        private void StepHistory(bool undo)
        {
            if (_viewport.IsPlaying) { _status = "Geri almak için önce Stop'a basın."; return; }
            if (_input.Mice.Any(m => m.IsButtonPressed(MouseButton.Left)) && !ImGui.GetIO().WantCaptureMouse) return;

            CommitHistory();
            var state = undo ? _history.Undo() : _history.Redo();
            if (state == null) { _status = undo ? "Geri alınacak işlem yok." : "Yinelenecek işlem yok."; return; }

            _viewport.Physics.BoundaryMode = state.WorldMode;
            state.ApplyEnvironment(_viewport);
            Restore(state, keepScripts: false);
            _status = undo ? "Geri alındı." : "Yinelendi.";
        }

        private void DeleteSelected()
        {
            var selected = _viewport.SelectedObject;
            if (selected == null || selected.Name == "Zemin Platformu") return;

            CommitHistory();
            foreach (var child in _viewport.SceneObjects)
                if (child.ParentId == selected.Id) child.ParentId = null;   // alt nesneler bagimsiz kalir
            _viewport.SceneObjects.Remove(selected);
            _viewport.SelectedObject = _viewport.SceneObjects.FirstOrDefault();
            CommitHistory();
            _status = selected.Name + " silindi.";
        }

        private void DuplicateSelected()
        {
            var selected = _viewport.SelectedObject;
            if (selected == null || selected.Name == "Zemin Platformu") return;

            CommitHistory();
            var copy = selected.Clone();
            copy.Name = selected.Name + " (kopya)";
            copy.Position += new Vector3(selected.Scale.X + 0.3f, 0f, 0f);
            copy.Velocity = Vector3.Zero;
            copy.Id = Guid.NewGuid().ToString("N");
            copy.TextureId = 0;                                   // her nesnenin kendi dokusu olur
            copy.TextureNeedsUpload = copy.TexturePath != null;
            Insert(copy);
            CommitHistory();
            _status = copy.Name + " oluşturuldu.";
        }

        // ---------- Arayuz ----------

        private static void Place(string title, float x, float y, float w, float h, ImGuiWindowFlags extra = 0)
        {
            ImGui.SetNextWindowPos(new Vector2(x, y));
            ImGui.SetNextWindowSize(new Vector2(w, Math.Max(1, h)));
            ImGui.Begin(title, PanelFlags | extra);
        }

        private bool Toggle(string label, bool active) => Btn(label, 0f, active);

        private void DrawToolbar(float width)
        {
            Place("##toolbar", 0, 0, width, TopHeight, ImGuiWindowFlags.NoTitleBar);

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Cyan, "VRKO");
            ImGui.SameLine(); ImGui.TextColored(Violet * 1.3f, "3D ENGINE");
            ImGui.SameLine(0, 18);
            if (Btn("Yeni")) Guard(NewProject);
            ImGui.SameLine(); if (Btn("Aç")) AskOpen();
            ImGui.SameLine(); if (Btn("Kaydet")) Save();
            ImGui.SameLine(); if (Btn("Farklı Kaydet")) SaveAs();
            ImGui.SameLine(0, 18); if (Btn("Geri al")) Undo();
            ImGui.SameLine(); if (Btn("Yinele")) Redo();
            ImGui.SameLine(0, 18); if (Btn("Oyunu dışa aktar")) ExportGame(false);
            ImGui.SameLine(); if (Btn("Unity'e aktar")) ExportGame(true);
            ImGui.SameLine(0, 18); ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(_projectFolder ?? "(kaydedilmemiş proje)");

            bool playing = _viewport.IsPlaying;
            if (IconBtn("play", playing ? 1 : 0, playing, playing ? new Vector4(1f, 0.55f, 0.6f, 1f) : new Vector4(0.5f, 1f, 0.6f, 1f)))
            {
                if (playing) StopPlaying(); else StartPlaying();
            }
            ImGui.SameLine();
            if (IconBtn("pause", 2, _viewport.Paused, Cyan) && playing) _viewport.Paused = !_viewport.Paused;
            ImGui.SameLine();
            if (IconBtn("step", 3, false, Cyan) && playing) { _viewport.Paused = true; _viewport.StepFrame(); }
            ImGui.SameLine();
            ImGui.SetNextItemWidth(110);
            float ts = _viewport.TimeScale;
            if (ImGui.SliderFloat("##timescale", ref ts, 0.1f, 3f, "Hız %.1fx")) _viewport.TimeScale = ts;

            ImGui.SameLine(0, 18);
            var tools = new[]
            {
                ("Tümü", GizmoToolMode.AllInOne), ("Taşı", GizmoToolMode.Move),
                ("Döndür", GizmoToolMode.Rotate), ("Boyut", GizmoToolMode.Scale)
            };
            bool first = true;
            foreach (var (label, mode) in tools)
            {
                if (!first) ImGui.SameLine(0, 4);
                first = false;
                if (Toggle(label, _viewport.ActiveTool == mode)) _viewport.ActiveTool = mode;
            }

            ImGui.SameLine(0, 18);
            if (Toggle("Izgara yakalama", _viewport.SnapEnabled)) _viewport.SnapEnabled = !_viewport.SnapEnabled;

            ImGui.SameLine();
            ImGui.SetNextItemWidth(150);
            string[] worlds = { "Sonsuz zemin", "Sınırlı arena", "Zeminsiz uzay" };
            int world = (int)_viewport.Physics.BoundaryMode;
            if (ImGui.Combo("##world", ref world, worlds, worlds.Length))
                _viewport.Physics.BoundaryMode = (WorldBoundaryMode)world;

            ImGui.SameLine(); if (Btn("Odaklan (F)")) _viewport.FocusOnSelected();
            ImGui.SameLine();
            if (Toggle("Tel kafes", _viewport.WireframeMode)) _viewport.WireframeMode = !_viewport.WireframeMode;
            ImGui.SameLine();
            if (Toggle("Konsol", _showConsole)) _showConsole = !_showConsole;

            ImGui.End();
        }

        private void DrawScenePanel(float height)
        {
            Place("Sahne", 0, TopHeight, LeftWidth, height - TopHeight - BottomHeight, ImGuiWindowFlags.NoTitleBar);
            PanelTitle("Sahne");

            var order = _viewport.GetHierarchyOrder();
            for (int i = 0; i < order.Count; i++)
            {
                var (obj, depth) = order[i];
                ImGui.PushID(i);
                if (depth > 0) ImGui.Indent(16f * depth);
                var dotPos = ImGui.GetCursorScreenPos();
                if (ImGui.Selectable("      " + obj.Name + "##item", obj == _viewport.SelectedObject))
                    _viewport.SelectedObject = obj;
                ImGui.GetWindowDrawList().AddCircleFilled(dotPos + new Vector2(14, 10), 5f,
                    ImGui.GetColorU32(new Vector4(obj.Color.X, obj.Color.Y, obj.Color.Z, 1f)));
                if (depth > 0) ImGui.Unindent(16f * depth);
                ImGui.PopID();
            }

            ImGui.Separator();
            const float half = 120f;
            if (Btn("+ Küp", half)) Add(ShapeType.Cube, "Küp");
            ImGui.SameLine(); if (Btn("+ Piramit", half)) Add(ShapeType.Pyramid, "Piramit");
            if (Btn("+ Küre", half)) Add(ShapeType.Sphere, "Küre");
            ImGui.SameLine(); if (Btn("+ Silindir", half)) Add(ShapeType.Cylinder, "Silindir");
            if (Btn("+ Koni", half)) Add(ShapeType.Cone, "Koni");

            var images = new[] { ".png", ".jpg", ".jpeg", ".bmp" };
            if (Btn("Görsel kartı ekle"))
                _browser.Open("Görsel seçin:", _projectFolder, images, AddImageCard);
            if (Btn("Seçiliye görsel kapla") && _viewport.SelectedObject != null)
            {
                var target = _viewport.SelectedObject;
                _browser.Open("Görsel seçin:", _projectFolder, images, file =>
                {
                    target.TexturePath = file;
                    target.TextureNeedsUpload = true;
                    target.Color = Vector3.One;
                });
            }
            if (Btn("3D model yükle (.obj .glb .gltf)"))
                _browser.Open("Model dosyası seçin (.obj, .glb, .gltf):", _projectFolder, new[] { ".obj", ".glb", ".gltf" }, file => Insert(new SceneObject
                {
                    Name = "Model: " + Path.GetFileNameWithoutExtension(file),
                    Shape = ShapeType.CustomObjModel,
                    CustomObjPath = file,
                    Position = new Vector3(0f, 1.5f, 0f),
                    Scale = new Vector3(2f),
                    Color = new Vector3(0.35f, 0.78f, 0.95f),
                    UseGravity = true,
                    Mass = 2.5f,
                    Restitution = 0.5f
                }));

            if (Btn("Çoğalt (Ctrl+D)")) DuplicateSelected();
            if (Btn("Sil (Delete)")) DeleteSelected();

            ImGui.End();
        }

        private void Add(ShapeType shape, string name) => Insert(new SceneObject
        {
            Name = $"{name} #{_viewport.SceneObjects.Count + 1}",
            Shape = shape,
            Position = new Vector3((float)(_rng.NextDouble() * 2 - 1), 2.5f, 0f),
            UseGravity = true,
            Mass = 1.5f,
            Restitution = 0.65f,
            Color = new Vector3((float)_rng.NextDouble() * 0.6f + 0.3f, (float)_rng.NextDouble() * 0.6f + 0.3f, 0.95f)
        });

        private void AddImageCard(string file)
        {
            float aspect = 1f;
            try
            {
                using var stream = File.OpenRead(file);
                var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
                aspect = image.Width / (float)Math.Max(1, image.Height);
            }
            catch (Exception ex) { _status = "Görsel okunamadı: " + ex.Message; return; }

            Insert(new SceneObject
            {
                Name = "Görsel: " + Path.GetFileNameWithoutExtension(file),
                Shape = ShapeType.ImageCard2_5D,
                TexturePath = file,
                TextureNeedsUpload = true,
                Position = new Vector3(0f, 1.5f, 0f),
                Scale = new Vector3(2.2f * aspect, 2.2f, 0.25f),
                UseGravity = true,
                Mass = 1.2f,
                Restitution = 0.6f
            });
        }

        private void Insert(SceneObject obj)
        {
            _viewport.SceneObjects.Add(obj);
            _viewport.SelectedObject = obj;
        }

        private void DrawInspector(float width, float height)
        {
            Place("Özellikler", width - RightWidth, TopHeight, RightWidth, height - TopHeight - BottomHeight, ImGuiWindowFlags.NoTitleBar);
            PanelTitle("Özellikler");

            if (ImGui.CollapsingHeader("Işık ve kamera"))
            {
                Vector3 lightPos = _viewport.LightPosition, lightColor = _viewport.LightColor, background = _viewport.BackgroundColor;
                float fov = _viewport.CameraFov;
                if (ImGui.DragFloat3("Işık konumu", ref lightPos, 0.2f)) _viewport.LightPosition = lightPos;
                if (ImGui.ColorEdit3("Işık rengi", ref lightColor)) _viewport.LightColor = lightColor;
                if (ImGui.ColorEdit3("Arka plan", ref background)) _viewport.BackgroundColor = background;
                if (ImGui.SliderFloat("Görüş açısı", ref fov, 20f, 110f)) _viewport.CameraFov = fov;
                bool shadows = _viewport.ShadowsEnabled;
                float softness = _viewport.ShadowSoftness;
                if (ImGui.Checkbox("Gölgeler", ref shadows)) _viewport.ShadowsEnabled = shadows;
                if (ImGui.SliderFloat("Gölge yumuşaklığı", ref softness, 0.5f, 3f)) _viewport.ShadowSoftness = softness;
                if (Btn("Kamerayı sıfırla")) _viewport.SetCamera(-90f, -22f, 12f, Vector3.Zero);
                ImGui.SameLine();
                if (Btn("Işığı sıfırla")) _viewport.ResetEnvironment();
            }

            var obj = _viewport.SelectedObject;
            if (obj == null) { ImGui.TextUnformatted("Bir nesne seçin."); ImGui.End(); return; }

            if (obj.Name == "Zemin Platformu") ImGui.TextUnformatted(obj.Name);
            else
            {
                string name = obj.Name ?? "";
                if (ImGui.InputText("Ad", ref name, 128) && !string.IsNullOrWhiteSpace(name) && name != "Zemin Platformu")
                    obj.Name = name;
            }

            Vector3 position = obj.Position, rotation = obj.Rotation, scale = obj.Scale, color = obj.Color;
            if (ImGui.DragFloat3("Konum", ref position, 0.05f)) { obj.Position = position; obj.Velocity = Vector3.Zero; }
            if (ImGui.DragFloat3("Dönüş", ref rotation, 1f)) obj.Rotation = rotation;
            if (ImGui.DragFloat3("Boyut", ref scale, 0.05f)) obj.Scale = Vector3.Max(new Vector3(0.05f), scale);
            if (ImGui.ColorEdit3("Renk", ref color)) obj.Color = color;

            if (obj.Name != "Zemin Platformu")
            {
                Heading("Hiyerarşi");
                var parentObj = _viewport.FindObject(obj.ParentId);
                if (ImGui.BeginCombo("Üst nesne", parentObj != null ? parentObj.Name : "(yok)"))
                {
                    if (ImGui.Selectable("(yok)", parentObj == null))
                    {
                        _viewport.SetParent(obj, null);
                        _status = obj.Name + " artık bağımsız.";
                    }
                    foreach (var candidate in _viewport.SceneObjects)
                    {
                        if (candidate == obj || _viewport.IsAncestor(obj, candidate)) continue;
                        ImGui.PushID(candidate.Id);
                        if (ImGui.Selectable(candidate.Name, candidate == parentObj) && _viewport.SetParent(obj, candidate))
                            _status = obj.Name + ", " + candidate.Name + " nesnesine bağlandı.";
                        ImGui.PopID();
                    }
                    ImGui.EndCombo();
                }
                if (obj.ParentId != null) ImGui.TextUnformatted("Alt nesne: üstünü izler, fiziğe katılmaz.");
            }

            Heading("Fizik");
            float mass = obj.Mass, rest = obj.Restitution, friction = obj.Friction;
            if (ImGui.SliderFloat("Kütle", ref mass, 0.1f, 20f)) obj.Mass = Math.Max(0.1f, mass);
            if (ImGui.SliderFloat("Sekme", ref rest, 0f, 1.2f)) obj.Restitution = rest;
            if (ImGui.SliderFloat("Sürtünme", ref friction, 0f, 1f)) obj.Friction = friction;
            bool gravity = obj.UseGravity, isStatic = obj.IsStatic;
            if (ImGui.Checkbox("Yerçekimi", ref gravity)) obj.UseGravity = gravity;
            if (ImGui.Checkbox("Sabit nesne", ref isStatic)) obj.IsStatic = isStatic;
            bool trig = obj.IsTrigger;
            if (ImGui.Checkbox("Tetikleyici (çarpmaz, yalnızca on_collision)", ref trig)) obj.IsTrigger = trig;
            if (Btn("Zıplat")) Push(obj, new Vector3(0f, 15f, 0f));
            ImGui.SameLine(); if (Btn("Sola it")) Push(obj, new Vector3(-12f, 2f, 0f));
            ImGui.SameLine(); if (Btn("Sağa it")) Push(obj, new Vector3(12f, 2f, 0f));

            Heading("Ses (.wav)");
            ImGui.TextUnformatted(string.IsNullOrEmpty(obj.SoundPath) ? "(ses yok)" : Path.GetFileName(obj.SoundPath));
            if (Btn("Ses seç"))
            {
                var soundTarget = obj;
                _browser.Open("WAV dosyası seçin:", _projectFolder, new[] { ".wav" }, file => soundTarget.SoundPath = file);
            }
            ImGui.SameLine(); if (Btn("Kaldır")) { _viewport.PythonEngine.Audio.Stop(obj); obj.SoundPath = null; }
            ImGui.SameLine(); if (Btn("Dinle")) _viewport.PythonEngine.Audio.Play(obj);
            ImGui.SameLine(); if (Btn("Durdur")) _viewport.PythonEngine.Audio.Stop(obj);
            bool soundLoop = obj.SoundLoop, soundAuto = obj.SoundAutoPlay;
            float soundVolume = obj.SoundVolume;
            if (ImGui.Checkbox("Döngü", ref soundLoop)) obj.SoundLoop = soundLoop;
            ImGui.SameLine(); if (ImGui.Checkbox("Play'de başlat", ref soundAuto)) obj.SoundAutoPlay = soundAuto;
            if (ImGui.SliderFloat("Ses seviyesi", ref soundVolume, 0f, 1f))
            {
                obj.SoundVolume = soundVolume;
                _viewport.PythonEngine.Audio.SetVolume(obj, soundVolume);
            }

            Heading("Python (yazdıkça otomatik kaydedilir)");

            // Kod dogrudan nesneye yazilir; "uygula" adimi yoktur, bu yuzden hicbir sey kaybolmaz.
            ImGui.PushID(RuntimeHelpers.GetHashCode(obj));
            if (Btn("Döndürme örneği"))
                obj.PythonScript = "import System.Numerics\n\ndef on_update(obj, dt):\n    r = obj.Rotation\n    obj.Rotation = System.Numerics.Vector3(r.X, r.Y + 60.0 * dt, r.Z)\n";
            ImGui.SameLine();
            if (Btn("Yüzme örneği"))
                obj.PythonScript = "import System.Numerics\nimport math\n\n_time = 0.0\ndef on_update(obj, dt):\n    global _time\n    _time += dt\n    y = 1.5 + math.sin(_time * 3.0) * 0.8\n    obj.Position = System.Numerics.Vector3(obj.Position.X, y, obj.Position.Z)\n";

            if (Btn("Klavye örneği (WASD + Boşluk)"))
                obj.PythonScript = KeyboardExample;
            ImGui.PushTextWrapPos(0f);
            ImGui.TextUnformatted("def on_collision(obj, other): temas başlayınca çağrılır.");
            ImGui.TextUnformatted("input.IsDown(\"W\")  input.WasPressed(\"Space\")  input.Axis(\"A\", \"D\")  print(...). Play sırasında Esc durdurur.");
            ImGui.PopTextWrapPos();

            string code = obj.PythonScript ?? "";
            if (ImGui.InputTextMultiline("##script", ref code, 16384, new Vector2(-1, 190), ImGuiInputTextFlags.AllowTabInput))
                obj.PythonScript = code;
            ImGui.PopID();

            ImGui.End();
        }

        private void Push(SceneObject obj, Vector3 force)
        {
            StartPlaying();
            obj.AddForce(force);
        }

        private void DrawStatus(float width, float height)
        {
            Place("##status", 0, height - BottomHeight, width, BottomHeight, ImGuiWindowFlags.NoTitleBar);
            ImGui.TextColored(Cyan, ">");
            ImGui.SameLine();
            ImGui.TextUnformatted(_status);
            ImGui.End();
        }

        private void DrawConsole(float width, float height)
        {
            if (!_showConsole) return;
            var log = _viewport.PythonEngine.Log;

            Place("Konsol", LeftWidth, height - BottomHeight - ConsoleHeight,
                Math.Max(1, width - LeftWidth - RightWidth), ConsoleHeight);
            if (Btn("Temizle")) log.Clear();
            ImGui.SameLine();
            ImGui.TextUnformatted("print() çıktıları ve Python hataları burada görünür.");

            ImGui.BeginChild("##consolelog", new Vector2(0, 0));
            ImGui.PushTextWrapPos(0f);
            foreach (var line in log.Lines)
            {
                bool error = line.Level == ConsoleLevel.Error;
                if (error) ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.45f, 0.45f, 1f));
                ImGui.TextUnformatted(line.Text);
                if (error) ImGui.PopStyleColor();
            }
            ImGui.PopTextWrapPos();
            if (_consoleVersion != log.Version)
            {
                _consoleVersion = log.Version;
                ImGui.SetScrollHereY(1f);
            }
            ImGui.EndChild();
            ImGui.End();
        }

        private void DrawStartScreen()
        {
            if (!_showStart || _browser.IsOpen || _askDiscard) return;
            ImGui.SetNextWindowPos(ImGui.GetIO().DisplaySize * 0.5f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
            ImGui.SetNextWindowSize(new Vector2(520, 360));
            ImGui.SetNextWindowFocus();
            ImGui.Begin("VRKO 3D Engine - Başlangıç", PanelFlags);

            if (Btn("Yeni proje", new Vector2(-1, 36))) NewProject();
            if (Btn("Proje aç", new Vector2(-1, 36))) AskOpen();

            Heading("Son projeler");
            foreach (var folder in _recent.ToList())
                if (Btn(folder + "##recent")) Guard(() => LoadProject(folder));

            ImGui.Spacing();
            ImGui.TextWrapped(_status);
            ImGui.End();
        }

        private void DrawDiscardDialog()
        {
            if (_browser.IsOpen) return;
            if (_askDiscard) ImGui.OpenPopup("Kaydedilmemis degisiklikler");
            if (!ImGui.BeginPopupModal("Kaydedilmemis degisiklikler")) return;

            ImGui.TextUnformatted("Kaydedilmemiş değişiklikler var.");
            Action next = null;
            bool save = false, close = false;
            if (Btn("Kaydet")) { next = _pendingAction; save = close = true; }
            ImGui.SameLine(); if (Btn("Kaydetmeden devam")) { next = _pendingAction; close = true; }
            ImGui.SameLine(); if (Btn("Vazgeç")) close = true;

            if (close)
            {
                _askDiscard = false;
                _pendingAction = null;
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();

            if (save) Save(next);
            else next?.Invoke();
        }
    }
}
