using System;
using System.Runtime.CompilerServices;
using IronPython.Hosting;
using Microsoft.Scripting.Hosting;

namespace VRKO_3D_ENGINE.EngineCore
{
    // Betiklerde print() bu nesne uzerinden konsol paneline yazar.
    public sealed class ScriptConsole
    {
        private readonly ConsoleLog _log;
        public ScriptConsole(ConsoleLog log) { _log = log; }
        public void Print(string text) { _log.Add(text); }
    }

    public class PythonScriptingEngine
    {
        private sealed class ScriptState
        {
            public string Source;
            public dynamic OnUpdate;
            public dynamic OnCollision;
            public string Error;
            public bool ReportPending;
        }

        // Her betigin basina eklenir: print() konsola yonlenir.
        private const string Prelude =
            "def print(*args, **kwargs):\n" +
            "    __log__.Print(str(kwargs.get('sep', ' ')).join([str(a) for a in args]))\n";

        private readonly ScriptEngine _engine;
        private readonly ScriptConsole _console;
        // Her nesnenin kendi kapsami vardir; boylece _time gibi degiskenler kareler arasinda korunur.
        private ConditionalWeakTable<SceneObject, ScriptState> _states = new();

        public ConsoleLog Log { get; } = new ConsoleLog();
        public ScriptInput Input { get; } = new ScriptInput();
        public AudioEngine Audio { get; }

        public PythonScriptingEngine()
        {
            _console = new ScriptConsole(Log);
            Audio = new AudioEngine(Log);
            _engine = Python.CreateEngine();
            _engine.Runtime.LoadAssembly(typeof(System.Numerics.Vector3).Assembly);
        }

        public void Reset() => _states = new();

        // on_collision(obj, other): temas basladiginda bir kez cagrilir.
        public string ExecuteCollision(SceneObject obj, SceneObject other)
        {
            if (string.IsNullOrWhiteSpace(obj.PythonScript)) return null;
            var state = _states.GetOrCreateValue(obj);
            if (state.Source != obj.PythonScript) return null; // henuz yuklenmedi; ilk on_update yukler
            try
            {
                if (state.Error == null && state.OnCollision != null) state.OnCollision(obj, other);
            }
            catch (Exception ex)
            {
                state.Error = ex.Message;
                return $"Python Hatasi ({obj.Name}): {state.Error}";
            }
            return null;
        }

        public string ExecuteUpdate(SceneObject obj, float deltaTime)
        {
            if (string.IsNullOrWhiteSpace(obj.PythonScript)) return null;

            var state = _states.GetOrCreateValue(obj);
            try
            {
                if (state.Source != obj.PythonScript)
                {
                    state.Source = obj.PythonScript;
                    state.OnUpdate = null;
                    state.OnCollision = null;
                    state.Error = null;
                    state.ReportPending = false;

                    var scope = _engine.CreateScope();
                    scope.SetVariable("input", Input);
                    scope.SetVariable("Input", Input);
                    scope.SetVariable("audio", Audio);
                    scope.SetVariable("__log__", _console);
                    _engine.Execute(Prelude, scope);
                    _engine.Execute(obj.PythonScript, scope);
                    if (scope.TryGetVariable("on_update", out dynamic func)) state.OnUpdate = func;
                    if (scope.TryGetVariable("on_collision", out dynamic cfunc)) state.OnCollision = cfunc;
                }

                if (state.Error == null && state.OnUpdate != null) state.OnUpdate(obj, deltaTime);
            }
            catch (Exception ex)
            {
                state.Error = ex.Message;
                state.ReportPending = true;
            }

            // Hata her karede degil, yalnizca bir kez bildirilir.
            if (state.Error == null || !state.ReportPending) return null;
            state.ReportPending = false;
            return $"Python Hatasi ({obj.Name}): {state.Error}";
        }
    }
}
