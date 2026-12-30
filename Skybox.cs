using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace DeepSeaTreasureHunt;

/// <summary>
/// Deep-sea underwater CubeMap skybox centered around the camera and rendered with DepthFunc.Lequal.
/// </summary>
public sealed class Skybox : IDisposable
{
    private readonly GL _gl;
    private readonly ShaderProgram _shader;
    private readonly uint _vao;
    private readonly uint _vbo;
    private readonly uint _cubemapTexture;
    private bool _disposed;

    private static readonly float[] CubeVertices =
    {
        // Back (-Z)
        -1f,  1f, -1f,  -1f, -1f, -1f,   1f, -1f, -1f,
         1f, -1f, -1f,   1f,  1f, -1f,  -1f,  1f, -1f,

        // Left (-X)
        -1f, -1f,  1f,  -1f, -1f, -1f,  -1f,  1f, -1f,
        -1f,  1f, -1f,  -1f,  1f,  1f,  -1f, -1f,  1f,

        // Right (+X)
         1f, -1f, -1f,   1f, -1f,  1f,   1f,  1f,  1f,
         1f,  1f,  1f,   1f,  1f, -1f,   1f, -1f, -1f,

        // Front (+Z)
        -1f, -1f,  1f,  -1f,  1f,  1f,   1f,  1f,  1f,
         1f,  1f,  1f,   1f, -1f,  1f,  -1f, -1f,  1f,

        // Top (+Y)
        -1f,  1f, -1f,   1f,  1f, -1f,   1f,  1f,  1f,
         1f,  1f,  1f,  -1f,  1f,  1f,  -1f,  1f, -1f,

        // Bottom (-Y)
        -1f, -1f, -1f,  -1f, -1f,  1f,   1f, -1f, -1f,
         1f, -1f, -1f,  -1f, -1f,  1f,   1f, -1f,  1f
    };

