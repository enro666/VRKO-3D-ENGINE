using System;
using System.Drawing;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Windows.Forms;
using VRKO_3D_ENGINE.EngineCore;

namespace VRKO_3D_ENGINE
{
    public partial class EditorForm : Form
    {
        private readonly string _projectPath;
        private readonly EmbeddedUnityViewport _viewport;
        private SceneObject _selectedObject;
        private readonly Random _rng = new Random();

        private readonly Color bgDark = Color.FromArgb(14, 14, 20);
        private readonly Color panelDark = Color.FromArgb(20, 18, 28);
        private readonly Color cardDark = Color.FromArgb(28, 25, 38);
        private readonly Color primaryPurple = Color.FromArgb(138, 66, 245);
        private readonly Color activeGreen = Color.FromArgb(40, 170, 100);
        private readonly Color textPrimary = Color.FromArgb(245, 243, 255);
        private readonly Color textMuted = Color.FromArgb(155, 148, 175);

        private Panel _centerViewportHost;
        private TreeView _treeView;
        private TextBox _txtName;
        private TextBox _txtPosX, _txtPosY, _txtPosZ;
        private TextBox _txtRotX, _txtRotY, _txtRotZ;
        private TextBox _txtScaleX, _txtScaleY, _txtScaleZ;
        private TextBox _txtMass, _txtRestitution, _txtFriction;
        private ComboBox _cmbWorldMode;
        private CheckBox _chkGravity, _chkStatic, _chkWireframe;
        private RichTextBox _txtPythonEditor;
        private Label _lblConsole;
        private Label _lblAssetInfo;

        private Button _btnToolAll, _btnToolMove, _btnToolRotate, _btnToolScale;
        private Button _btnPlayStop;

        public EditorForm(string projectPath)
        {
            _projectPath = projectPath;
            _viewport = new EmbeddedUnityViewport();
            _selectedObject = _viewport.SceneObjects[0];

            _viewport.OnObjectSelected = (obj) => {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke((MethodInvoker)(() => {
                        _selectedObject = obj;
                        LoadObjectProperties();
                        _lblConsole.Text = $"🎯 Seçildi: {obj.Name} — İstediğiniz gibi ismini değiştirebilir ve Python kodunu üretebilirsiniz!";
                    }));
                }
            };

            _viewport.OnObjectTransformed = (obj) => {
                if (this.IsHandleCreated && !this.IsDisposed)
                {
                    this.BeginInvoke((MethodInvoker)(() => UpdateTransformBoxesOnly(obj)));
                }
            };

            _viewport.OnGizmoAxisChanged = (axisId, axisLabel) => {
                if (this.IsHandleCreated && !this.IsDisposed && !string.IsNullOrEmpty(axisLabel))
                {
                    this.BeginInvoke((MethodInvoker)(() => {
                        _lblConsole.Text = $"🧭 Aktif Eksen: {axisLabel} (Sol tık basılı tutarak sürükleyin)";
                    }));
                }
            };

            _viewport.OnScriptError = (err) => {
                if (_lblConsole != null && !_lblConsole.IsDisposed)
                    _lblConsole.BeginInvoke((MethodInvoker)(() => _lblConsole.Text = "⚠ " + err));
            };

            this.Text = "VRKO 3D ENGINE - İsim Değiştirme & Python Kod Üreteci Studio (" + _projectPath + ")";
            this.WindowState = FormWindowState.Maximized;
            this.BackColor = bgDark;

            BuildEditorLayout();
        }

        private void BuildEditorLayout()
        {
            this.Controls.Clear();

            Panel header = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = panelDark };
            Label logo = new Label { Text = "⬡ VRKO STUDIO", Font = new Font("Segoe UI", 12F, FontStyle.Bold), ForeColor = textPrimary, AutoSize = true, Location = new Point(14, 15) };
            header.Controls.Add(logo);

