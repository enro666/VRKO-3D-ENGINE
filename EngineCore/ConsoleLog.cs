using System;
using System.Collections.Generic;

namespace VRKO_3D_ENGINE.EngineCore
{
    public enum ConsoleLevel { Info, Error }

    public struct ConsoleLine
    {
        public string Text;
        public ConsoleLevel Level;
    }

    // Konsol panelinde gosterilen mesajlar (print ciktilari ve hatalar).
    public sealed class ConsoleLog
    {
        private const int MaxLines = 500;

        public List<ConsoleLine> Lines { get; } = new List<ConsoleLine>();
        public int Version { get; private set; }

        public void Add(string text, ConsoleLevel level = ConsoleLevel.Info)
        {
            if (string.IsNullOrEmpty(text)) text = " ";
            if (text.Length > 400) text = text.Substring(0, 400) + "...";

            Lines.Add(new ConsoleLine { Text = DateTime.Now.ToString("HH:mm:ss") + "  " + text, Level = level });
            if (Lines.Count > MaxLines) Lines.RemoveRange(0, Lines.Count - MaxLines);
            Version++;
        }

        public void Clear()
        {
            Lines.Clear();
            Version++;
        }
    }
}