    public unsafe Skybox(GL gl, int faceResolution = 256)
    {
        _gl = gl;
        _shader = new ShaderProgram(_gl, Path.Combine("Shaders", "skybox.vert"), Path.Combine("Shaders", "skybox.frag"));

        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();

        _gl.BindVertexArray(_vao);
        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        fixed (float* ptr = CubeVertices)
        {
            _gl.BufferData(
                BufferTargetARB.ArrayBuffer,
                (nuint)(CubeVertices.Length * sizeof(float)),
                ptr,
                BufferUsageARB.StaticDraw);
        }

        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), (void*)0);
        _gl.EnableVertexAttribArray(0);
        _gl.BindVertexArray(0);

        _cubemapTexture = CreateUnderwaterCubeMap(faceResolution);
    }

    private unsafe uint CreateUnderwaterCubeMap(int size)
    {
        uint tex = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.TextureCubeMap, tex);

        TextureTarget[] faces =
        {
            TextureTarget.TextureCubeMapPositiveX,
            TextureTarget.TextureCubeMapNegativeX,
            TextureTarget.TextureCubeMapPositiveY,
            TextureTarget.TextureCubeMapNegativeY,
            TextureTarget.TextureCubeMapPositiveZ,
            TextureTarget.TextureCubeMapNegativeZ
        };

        // Angled sunlight direction matching the scene's Phong light
        Vector3D<float> sunDir = Vector3D.Normalize(new Vector3D<float>(0.38f, 0.86f, 0.33f));

        Vector3D<float> abyssColor = new(0.01f, 0.05f, 0.11f);
        Vector3D<float> midDeepColor = new(0.03f, 0.14f, 0.26f);
        Vector3D<float> upperWaterColor = new(0.07f, 0.34f, 0.52f);
        Vector3D<float> surfaceGlowColor = new(0.32f, 0.78f, 0.88f);

        byte[] pixels = new byte[size * size * 3];

        for (int faceIdx = 0; faceIdx < 6; faceIdx++)
        {
            int p = 0;
            for (int y = 0; y < size; y++)
            {
                float v = 2f * (y + 0.5f) / size - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = 2f * (x + 0.5f) / size - 1f;
                    Vector3D<float> dir = Vector3D.Normalize(GetCubeDirection(faceIdx, u, v));

                    // Vertical deep-sea gradient
                    Vector3D<float> color;
                    if (dir.Y < 0f)
                    {
                        float t = Math.Clamp(-dir.Y * 1.4f, 0f, 1f);
                        color = Lerp(midDeepColor, abyssColor, t);
                    }
                    else
                    {
                        float t = MathF.Pow(Math.Clamp(dir.Y, 0f, 1f), 0.72f);
                        color = Lerp(midDeepColor, upperWaterColor, t);
                    }

                    // Shimmering ocean surface caustics overhead
                    if (dir.Y > 0.05f)
                    {
                        float sx = dir.X / (dir.Y + 0.35f);
                        float sz = dir.Z / (dir.Y + 0.35f);
                        float caustic =
                            0.5f + 0.25f * MathF.Sin(sx * 7.5f + MathF.Sin(sz * 6.0f)) +
                            0.25f * MathF.Cos(sz * 8.5f - MathF.Cos(sx * 5.0f));
                        float surfaceMask = MathF.Pow(Math.Clamp(dir.Y, 0f, 1f), 2.2f);
                        color += surfaceGlowColor * (caustic * surfaceMask * 0.42f);
                    }

                    // Angled underwater sun glow and soft volumetric light shafts
                    float sunDot = MathF.Max(0f, Vector3D.Dot(dir, sunDir));
                    float sunHalo = MathF.Pow(sunDot, 10f) * 0.45f + MathF.Pow(sunDot, 48f) * 0.55f;
                    color += new Vector3D<float>(0.45f, 0.85f, 0.95f) * sunHalo;

                    // Subtle descending god-rays around upper horizon
                    float azimuth = MathF.Atan2(dir.Z, dir.X);
                    float rayPattern = MathF.Pow(0.5f + 0.5f * MathF.Sin(azimuth * 9f + dir.Y * 2.5f) * MathF.Cos(azimuth * 5f - 0.8f), 3f);
                    float rayBand = Math.Clamp(1f - MathF.Abs(dir.Y - 0.35f) * 2.0f, 0f, 1f);
                    color += new Vector3D<float>(0.10f, 0.30f, 0.42f) * (rayPattern * rayBand * 0.38f);

                    pixels[p++] = (byte)Math.Clamp((int)(color.X * 255f), 0, 255);
                    pixels[p++] = (byte)Math.Clamp((int)(color.Y * 255f), 0, 255);
                    pixels[p++] = (byte)Math.Clamp((int)(color.Z * 255f), 0, 255);
                }
            }

            fixed (byte* ptr = pixels)
            {
                _gl.TexImage2D(
                    faces[faceIdx],
                    0,
                    InternalFormat.Rgb8,
                    (uint)size,
                    (uint)size,
                    0,
                    PixelFormat.Rgb,
                    PixelType.UnsignedByte,
                    ptr);
            }
        }

        _gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
        _gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        _gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        _gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
        _gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureWrapR, (int)GLEnum.ClampToEdge);
        _gl.BindTexture(TextureTarget.TextureCubeMap, 0);

        return tex;
    }

    private static Vector3D<float> GetCubeDirection(int faceIndex, float u, float v) => faceIndex switch
    {
        0 => new Vector3D<float>( 1f, -v, -u), // +X
        1 => new Vector3D<float>(-1f, -v,  u), // -X
        2 => new Vector3D<float>( u,  1f,  v), // +Y
        3 => new Vector3D<float>( u, -1f, -v), // -Y
        4 => new Vector3D<float>( u, -v,  1f), // +Z
        _ => new Vector3D<float>(-u, -v, -1f)  // -Z
    };

    private static Vector3D<float> Lerp(Vector3D<float> a, Vector3D<float> b, float t) => a + (b - a) * t;

    public void Render(Matrix4X4<float> view, Matrix4X4<float> projection)
    {
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.DepthMask(false);

        _shader.Use();
        _shader.SetMatrix4("uView", view);
        _shader.SetMatrix4("uProjection", projection);
        _shader.SetInt("uSkybox", 0);

        _gl.BindVertexArray(_vao);
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.TextureCubeMap, _cubemapTexture);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 36);
        _gl.BindVertexArray(0);

        _gl.DepthMask(true);
        _gl.DepthFunc(DepthFunction.Less);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gl.DeleteTexture(_cubemapTexture);
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteVertexArray(_vao);
        _shader.Dispose();
    }
}
