using System;
using System.IO;
using System.Linq;
using System.Numerics;
using ImGuiNET;

namespace VRKO_3D_ENGINE
{
    // Her isletim sisteminde ayni calisan basit dosya / klasor secici.
    internal sealed class FileBrowser
    {
        private string _title, _path;
        private string[] _extensions;   // null ise klasor secilir
        private Action<string> _onPick;
        private bool _open;
        private string _error = "";

        public bool IsOpen => _onPick != null;

        public void Open(string title, string startFolder, string[] extensions, Action<string> onPick)
        {
            _title = title;
            _path = Directory.Exists(startFolder) ? startFolder : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            _extensions = extensions;
            _onPick = onPick;
            _open = true;
            _error = "";
        }

        public void Draw()
        {
            if (_onPick == null) return;
            if (_open) { ImGui.OpenPopup("Dosya Sec"); _open = false; }

            ImGui.SetNextWindowSize(new Vector2(620, 460), ImGuiCond.Appearing);
            if (!ImGui.BeginPopupModal("Dosya Sec")) return;

            ImGui.TextUnformatted(_title);
            ImGui.InputText("Konum", ref _path, 1024);
            if (ImGui.Button("Ust klasor"))
            {
                // Konum kutusu bos ya da gecersizse GetParent hata firlatir.
                try { _path = Directory.GetParent(_path)?.FullName ?? _path; _error = ""; }
                catch (Exception ex) { _error = ex.Message; }
            }
            ImGui.SameLine();
            if (ImGui.Button("Ana klasor"))
                _path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            string picked = null;
            ImGui.BeginChild("list", new Vector2(0, -60));
            try
            {
                if (Directory.Exists(_path))
                {
                    foreach (var dir in Directory.GetDirectories(_path).OrderBy(d => d))
                    {
                        string name = Path.GetFileName(dir);
                        if (name.StartsWith(".")) continue;
                        if (ImGui.Button("[ " + name + " ]##" + dir)) _path = dir;
                    }
                    if (_extensions != null)
                    {
                        foreach (var file in Directory.GetFiles(_path).OrderBy(f => f))
                        {
                            if (!_extensions.Contains(Path.GetExtension(file).ToLowerInvariant())) continue;
                            if (ImGui.Button(Path.GetFileName(file) + "##" + file)) picked = file;
                        }
                    }
                }
                else ImGui.TextUnformatted("Klasor henuz yok.");
            }
            catch (Exception ex) { _error = ex.Message; }
            ImGui.EndChild();

            if (_error.Length > 0) ImGui.TextUnformatted(_error);
            if (_extensions == null && ImGui.Button("Bu klasoru sec")) picked = _path;
            if (_extensions == null) ImGui.SameLine();

            bool cancel = ImGui.Button("Vazgec");
            if (picked != null || cancel)
            {
                var callback = _onPick;
                _onPick = null;
                ImGui.CloseCurrentPopup();
                ImGui.EndPopup();
                if (picked != null) callback(picked);
                return;
            }
            ImGui.EndPopup();
        }
    }
}
