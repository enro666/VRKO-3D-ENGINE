using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VRKO_3D_ENGINE
{
    public partial class Form1 : Form
    {
        private readonly Color bgDark = Color.FromArgb(11, 11, 15);
        private readonly Color panelDark = Color.FromArgb(18, 16, 24);
        private readonly Color cardColor = Color.FromArgb(26, 23, 36);
        private readonly Color cardHover = Color.FromArgb(38, 33, 52);
        private readonly Color primaryPurple = Color.FromArgb(138, 66, 245);
        private readonly Color purpleHover = Color.FromArgb(158, 92, 255);
        private readonly Color textPrimary = Color.FromArgb(245, 243, 255);
        private readonly Color textMuted = Color.FromArgb(148, 140, 168);
        private readonly Color borderColor = Color.FromArgb(42, 37, 56);

        public Form1()
        {
            ConfigureWindow();
            BuildHomePage();
        }

        private void ConfigureWindow()
        {
            this.Text = "VRKO 3D ENGINE - İsim Değiştirme & Python Kod Üreteci";
            this.Size = new Size(1280, 760);
            this.MinimumSize = new Size(1024, 640);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = bgDark;
            this.DoubleBuffered = true;
        }

        private void BuildHomePage()
        {
            this.Controls.Clear();

            Panel headerPanel = new Panel { Dock = DockStyle.Top, Height = 110, BackColor = panelDark };
            headerPanel.Paint += (s, e) => {
                using (Pen pen = new Pen(borderColor, 1))
                    e.Graphics.DrawLine(pen, 0, headerPanel.Height - 1, headerPanel.Width, headerPanel.Height - 1);
            };

            Label lblLogo = new Label { Text = "VRKO 3D ENGINE", Font = new Font("Segoe UI", 28F, FontStyle.Bold), ForeColor = textPrimary, AutoSize = true, Location = new Point(38, 18) };
            Label lblSubLogo = new Label { Text = "İSİM DEĞİŞTİRME & PYTHON KOD ÜRETECİ  •  Özel Betikler & Canlı Scripting", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), ForeColor = primaryPurple, AutoSize = true, Location = new Point(42, 68) };
            Label lblStatus = new Label { Text = "●  Motor Hazır", Font = new Font("Segoe UI", 10F), ForeColor = Color.FromArgb(80, 220, 130), AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(1100, 45) };

            headerPanel.Controls.Add(lblLogo);
            headerPanel.Controls.Add(lblSubLogo);
            headerPanel.Controls.Add(lblStatus);

            TableLayoutPanel mainLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = bgDark };
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            mainLayout.Controls.Add(CreateRecentProjectsSection(), 0, 0);
            mainLayout.Controls.Add(CreateCenteredActionsSection(), 1, 0);

            this.Controls.Add(mainLayout);
            this.Controls.Add(headerPanel);
        }

        private Panel CreateRecentProjectsSection()
        {
            Panel container = new Panel { Dock = DockStyle.Fill, BackColor = panelDark, Padding = new Padding(35, 30, 25, 25) };
            Label lblTitle = new Label { Text = "Önceden Açılan Projeler", Font = new Font("Segoe UI", 15F, FontStyle.Bold), ForeColor = textPrimary, Dock = DockStyle.Top, Height = 32 };
            Label lblDesc = new Label { Text = "Son projelerinize kaldığınız yerden devam edin.", Font = new Font("Segoe UI", 9.5F), ForeColor = textMuted, Dock = DockStyle.Top, Height = 35 };

            FlowLayoutPanel listPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(0, 10, 0, 0) };
            listPanel.Controls.Add(CreateProjectCard("Python Studio Lab", @"C:\VRKO_Projects\PythonStudio", "İsim & Kod Üreteci • Bugün"));
            listPanel.Controls.Add(CreateProjectCard("Astra Station Alpha", @"C:\VRKO_Projects\AstraStation", "3D Uzay Sahnesi • Dün"));

            container.Controls.Add(listPanel);
            container.Controls.Add(lblDesc);
            container.Controls.Add(lblTitle);
            return container;
        }

        private Panel CreateProjectCard(string name, string path, string meta)
        {
            Panel card = new Panel { Width = 345, Height = 84, BackColor = cardColor, Margin = new Padding(0, 0, 0, 12), Cursor = Cursors.Hand, Tag = path };
            Panel accentBar = new Panel { Width = 4, Dock = DockStyle.Left, BackColor = primaryPurple };
            card.Controls.Add(accentBar);

            Label lblName = new Label { Text = name, Font = new Font("Segoe UI", 11F, FontStyle.Bold), ForeColor = textPrimary, AutoSize = true, Location = new Point(20, 12) };
            Label lblMeta = new Label { Text = meta, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = primaryPurple, AutoSize = true, Location = new Point(21, 36) };
            Label lblPath = new Label { Text = path, Font = new Font("Segoe UI", 8.5F), ForeColor = textMuted, AutoSize = true, Location = new Point(21, 56) };

            card.Controls.Add(lblName);
            card.Controls.Add(lblMeta);
            card.Controls.Add(lblPath);

            EventHandler onClick = (s, e) => OpenEditor(path);
            card.Click += onClick;
            foreach (Control c in card.Controls) c.Click += onClick;
            return card;
        }

        private Panel CreateCenteredActionsSection()
        {
            Panel rightWrapper = new Panel { Dock = DockStyle.Fill, BackColor = bgDark };
            Panel centerBox = new Panel { Width = 480, Height = 460, BackColor = Color.Transparent };
            rightWrapper.Resize += (s, e) => centerBox.Location = new Point(Math.Max(20, (rightWrapper.Width - centerBox.Width) / 2), Math.Max(20, (rightWrapper.Height - centerBox.Height) / 2));

            Label lblWelcome = new Label { Text = "Başlangıç", Font = new Font("Segoe UI", 22F, FontStyle.Bold), ForeColor = textPrimary, AutoSize = true, Location = new Point(0, 0) };
            Label lblSub = new Label { Text = "Çalışmaya başlamak için aşağıdan bir işlem seçin.", Font = new Font("Segoe UI", 10F), ForeColor = textMuted, AutoSize = true, Location = new Point(2, 42) };

            FlowLayoutPanel buttonStack = new FlowLayoutPanel { Location = new Point(0, 85), Width = 480, Height = 370, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            buttonStack.Controls.Add(CreateStyledActionButton("🚀   Hızlı Başlat (Python Kod Üreteci Studio)", "İsim değiştirme ve otomatik Python betik oluşturucu ile başlat", primaryPurple, purpleHover, (s, e) => OpenEditor(@"C:\VRKO_Projects\CodeStudio")));
            buttonStack.Controls.Add(CreateStyledActionButton("📂   Bir Projeyi veya Çözümü Aç", "Mevcut bir .vrko veya proje dosyasını açın", cardColor, cardHover, (s, e) => OpenProject_Click(s, e)));
            buttonStack.Controls.Add(CreateStyledActionButton("📁   Yerel Bir Klasör Aç", "Bilgisayarınızdaki bir klasörü çalışma alanı yapın", cardColor, cardHover, (s, e) => OpenFolder_Click(s, e)));
            buttonStack.Controls.Add(CreateStyledActionButton("✚   Yeni Bir Proje Oluştur", "Sıfırdan 3D oyun projesi başlatın", cardColor, cardHover, (s, e) => CreateNewProject(s, e)));

            centerBox.Controls.Add(lblWelcome);
            centerBox.Controls.Add(lblSub);
            centerBox.Controls.Add(buttonStack);
            rightWrapper.Controls.Add(centerBox);
            return rightWrapper;
        }

        private Panel CreateStyledActionButton(string title, string subtitle, Color normalBg, Color hoverBg, EventHandler onClick)
        {
            Panel btnPanel = new Panel { Width = 475, Height = 76, BackColor = normalBg, Margin = new Padding(0, 0, 0, 14), Cursor = Cursors.Hand };
            Label lblTitle = new Label { Text = title, Font = new Font("Segoe UI", 11.5F, FontStyle.Bold), ForeColor = textPrimary, AutoSize = true, Location = new Point(20, 14) };
            Label lblSubtitle = new Label { Text = subtitle, Font = new Font("Segoe UI", 9F), ForeColor = textMuted, AutoSize = true, Location = new Point(22, 42) };
            btnPanel.Controls.Add(lblTitle);
            btnPanel.Controls.Add(lblSubtitle);
            btnPanel.Click += onClick;
            foreach (Control c in btnPanel.Controls) c.Click += onClick;
            return btnPanel;
        }

        private void OpenEditor(string projectPath)
        {
            EditorForm editor = new EditorForm(projectPath);
            editor.Show();
        }

        private void OpenProject_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog { Filter = "VRKO Projesi|*.vrko|Tüm Dosyalar|*.*" })
                if (ofd.ShowDialog() == DialogResult.OK) OpenEditor(Path.GetDirectoryName(ofd.FileName));
        }

        private void OpenFolder_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                if (fbd.ShowDialog() == DialogResult.OK) OpenEditor(fbd.SelectedPath);
        }

        private void CreateNewProject(object sender, EventArgs e)
        {
            using (FolderBrowserDialog fbd = new FolderBrowserDialog())
            {
                if (fbd.ShowDialog() == DialogResult.OK)
                {
                    string path = Path.Combine(fbd.SelectedPath, "YeniVRKO_Oyunu");
                    Directory.CreateDirectory(path);
                    File.WriteAllText(Path.Combine(path, "project.vrko"), "Engine=VRKO_3D_v8.0");
                    OpenEditor(path);
                }
            }
        }
    }
}