using System;
using IronPython.Hosting;
using Microsoft.Scripting.Hosting;

namespace VRKO_3D_ENGINE.EngineCore
{
    public class PythonScriptingEngine
    {
        private readonly ScriptEngine _engine;
        private readonly ScriptScope _scope;

        public PythonScriptingEngine()
        {
            _engine = Python.CreateEngine();
            _scope = _engine.CreateScope();
            _engine.Runtime.LoadAssembly(typeof(System.Numerics.Vector3).Assembly);
        }

        public string ExecuteUpdate(SceneObject obj, float deltaTime)
        {
            if (string.IsNullOrWhiteSpace(obj.PythonScript)) return null;

            try
            {
                _engine.Execute(obj.PythonScript, _scope);
                if (_scope.TryGetVariable("on_update", out dynamic onUpdateFunc))
                {
                    onUpdateFunc(obj, deltaTime);
                }
                return null;
            }
            catch (Exception ex)
            {
                return $"Python Hatasi ({obj.Name}): {ex.Message}";
            }
        }
    }
}