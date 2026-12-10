using System;
using System.Numerics;
using Silk.NET.OpenGL;

namespace VRKO_3D_ENGINE.EngineCore
{
    public class Shader : IDisposable
    {
        public uint Handle { get; private set; }
        private readonly GL _gl;

        public static readonly string DefaultVertexShader = @"
#version 330 core
layout (location = 0) in vec3 aPos;
layout (location = 1) in vec3 aNormal;
layout (location = 2) in vec2 aTexCoord;

out vec3 FragPos;
out vec3 Normal;
out vec2 TexCoord;

uniform mat4 model;
uniform mat4 view;
uniform mat4 projection;

void main()
{
    FragPos = vec3(model * vec4(aPos, 1.0));
    Normal = mat3(transpose(inverse(model))) * aNormal;
    TexCoord = aTexCoord;
    gl_Position = projection * view * vec4(FragPos, 1.0);
}";

        public static readonly string DefaultFragmentShader = @"
#version 330 core
out vec4 FragColor;

in vec3 Normal;
in vec3 FragPos;
in vec2 TexCoord;

uniform vec3 lightPos;
uniform vec3 viewPos;
uniform vec3 lightColor;
uniform vec3 objectColor;
uniform sampler2D uTexture;
uniform bool uUseTexture;
uniform float uTiling;
uniform bool uIsUnlit;

uniform sampler2D uShadowMap;
uniform mat4 lightSpace;
uniform bool uShadowsOn;
uniform float uShadowSoft;

// 0 = tam aydinlik, 1 = tam golge. 3x3 PCF ile kenarlar yumusatilir.
float ShadowFactor(vec3 norm, vec3 lightDir)
{
    vec4 lp = lightSpace * vec4(FragPos, 1.0);
    if (lp.w <= 0.0) return 0.0;
    vec3 p = lp.xyz / lp.w;
    p = p * 0.5 + 0.5;
    if (p.x < 0.0 || p.x > 1.0 || p.y < 0.0 || p.y > 1.0 || p.z > 1.0) return 0.0;

    float bias = max(0.0012 * (1.0 - dot(norm, lightDir)), 0.0003);
    vec2 texel = uShadowSoft / vec2(textureSize(uShadowMap, 0));
    float shadow = 0.0;
    for (int x = -1; x <= 1; x++)
    {
        for (int y = -1; y <= 1; y++)
        {
            float closest = texture(uShadowMap, p.xy + vec2(float(x), float(y)) * texel).r;
            shadow += (p.z - bias > closest) ? 1.0 : 0.0;
        }
    }
    return shadow / 9.0;
}

void main()
{
    if (uIsUnlit)
    {
        FragColor = vec4(objectColor, 1.0);
        return;
    }

    float ambientStrength = 0.35;
    vec3 ambient = ambientStrength * lightColor;

    vec3 norm = normalize(Normal);
    vec3 lightDir = normalize(lightPos - FragPos);
    float diff = max(dot(norm, lightDir), 0.0);
    float shadow = uShadowsOn ? ShadowFactor(norm, lightDir) : 0.0;
    vec3 diffuse = diff * lightColor * (1.0 - shadow);

    if (uUseTexture)
    {
        vec4 texColor = texture(uTexture, TexCoord * uTiling);
        if (texColor.a < 0.1)
            discard;

        vec3 result = (ambient + diffuse) * (texColor.rgb * objectColor);
        FragColor = vec4(result, texColor.a);
    }
    else
    {
        vec3 result = (ambient + diffuse) * objectColor;
        FragColor = vec4(result, 1.0);
    }
}";

        // Golge haritasi gecisi: yalnizca derinlik yazilir.
        public static readonly string DepthVertexShader = @"
#version 330 core
layout (location = 0) in vec3 aPos;

uniform mat4 model;
uniform mat4 lightSpace;

void main()
{
    gl_Position = lightSpace * model * vec4(aPos, 1.0);
}";

        public static readonly string DepthFragmentShader = @"
#version 330 core

void main()
{
}";

        public Shader(GL gl, string vertexSource, string fragmentSource)
        {
            _gl = gl;
            uint vertex = CompileShader(ShaderType.VertexShader, vertexSource);
            uint fragment = CompileShader(ShaderType.FragmentShader, fragmentSource);

            Handle = _gl.CreateProgram();
            _gl.AttachShader(Handle, vertex);
            _gl.AttachShader(Handle, fragment);
            _gl.LinkProgram(Handle);

            _gl.GetProgram(Handle, GLEnum.LinkStatus, out var status);
            if (status == 0)
            {
                throw new Exception($"Shader Link Hatasi: {_gl.GetProgramInfoLog(Handle)}");
            }

            _gl.DetachShader(Handle, vertex);
            _gl.DetachShader(Handle, fragment);
            _gl.DeleteShader(vertex);
            _gl.DeleteShader(fragment);
        }

        private uint CompileShader(ShaderType type, string source)
        {
            uint shader = _gl.CreateShader(type);
            _gl.ShaderSource(shader, source);
            _gl.CompileShader(shader);

            // Bazi suruculer basarili derlemede de uyari yazar; sonucu durum koduna gore kontrol et.
            _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
            if (status == 0)
            {
                string infoLog = _gl.GetShaderInfoLog(shader);
                throw new Exception($"{type} Derleme Hatasi: {infoLog}");
            }
            return shader;
        }

        public void Use() => _gl.UseProgram(Handle);

        public unsafe void SetMatrix4(string name, Matrix4x4 value)
        {
            int location = _gl.GetUniformLocation(Handle, name);
            if (location != -1)
                _gl.UniformMatrix4(location, 1, false, (float*)&value);
        }

        public void SetVector3(string name, Vector3 value)
        {
            int location = _gl.GetUniformLocation(Handle, name);
            if (location != -1)
                _gl.Uniform3(location, value.X, value.Y, value.Z);
        }

        public void SetInt(string name, int value)
        {
            int location = _gl.GetUniformLocation(Handle, name);
            if (location != -1)
                _gl.Uniform1(location, value);
        }

        public void SetFloat(string name, float value)
        {
            int location = _gl.GetUniformLocation(Handle, name);
            if (location != -1)
                _gl.Uniform1(location, value);
        }

        public void SetBool(string name, bool value)
        {
            int location = _gl.GetUniformLocation(Handle, name);
            if (location != -1)
                _gl.Uniform1(location, value ? 1 : 0);
        }

        public void Dispose() => _gl.DeleteProgram(Handle);
    }
}