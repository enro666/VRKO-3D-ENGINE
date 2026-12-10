using System;
using System.IO;
using System.Reflection;
using System.Text;

namespace VRKO_3D_ENGINE.EngineCore
{
    // Oyunu tek basina calisan program ya da Unity paketi olarak disa aktarir.
    public static class ExportTools
    {
        public static string SafeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Oyun";
            var chars = name.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '_' && chars[i] != '-') chars[i] = '_';
            return new string(chars);
        }

        public static bool CanExportPlayer(out string reason)
        {
            string exe = Environment.ProcessPath;
            string file = exe == null ? "" : Path.GetFileNameWithoutExtension(exe);
            if (exe == null || file.Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Dışa aktarma için derle.bat ile üretilen yayın sürümünü çalıştırın (dotnet run ile olmaz).";
                return false;
            }
            reason = null;
            return true;
        }

        // <hedef>/<ad>/<ad>.exe + game/ (proje dosyalari). Program yanindaki game klasorunu bulunca oyun modunda acilir.
        public static string ExportPlayer(string projectFolder, string destRoot, string name)
        {
            if (!CanExportPlayer(out string reason)) throw new InvalidOperationException(reason);

            string outDir = PrepareOutput(destRoot, name);
            string exeTarget = Path.Combine(outDir, name + (OperatingSystem.IsWindows() ? ".exe" : ""));
            File.Copy(Environment.ProcessPath, exeTarget);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(exeTarget,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                    UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                    UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            }

            CopyProjectFiles(projectFolder, Path.Combine(outDir, "game"));
            return outDir;
        }

        // <hedef>/<ad>_Unity/Assets/VRKO/... : Assets/VRKO klasoru Unity projesine kopyalanir.
        public static string ExportUnity(string projectFolder, string destRoot, string name)
        {
            string outDir = PrepareOutput(destRoot, name + "_Unity");
            string vrko = Path.Combine(outDir, "Assets", "VRKO");
            Directory.CreateDirectory(Path.Combine(vrko, "Editor"));

            var utf8 = new UTF8Encoding(true);
            File.WriteAllText(Path.Combine(vrko, "Editor", "VrkoSceneImporter.cs"), ReadTemplate("VrkoSceneImporter.cs.txt"), utf8);
            File.WriteAllText(Path.Combine(vrko, "VrkoScriptNote.cs"), ReadTemplate("VrkoScriptNote.cs.txt"), utf8);
            CopyProjectFiles(projectFolder, Path.Combine(vrko, name));
            File.WriteAllText(Path.Combine(outDir, "OKU_BENI.txt"), Readme(name), utf8);
            return outDir;
        }

        private static string PrepareOutput(string destRoot, string folderName)
        {
            string outDir = Path.Combine(destRoot, folderName);
            if (Directory.Exists(outDir) && Directory.GetFileSystemEntries(outDir).Length > 0)
                throw new IOException("Hedefte aynı adlı dolu bir klasör var: " + outDir);
            Directory.CreateDirectory(outDir);
            return outDir;
        }

        private static void CopyProjectFiles(string projectFolder, string destination)
        {
            Directory.CreateDirectory(destination);
            File.Copy(Path.Combine(projectFolder, ProjectFile.FileName), Path.Combine(destination, ProjectFile.FileName), true);

            string assets = Path.Combine(projectFolder, "assets");
            if (Directory.Exists(assets)) CopyDirectory(assets, Path.Combine(destination, "assets"));
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(source))
                CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
        }

        private static string ReadTemplate(string file)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("UnityTemplate/" + file);
            if (stream == null) throw new FileNotFoundException("Unity şablonu bulunamadı: " + file);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        private static string Readme(string name)
        {
            return
"VRKO 3D Engine -> Unity\r\n" +
"=======================\r\n\r\n" +
"1. Bu klasördeki Assets/VRKO klasörünü Unity projenizin Assets klasörüne kopyalayın.\r\n" +
"2. Unity derlemeyi bitirince üst menüde VRKO > Sahneyi Ice Aktar (project.vrko) seçin.\r\n" +
"3. Assets/VRKO/" + name + "/project.vrko dosyasını seçin. Sahne açık Unity sahnenize eklenir.\r\n\r\n" +
"Aktarılanlar: nesneler, konum/dönüş/boyut, hiyerarşi, renk ve görseller, fizik (kütle, sekme, sürtünme, yerçekimi),\r\n" +
"ses dosyaları, ışık, kamera ve dünya sınırları.\r\n\r\n" +
"Aktarılmayanlar:\r\n" +
"- Python betikleri çalışmaz. Her nesnenin 'VrkoScriptNote' bileşeninde referans olarak durur; C#'a elle taşıyın.\r\n" +
"- .glb/.gltf modeller için Unity'de glTFast paketi gerekir (.obj doğrudan çalışır). Yoksa küp konur.\r\n" +
"- Gölgeler ve gizmo gibi editör özellikleri Unity'nin kendi sistemiyle çalışır.\r\n";
        }
    }
}
