using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace DeepSeaTreasureHunt;

public sealed class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;
    private readonly Dictionary<string, int> _uniformCache = new();
    private bool _disposed;

    public ShaderProgram(GL gl, string vertexRelativePath, string fragmentRelativePath)
    {
        _gl = gl;

        string vertexPath = Path.Combine(AppContext.BaseDirectory, vertexRelativePath);
        string fragmentPath = Path.Combine(AppContext.BaseDirectory, fragmentRelativePath);

        if (!File.Exists(vertexPath))
            throw new FileNotFoundException($"Vertex shader not found: {vertexPath}");
        if (!File.Exists(fragmentPath))
            throw new FileNotFoundException($"Fragment shader not found: {fragmentPath}");

        string vertexSource = File.ReadAllText(vertexPath);
        string fragmentSource = File.ReadAllText(fragmentPath);

        uint vertexShader = CompileShader(ShaderType.VertexShader, vertexSource, vertexRelativePath);
        uint fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentSource, fragmentRelativePath);

        _handle = _gl.CreateProgram();
        _gl.AttachShader(_handle, vertexShader);
        _gl.AttachShader(_handle, fragmentShader);
        _gl.LinkProgram(_handle);

        _gl.GetProgram(_handle, GLEnum.LinkStatus, out int linkStatus);
        if (linkStatus == 0)
        {
            string infoLog = _gl.GetProgramInfoLog(_handle);
            _gl.DeleteShader(vertexShader);
            _gl.DeleteShader(fragmentShader);
            _gl.DeleteProgram(_handle);
            throw new Exception($"Shader program linking failed ({vertexRelativePath}, {fragmentRelativePath}): {infoLog}");
        }

        _gl.DetachShader(_handle, vertexShader);
        _gl.DetachShader(_handle, fragmentShader);
        _gl.DeleteShader(vertexShader);
        _gl.DeleteShader(fragmentShader);
    }

    private uint CompileShader(ShaderType type, string source, string label)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);

        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int status);
        if (status == 0)
        {
            string infoLog = _gl.GetShaderInfoLog(shader);
            _gl.DeleteShader(shader);
            throw new Exception($"Shader compilation failed ({label}): {infoLog}");
        }

        return shader;
    }

    public void Use() => _gl.UseProgram(_handle);

    private int GetUniformLocation(string name)
    {
        if (_uniformCache.TryGetValue(name, out int location))
            return location;

        location = _gl.GetUniformLocation(_handle, name);
        _uniformCache[name] = location;
        return location;
    }

    public unsafe void SetMatrix4(string name, Matrix4X4<float> value)
    {
        int loc = GetUniformLocation(name);
        if (loc == -1) return;
        _gl.UniformMatrix4(loc, 1, false, (float*)&value);
    }

    public unsafe void SetMatrix3(string name, Matrix3X3<float> value)
    {
        int loc = GetUniformLocation(name);
        if (loc == -1) return;
        _gl.UniformMatrix3(loc, 1, false, (float*)&value);
    }

    public void SetModelAndNormal(Matrix4X4<float> model)
    {
        SetMatrix4("uModel", model);
        SetMatrix3("uNormal", ComputeNormalMatrix(model));
    }

    public static Matrix3X3<float> ComputeNormalMatrix(Matrix4X4<float> model)
    {
        if (!Matrix4X4.Invert(model, out Matrix4X4<float> inverted))
            return Matrix3X3<float>.Identity;

        Matrix4X4<float> normalMat4 = Matrix4X4.Transpose(inverted);
        return new Matrix3X3<float>(
            normalMat4.M11, normalMat4.M12, normalMat4.M13,
            normalMat4.M21, normalMat4.M22, normalMat4.M23,
            normalMat4.M31, normalMat4.M32, normalMat4.M33
        );
    }

    public void SetVector3(string name, Vector3D<float> value)
    {
        int loc = GetUniformLocation(name);
        if (loc == -1) return;
        _gl.Uniform3(loc, value.X, value.Y, value.Z);
    }

    public void SetFloat(string name, float value)
    {
        int loc = GetUniformLocation(name);
        if (loc == -1) return;
        _gl.Uniform1(loc, value);
    }

    public void SetInt(string name, int value)
    {
        int loc = GetUniformLocation(name);
        if (loc == -1) return;
        _gl.Uniform1(loc, value);
    }

    public void SetBool(string name, bool value) => SetInt(name, value ? 1 : 0);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gl.DeleteProgram(_handle);
    }
}
