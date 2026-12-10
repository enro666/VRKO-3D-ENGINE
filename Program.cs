using System;
using System.IO;
using System.Runtime.InteropServices;

namespace VRKO_3D_ENGINE
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // macOS pencerenin ana is parcaciginda calismasini ister.
            try
            {
                new EditorApp(FindPlayFolder(args)).Run();
            }
            catch (Exception ex)
            {
                ReportCrash(ex);
                Environment.ExitCode = 1;
            }
        }

        // "--play klasor" ile ya da programin yanindaki game/project.vrko varsa oyun modunda acilir.
        private static string FindPlayFolder(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "--play" && File.Exists(Path.Combine(args[i + 1], "project.vrko")))
                    return Path.GetFullPath(args[i + 1]);

            string exe = Environment.ProcessPath;
            if (exe != null)
            {
                string game = Path.Combine(Path.GetDirectoryName(exe) ?? "", "game");
                if (File.Exists(Path.Combine(game, "project.vrko"))) return game;
            }
            return null;
        }

        // Pencereli uygulamada hata sessizce kaybolmasin: dosyaya yaz ve kullaniciya goster.
        private static void ReportCrash(Exception ex)
        {
            string log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "vrko_hata.txt");
            string message = "VRKO 3D Engine beklenmedik bir hata nedeniyle kapandi.\n" +
                             "Ekran karti surucunuzun guncel ve OpenGL 3.3 destekli oldugunu kontrol edin.\n\n" +
                             ex.Message;
            try
            {
                File.WriteAllText(log, DateTime.Now + Environment.NewLine + ex);
                message += "\n\nAyrintilar: " + log;
            }
            catch { }

            Console.Error.WriteLine(message);
            if (OperatingSystem.IsWindows()) MessageBox(IntPtr.Zero, message, "VRKO 3D Engine", 0x10);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBox(IntPtr window, string text, string caption, uint type);
    }
}