            _btnToolAll    = CreateToolBtn("✦ Tüm Oklar", 155, GizmoToolMode.AllInOne);
            _btnToolMove   = CreateToolBtn("✥ 10 Yön Oku", 265, GizmoToolMode.Move);
            _btnToolRotate = CreateToolBtn("↻ Eksen Dönme", 380, GizmoToolMode.Rotate);
            _btnToolScale  = CreateToolBtn("⤢ Büyüt/Küçült", 500, GizmoToolMode.Scale);
            HighlightActiveTool(GizmoToolMode.AllInOne);

            header.Controls.Add(_btnToolAll);
            header.Controls.Add(_btnToolMove);
            header.Controls.Add(_btnToolRotate);
            header.Controls.Add(_btnToolScale);

            _btnPlayStop = new Button
            {
                Text = "▶ PLAY (Fiziği Başlat)",
                Location = new Point(628, 10),
                Width = 175,
                Height = 34,
                BackColor = activeGreen,
                ForeColor = textPrimary,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            _btnPlayStop.FlatAppearance.BorderSize = 0;
            _btnPlayStop.Click += (s, e) => {
                _viewport.IsPlaying = !_viewport.IsPlaying;
                if (_viewport.IsPlaying)
                {
                    _btnPlayStop.Text = "⏹ STOP (Düzenleme Modu)";
                    _btnPlayStop.BackColor = Color.FromArgb(200, 60, 75);
                    _lblConsole.Text = "▶ PLAY MODU: Python betikleri ve fizik canlı çalışıyor!";
                }
                else
                {
                    _btnPlayStop.Text = "▶ PLAY (Fiziği Başlat)";
                    _btnPlayStop.BackColor = activeGreen;
                    _lblConsole.Text = "⏸ DÜZENLEME MODU: Nesne adını değiştirebilir ve otomatik Python kodu üretebilirsiniz.";
                }
            };
            header.Controls.Add(_btnPlayStop);

            Label lblWorld = new Label { Text = "Zemin / Alan:", ForeColor = textMuted, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), Location = new Point(815, 18), AutoSize = true };
            _cmbWorldMode = new ComboBox
            {
                Location = new Point(895, 14),
                Width = 200,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = cardDark,
                ForeColor = textPrimary,
                Font = new Font("Segoe UI", 9F)
            };
            _cmbWorldMode.Items.AddRange(new object[] {
                "Sonsuz Zemin (Sınırsız)",
                "Sınırlı Arena (Duvarlı)",
                "Sınırsız Uzay (Zeminsiz)"
            });
            _cmbWorldMode.SelectedIndex = 0;
            _cmbWorldMode.SelectedIndexChanged += (s, e) => {
                _viewport.Physics.BoundaryMode = (WorldBoundaryMode)_cmbWorldMode.SelectedIndex;
                _lblConsole.Text = $"🌍 Zemin modu: {_cmbWorldMode.SelectedItem}";
            };
            header.Controls.Add(lblWorld);
            header.Controls.Add(_cmbWorldMode);

            Button btnFocus = new Button { Text = "🎯 Odaklan (F)", Location = new Point(1105, 13), Width = 105, Height = 28, BackColor = cardDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnFocus.Click += (s, e) => _viewport.FocusOnSelected();
            header.Controls.Add(btnFocus);

            Panel leftPanel = new Panel { Dock = DockStyle.Left, Width = 285, BackColor = panelDark, Padding = new Padding(8), AutoScroll = true };

            Label lblScene = new Label { Text = "HIERARCHY (Sahne Nesneleri)", Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = textMuted, Location = new Point(10, 10), AutoSize = true };
            leftPanel.Controls.Add(lblScene);

            _treeView = new TreeView { Location = new Point(10, 32), Width = 258, Height = 195, BackColor = cardDark, ForeColor = textPrimary, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.5F) };
            RefreshHierarchy();
            _treeView.AfterSelect += (s, e) => {
                if (e.Node?.Tag is SceneObject obj)
                {
                    _selectedObject = obj;
                    _viewport.SelectedObject = obj;
                    LoadObjectProperties();
                }
            };
            leftPanel.Controls.Add(_treeView);

