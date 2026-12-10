using System;
using System.Collections.Generic;
using Silk.NET.Input;

namespace VRKO_3D_ENGINE.EngineCore
{
    // Python betiklerinin "input" adiyla gordugu klavye durumu.
    public sealed class ScriptInput
    {
        private readonly HashSet<Key> _down = new HashSet<Key>();
        private readonly HashSet<Key> _pressed = new HashSet<Key>();
        private readonly Dictionary<string, Key?> _names = new Dictionary<string, Key?>(StringComparer.OrdinalIgnoreCase);

        public void KeyDown(Key key) { if (_down.Add(key)) _pressed.Add(key); }
        public void KeyUp(Key key) { _down.Remove(key); }
        public void EndFrame() { _pressed.Clear(); }
        public void Clear() { _down.Clear(); _pressed.Clear(); }

        // Tus basili mi? Ornek: input.IsDown("W")
        public bool IsDown(string key) { return TryKey(key, out Key k) && _down.Contains(k); }

        // Tus bu karede yeni mi basildi? Ornek: input.WasPressed("Space")
        public bool WasPressed(string key) { return TryKey(key, out Key k) && _pressed.Contains(k); }

        // -1, 0 ya da +1 dondurur. Ornek: input.Axis("A", "D")
        public float Axis(string negative, string positive)
        {
            return (IsDown(positive) ? 1f : 0f) - (IsDown(negative) ? 1f : 0f);
        }

        private bool TryKey(string name, out Key key)
        {
            key = Key.Unknown;
            if (string.IsNullOrWhiteSpace(name)) return false;
            name = name.Trim();

            if (!_names.TryGetValue(name, out Key? cached))
            {
                string lookup = name;
                if (lookup.Length == 1 && char.IsDigit(lookup[0])) lookup = "Number" + lookup;

                cached = null;
                if (!char.IsDigit(lookup[0]) && Enum.TryParse(lookup, true, out Key parsed) && Enum.IsDefined(typeof(Key), parsed))
                    cached = parsed;
                _names[name] = cached;
            }

            if (cached == null) return false;
            key = cached.Value;
            return true;
        }
    }
}
