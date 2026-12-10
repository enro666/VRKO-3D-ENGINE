using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using VRKO_3D_ENGINE.EngineCore;

namespace VRKO_3D_ENGINE
{
    // Sahnenin bir andaki hali. Nesne referanslari korunur, degerleri kopyalanir.
    internal sealed class SceneState
    {
        public string Key;
        public List<(SceneObject Target, SceneObject Copy)> Objects;
        public SceneObject Selected;
        public WorldBoundaryMode WorldMode;
        public float Fov;
        public Vector3 LightPosition, LightColor, Background;
        public bool Shadows;
        public float ShadowSoftness;

        public void ApplyEnvironment(EmbeddedUnityViewport viewport)
        {
            viewport.CameraFov = Fov;
            viewport.LightPosition = LightPosition;
            viewport.LightColor = LightColor;
            viewport.BackgroundColor = Background;
            viewport.ShadowsEnabled = Shadows;
            viewport.ShadowSoftness = ShadowSoftness;
        }

        public static SceneState Capture(EmbeddedUnityViewport viewport) => new()
        {
            Key = ProjectFile.Snapshot(viewport),
            Objects = viewport.SceneObjects.Select(o => (o, o.Clone())).ToList(),
            Selected = viewport.SelectedObject,
            WorldMode = viewport.Physics.BoundaryMode,
            Fov = viewport.CameraFov,
            LightPosition = viewport.LightPosition,
            LightColor = viewport.LightColor,
            Background = viewport.BackgroundColor,
            Shadows = viewport.ShadowsEnabled,
            ShadowSoftness = viewport.ShadowSoftness
        };
    }

    internal sealed class EditorHistory
    {
        private const int Limit = 100;
        private readonly List<SceneState> _states = new();
        private int _index;

        public void Reset(SceneState state)
        {
            _states.Clear();
            _states.Add(state);
            _index = 0;
        }

        public void Commit(EmbeddedUnityViewport viewport)
        {
            if (ProjectFile.Snapshot(viewport) == _states[_index].Key) return;

            _states.RemoveRange(_index + 1, _states.Count - _index - 1);
            _states.Add(SceneState.Capture(viewport));
            if (_states.Count > Limit) _states.RemoveAt(0);
            _index = _states.Count - 1;
        }

        // Kaydetme dosya yollarini degistirir; bu ayri bir geri alma adimi olmasin.
        public void ReplaceCurrent(SceneState state) => _states[_index] = state;

        public SceneState Undo() => _index > 0 ? _states[--_index] : null;
        public SceneState Redo() => _index < _states.Count - 1 ? _states[++_index] : null;
    }
}