            Label lblCreate = new Label { Text = "TÜM ŞEKİLLER & PNG EKLE", Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = textMuted, Location = new Point(10, 237), AutoSize = true };
            leftPanel.Controls.Add(lblCreate);

            Button btnAddCube = new Button { Text = "+ 3D Blok (Küp)", Location = new Point(10, 261), Width = 125, Height = 28, BackColor = cardDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnAddCube.Click += (s, e) => AddPrimitiveObject(ShapeType.Cube, "3D Blok");

            Button btnAddPyramid = new Button { Text = "+ 3D Piramit", Location = new Point(143, 261), Width = 125, Height = 28, BackColor = cardDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnAddPyramid.Click += (s, e) => AddPrimitiveObject(ShapeType.Pyramid, "3D Piramit");

            Button btnAddSphere = new Button { Text = "+ 3D Küre (Sphere)", Location = new Point(10, 295), Width = 125, Height = 28, BackColor = cardDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnAddSphere.Click += (s, e) => AddPrimitiveObject(ShapeType.Sphere, "3D Küre");

            Button btnAddCylinder = new Button { Text = "+ 3D Silindir", Location = new Point(143, 295), Width = 125, Height = 28, BackColor = cardDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnAddCylinder.Click += (s, e) => AddPrimitiveObject(ShapeType.Cylinder, "3D Silindir");

            Button btnAddCone = new Button { Text = "+ 3D Koni (Cone)", Location = new Point(10, 329), Width = 258, Height = 28, BackColor = cardDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnAddCone.Click += (s, e) => AddPrimitiveObject(ShapeType.Cone, "3D Koni");

            Button btnImportImage = new Button { Text = "🖼 Şeffaf PNG / Görsel Ekle", Location = new Point(10, 365), Width = 258, Height = 32, BackColor = primaryPurple, ForeColor = textPrimary, Font = new Font("Segoe UI", 9F, FontStyle.Bold), FlatStyle = FlatStyle.Flat };
            btnImportImage.Click += (s, e) => ImportImageAsPhysicsObject();

            Button btnApplyTex = new Button { Text = "🎨 Seçiliye Şeffaf PNG Kapla", Location = new Point(10, 403), Width = 258, Height = 28, BackColor = cardDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnApplyTex.Click += (s, e) => ApplyTextureToSelected();

            Button btnImportObj = new Button { Text = "🧊 Dışarıdan 3D Model Yükle (.OBJ)", Location = new Point(10, 437), Width = 258, Height = 28, BackColor = Color.FromArgb(40, 125, 105), ForeColor = textPrimary, Font = new Font("Segoe UI", 9F, FontStyle.Bold), FlatStyle = FlatStyle.Flat };
            btnImportObj.Click += (s, e) => Import3DModelObj();

            Button btnDeleteObj = new Button { Text = "🗑 Seçili Nesneyi Sil", Location = new Point(10, 473), Width = 258, Height = 28, BackColor = Color.FromArgb(140, 40, 55), ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnDeleteObj.Click += (s, e) => {
                if (_selectedObject != null && _selectedObject.Name != "Zemin Platformu")
                {
                    _viewport.SceneObjects.Remove(_selectedObject);
                    _selectedObject = _viewport.SceneObjects.Count > 0 ? _viewport.SceneObjects[0] : null;
                    _viewport.SelectedObject = _selectedObject;
                    RefreshHierarchy();
                    LoadObjectProperties();
                }
            };

            leftPanel.Controls.AddRange(new Control[] { btnAddCube, btnAddPyramid, btnAddSphere, btnAddCylinder, btnAddCone, btnImportImage, btnApplyTex, btnImportObj, btnDeleteObj });

            Panel rightPanel = new Panel { Dock = DockStyle.Right, Width = 340, BackColor = panelDark, Padding = new Padding(10), AutoScroll = true };

            Label lblInsp = new Label { Text = "INSPECTOR (İsim, Transform & Fizik)", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), ForeColor = primaryPurple, Location = new Point(12, 10), AutoSize = true };
            rightPanel.Controls.Add(lblInsp);

            _lblAssetInfo = new Label { Text = "Seçili Nesne Ayarları", Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = textPrimary, Location = new Point(12, 32), AutoSize = true };
            rightPanel.Controls.Add(_lblAssetInfo);

            Panel nameBox = new Panel { Location = new Point(12, 52), Width = 312, Height = 58, BackColor = cardDark };
            Label lblObjName = new Label { Text = "Nesne Adı (İsim Değiştirme):", Location = new Point(10, 8), ForeColor = textMuted, AutoSize = true };
            _txtName = new TextBox { Location = new Point(10, 26), Width = 292, BackColor = panelDark, ForeColor = textPrimary, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold) };
            nameBox.Controls.AddRange(new Control[] { lblObjName, _txtName });
            rightPanel.Controls.Add(nameBox);

            Panel transBox = new Panel { Location = new Point(12, 118), Width = 312, Height = 185, BackColor = cardDark };
            Label lblP = new Label { Text = "Position (Konum X, Y, Z):", Location = new Point(10, 6), ForeColor = textMuted, AutoSize = true };
            _txtPosX = new TextBox { Location = new Point(10, 22), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            _txtPosY = new TextBox { Location = new Point(110, 22), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            _txtPosZ = new TextBox { Location = new Point(210, 22), Width = 92, BackColor = panelDark, ForeColor = textPrimary };

            Label lblR = new Label { Text = "Rotation (Dönme X, Y, Z):", Location = new Point(10, 48), ForeColor = textMuted, AutoSize = true };
            _txtRotX = new TextBox { Location = new Point(10, 64), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            _txtRotY = new TextBox { Location = new Point(110, 64), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            _txtRotZ = new TextBox { Location = new Point(210, 64), Width = 92, BackColor = panelDark, ForeColor = textPrimary };

            Label lblS = new Label { Text = "Scale (Boyut X, Y, Z):", Location = new Point(10, 90), ForeColor = textMuted, AutoSize = true };
            _txtScaleX = new TextBox { Location = new Point(10, 106), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            _txtScaleY = new TextBox { Location = new Point(110, 106), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            _txtScaleZ = new TextBox { Location = new Point(210, 106), Width = 92, BackColor = panelDark, ForeColor = textPrimary };

            Button btnApplyTransform = new Button { Text = "✔ İsim, Transform & Boyutu Uygula", Location = new Point(10, 138), Width = 292, Height = 32, BackColor = primaryPurple, ForeColor = textPrimary, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), FlatStyle = FlatStyle.Flat };
            btnApplyTransform.Click += (s, e) => ApplyInspectorValues();

            transBox.Controls.AddRange(new Control[] { lblP, _txtPosX, _txtPosY, _txtPosZ, lblR, _txtRotX, _txtRotY, _txtRotZ, lblS, _txtScaleX, _txtScaleY, _txtScaleZ, btnApplyTransform });
            rightPanel.Controls.Add(transBox);

            Panel physBox = new Panel { Location = new Point(12, 310), Width = 312, Height = 195, BackColor = cardDark };
            Label lblPhys = new Label { Text = "FİZİK & KUVVETLER", Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = primaryPurple, Location = new Point(10, 8), AutoSize = true };
            physBox.Controls.Add(lblPhys);

            Label lblM = new Label { Text = "Kütle:", Location = new Point(10, 26), ForeColor = textMuted, AutoSize = true };
            _txtMass = new TextBox { Location = new Point(10, 42), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            Label lblE = new Label { Text = "Sekme:", Location = new Point(110, 26), ForeColor = textMuted, AutoSize = true };
            _txtRestitution = new TextBox { Location = new Point(110, 42), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            Label lblF = new Label { Text = "Sürtünme:", Location = new Point(210, 26), ForeColor = textMuted, AutoSize = true };
            _txtFriction = new TextBox { Location = new Point(210, 42), Width = 92, BackColor = panelDark, ForeColor = textPrimary };
            physBox.Controls.AddRange(new Control[] { lblM, _txtMass, lblE, _txtRestitution, lblF, _txtFriction });

            _chkGravity = new CheckBox { Text = "Yerçekimi (Gravity)", Location = new Point(12, 70), ForeColor = textPrimary, AutoSize = true };
            _chkGravity.CheckedChanged += (s, e) => { if (_selectedObject != null) _selectedObject.UseGravity = _chkGravity.Checked; };

            _chkStatic = new CheckBox { Text = "Sabit Nesne (IsStatic)", Location = new Point(160, 70), ForeColor = textPrimary, AutoSize = true };
            _chkStatic.CheckedChanged += (s, e) => { if (_selectedObject != null) _selectedObject.IsStatic = _chkStatic.Checked; };

            _chkWireframe = new CheckBox { Text = "Tel Kafes (Wireframe)", Location = new Point(12, 94), ForeColor = textPrimary, AutoSize = true };
            _chkWireframe.CheckedChanged += (s, e) => _viewport.WireframeMode = _chkWireframe.Checked;

            Button btnJump = new Button { Text = "⬆ Zıplat", Location = new Point(10, 120), Width = 92, Height = 28, BackColor = panelDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnJump.Click += (s, e) => { _viewport.IsPlaying = true; _selectedObject?.AddForce(new Vector3(0f, 15f, 0f)); };

            Button btnPushR = new Button { Text = "➡ Sağa İt", Location = new Point(110, 120), Width = 92, Height = 28, BackColor = panelDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnPushR.Click += (s, e) => { _viewport.IsPlaying = true; _selectedObject?.AddForce(new Vector3(12f, 2f, 0f)); };

            Button btnPushL = new Button { Text = "⬅ Sola İt", Location = new Point(210, 120), Width = 92, Height = 28, BackColor = panelDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnPushL.Click += (s, e) => { _viewport.IsPlaying = true; _selectedObject?.AddForce(new Vector3(-12f, 2f, 0f)); };

            Button btnApplyPhys = new Button { Text = "✔ Fizik Ayarlarını Kaydet", Location = new Point(10, 155), Width = 292, Height = 28, BackColor = primaryPurple, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat };
            btnApplyPhys.Click += (s, e) => ApplyInspectorValues();

            physBox.Controls.AddRange(new Control[] { _chkGravity, _chkStatic, _chkWireframe, btnJump, btnPushR, btnPushL, btnApplyPhys });
            rightPanel.Controls.Add(physBox);

            Panel pyBox = new Panel { Location = new Point(12, 513), Width = 312, Height = 245, BackColor = cardDark };
            Label lblPy = new Label { Text = "PYTHON KOD ÜRETECİ & EDİTÖRÜ", Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = primaryPurple, Location = new Point(10, 8), AutoSize = true };
            pyBox.Controls.Add(lblPy);

            Button btnGenSpin = new Button { Text = "✨ Kendi Ekseninde Döndür Kodu", Location = new Point(10, 28), Width = 142, Height = 26, BackColor = panelDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 7.5F) };
            btnGenSpin.Click += (s, e) => {
                _txtPythonEditor.Text = @"# Otomatik Üretilen Python Kodu: Sürekli Kendi Ekseninde Dönme
import System.Numerics

def on_update(obj, dt):
    # Nesneyi Y ekseninde saniyede 60 derece döndürür
    obj.Rotation = System.Numerics.Vector3(obj.Rotation.X, obj.Rotation.Y + 60.0 * dt, obj.Rotation.Z)
";
                _lblConsole.Text = "✨ 'Dönme' Python kodu otomatik üretildi!";
            };

            Button btnGenFloat = new Button { Text = "✨ Havada Yüzme (Wave) Kodu", Location = new Point(158, 28), Width = 144, Height = 26, BackColor = panelDark, ForeColor = textPrimary, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 7.5F) };
            btnGenFloat.Click += (s, e) => {
                _txtPythonEditor.Text = @"# Otomatik Üretilen Python Kodu: Sinüsoidal Yüzme Hareketi
import System.Numerics
import math

_time = 0.0
def on_update(obj, dt):
    global _time
    _time += dt
    new_y = 1.5 + math.sin(_time * 3.0) * 0.8
    obj.Position = System.Numerics.Vector3(obj.Position.X, new_y, obj.Position.Z)
";
                _lblConsole.Text = "✨ 'Yüzme/Dalgalanma' Python kodu otomatik üretildi!";
            };

            _txtPythonEditor = new RichTextBox
            {
                Location = new Point(10, 58),
                Width = 292,
                Height = 140,
                BackColor = panelDark,
                ForeColor = Color.FromArgb(130, 230, 160),
                Font = new Font("Consolas", 8.5F),
                BorderStyle = BorderStyle.None
            };
            pyBox.Controls.AddRange(new Control[] { btnGenSpin, btnGenFloat, _txtPythonEditor });

            Button btnRunPy = new Button { Text = "⚡ Python Kodunu Uygula ve Çalıştır", Location = new Point(12, 765), Width = 312, Height = 34, BackColor = primaryPurple, ForeColor = textPrimary, Font = new Font("Segoe UI", 9F, FontStyle.Bold), FlatStyle = FlatStyle.Flat };
            btnRunPy.Click += (s, e) => {
                if (_selectedObject != null)
                {
                    _selectedObject.PythonScript = _txtPythonEditor.Text;
                    _lblConsole.Text = $"✔ {_selectedObject.Name} nesnesine Python betiği kaydedildi!";
                }
            };
            rightPanel.Controls.Add(pyBox);
            rightPanel.Controls.Add(btnRunPy);

            Panel bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 36, BackColor = panelDark };
            _lblConsole = new Label
            {
                Text = "💡 YENİ ÖZELLİK: İsim kutusundan nesne adını değiştirebilir, üstteki '✨ Otomatik Kod Üret' butonlarıyla Python betiği oluşturabilirsiniz!",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 225, 165),
                Location = new Point(14, 9),
                AutoSize = true
            };
            bottomPanel.Controls.Add(_lblConsole);

            _centerViewportHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black
            };

            _centerViewportHost.HandleCreated += (s, e) => {
                IntPtr hwnd = _centerViewportHost.Handle;
                int w = _centerViewportHost.Width;
                int h = _centerViewportHost.Height;
                Thread glThread = new Thread(() => _viewport.RunEmbeddedInHandle(hwnd, w, h));
                glThread.IsBackground = true;
                glThread.Start();
            };

            _centerViewportHost.Resize += (s, e) => {
                _viewport.ResizeViewport(_centerViewportHost.Width, _centerViewportHost.Height);
            };

            this.Controls.Add(_centerViewportHost);
            this.Controls.Add(leftPanel);
            this.Controls.Add(rightPanel);
            this.Controls.Add(bottomPanel);
            this.Controls.Add(header);

            LoadObjectProperties();
        }

        private Button CreateToolBtn(string text, int x, GizmoToolMode mode)
        {
            Button btn = new Button
            {
                Text = text,
                Location = new Point(x, 12),
                Width = 108,
                Height = 30,
                BackColor = cardDark,
                ForeColor = textPrimary,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (s, e) => {
                _viewport.ActiveTool = mode;
                HighlightActiveTool(mode);
                _lblConsole.Text = $"🛠 Gizmo Görünümü: {text}";
            };
            return btn;
        }

        private void HighlightActiveTool(GizmoToolMode mode)
        {
            _btnToolAll.BackColor    = mode == GizmoToolMode.AllInOne ? primaryPurple : cardDark;
            _btnToolMove.BackColor   = mode == GizmoToolMode.Move     ? primaryPurple : cardDark;
            _btnToolRotate.BackColor = mode == GizmoToolMode.Rotate   ? primaryPurple : cardDark;
            _btnToolScale.BackColor  = mode == GizmoToolMode.Scale    ? primaryPurple : cardDark;
        }

        private void ApplyInspectorValues()
        {
            if (_selectedObject == null) return;
            
            if (!string.IsNullOrWhiteSpace(_txtName.Text))
            {
                _selectedObject.Name = _txtName.Text;
                RefreshHierarchy();
            }

            if (float.TryParse(_txtPosX.Text, out float px) && float.TryParse(_txtPosY.Text, out float py) && float.TryParse(_txtPosZ.Text, out float pz))
                _selectedObject.Position = new Vector3(px, py, pz);
            if (float.TryParse(_txtRotX.Text, out float rx) && float.TryParse(_txtRotY.Text, out float ry) && float.TryParse(_txtRotZ.Text, out float rz))
                _selectedObject.Rotation = new Vector3(rx, ry, rz);
            if (float.TryParse(_txtScaleX.Text, out float sx) && float.TryParse(_txtScaleY.Text, out float sy) && float.TryParse(_txtScaleZ.Text, out float sz))
                _selectedObject.Scale = new Vector3(Math.Max(0.05f, sx), Math.Max(0.05f, sy), Math.Max(0.05f, sz));
            if (float.TryParse(_txtMass.Text, out float m)) _selectedObject.Mass = Math.Max(0.1f, m);
            if (float.TryParse(_txtRestitution.Text, out float r)) _selectedObject.Restitution = Math.Clamp(r, 0f, 1.2f);
            if (float.TryParse(_txtFriction.Text, out float f)) _selectedObject.Friction = Math.Clamp(f, 0f, 1f);

            _lblAssetInfo.Text = $"Seçili: {_selectedObject.Name}";
            _lblConsole.Text = $"✔ {_selectedObject.Name} güncellendi!";
        }

        private void ImportImageAsPhysicsObject()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "3D Sahneye Eklenecek Şeffaf PNG Görseli Seçin";
                ofd.Filter = "Resim Dosyaları|*.png;*.jpg;*.jpeg;*.bmp|Tüm Dosyalar|*.*";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    float aspect = 1.0f;
                    try
                    {
                        using (Image img = Image.FromFile(ofd.FileName))
                            aspect = (float)img.Width / Math.Max(1, img.Height);
                    }
                    catch { }

                    var photoObj = new SceneObject
                    {
                        Name = "PNG: " + Path.GetFileNameWithoutExtension(ofd.FileName),
                        Shape = ShapeType.ImageCard2_5D,
                        TexturePath = ofd.FileName,
                        TextureNeedsUpload = true,
                        Position = new Vector3(0f, 1.5f, 0f),
                        Scale = new Vector3(2.2f * aspect, 2.2f, 0.25f),
                        Color = Vector3.One,
                        UseGravity = true,
                        Mass = 1.2f,
                        Restitution = 0.6f,
                        Friction = 0.85f
                    };

                    _viewport.SceneObjects.Add(photoObj);
                    _selectedObject = photoObj;
                    _viewport.SelectedObject = photoObj;
                    RefreshHierarchy();
                    LoadObjectProperties();
                    _lblConsole.Text = $"🖼 '{photoObj.Name}' eklendi (Şeffaf arkaplan alfa desteği aktif)!";
                }
            }
        }

        private void Import3DModelObj()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "3D Tasarım Dosyası Seçin (.OBJ)";
                ofd.Filter = "Wavefront 3D Model (*.obj)|*.obj|Tüm Dosyalar|*.*";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    var modelObj = new SceneObject
                    {
                        Name = "Model: " + Path.GetFileNameWithoutExtension(ofd.FileName),
                        Shape = ShapeType.CustomObjModel,
                        CustomObjPath = ofd.FileName,
                        Position = new Vector3(0f, 1.5f, 0f),
                        Scale = new Vector3(2.0f, 2.0f, 2.0f),
                        Color = new Vector3(0.35f, 0.78f, 0.95f),
                        UseGravity = true,
                        Mass = 2.5f,
                        Restitution = 0.5f,
                        Friction = 0.85f
                    };

                    _viewport.SceneObjects.Add(modelObj);
                    _selectedObject = modelObj;
                    _viewport.SelectedObject = modelObj;
                    RefreshHierarchy();
                    LoadObjectProperties();
                }
            }
        }

        private void ApplyTextureToSelected()
        {
            if (_selectedObject == null) return;
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Seçili Nesneye Kaplanacak Şeffaf PNG Görseli Seçin";
                ofd.Filter = "Resim Dosyaları|*.png;*.jpg;*.jpeg;*.bmp";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    _selectedObject.TexturePath = ofd.FileName;
                    _selectedObject.TextureNeedsUpload = true;
                    _selectedObject.Color = Vector3.One;
                    LoadObjectProperties();
                    _lblConsole.Text = $"🎨 {_selectedObject.Name} üzerine şeffaf PNG kaplandı.";
                }
            }
        }

        private void AddPrimitiveObject(ShapeType shape, string baseName)
        {
            float offsetX = (float)(_rng.NextDouble() * 2.0 - 1.0);
            var obj = new SceneObject
            {
                Name = $"{baseName} #{_viewport.SceneObjects.Count + 1}",
                Shape = shape,
                Position = new Vector3(offsetX, 2.5f, 0f),
                UseGravity = true,
                Mass = 1.5f,
                Restitution = 0.65f,
                Friction = 0.85f,
                Color = new Vector3((float)_rng.NextDouble() * 0.6f + 0.3f, (float)_rng.NextDouble() * 0.6f + 0.3f, 0.95f)
            };
            _viewport.SceneObjects.Add(obj);
            _selectedObject = obj;
            _viewport.SelectedObject = obj;
            RefreshHierarchy();
            LoadObjectProperties();
        }

        private void RefreshHierarchy()
        {
            _treeView.Nodes.Clear();
            foreach (var obj in _viewport.SceneObjects)
            {
                var node = new TreeNode(obj.Name) { Tag = obj };
                _treeView.Nodes.Add(node);
            }
        }

        private void UpdateTransformBoxesOnly(SceneObject obj)
        {
            if (obj != _selectedObject) return;
            _txtName.Text = obj.Name;
            _txtPosX.Text = obj.Position.X.ToString("0.00");
            _txtPosY.Text = obj.Position.Y.ToString("0.00");
            _txtPosZ.Text = obj.Position.Z.ToString("0.00");
            _txtRotX.Text = obj.Rotation.X.ToString("0.0");
            _txtRotY.Text = obj.Rotation.Y.ToString("0.0");
            _txtRotZ.Text = obj.Rotation.Z.ToString("0.0");
            _txtScaleX.Text = obj.Scale.X.ToString("0.00");
            _txtScaleY.Text = obj.Scale.Y.ToString("0.00");
            _txtScaleZ.Text = obj.Scale.Z.ToString("0.00");
        }

        private void LoadObjectProperties()
        {
            if (_selectedObject == null) return;
            UpdateTransformBoxesOnly(_selectedObject);
            _txtMass.Text = _selectedObject.Mass.ToString("0.00");
            _txtRestitution.Text = _selectedObject.Restitution.ToString("0.00");
            _txtFriction.Text = _selectedObject.Friction.ToString("0.00");
            _chkGravity.Checked = _selectedObject.UseGravity;
            _chkStatic.Checked = _selectedObject.IsStatic;
            _txtPythonEditor.Text = _selectedObject.PythonScript;
            _lblAssetInfo.Text = $"Seçili: {_selectedObject.Name}";
        }
    }
}