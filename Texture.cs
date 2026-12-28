using Silk.NET.OpenGL;
using StbImageSharp;

namespace DeepSeaTreasureHunt;

/// <summary>
/// Wraps an OpenGL 2D texture loaded via StbImageSharp or generated procedurally.
/// </summary>
public sealed class Texture : IDisposable
{
    private readonly GL _gl;
    private readonly uint _handle;
    private bool _disposed;

    public int Width { get; }
    public int Height { get; }

    private unsafe Texture(GL gl, byte[] rgbaPixels, int width, int height, bool repeat = true)
    {
        _gl = gl;
        Width = width;
        Height = height;

        _handle = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, _handle);

        fixed (byte* ptr = rgbaPixels)
        {
            _gl.TexImage2D(
                TextureTarget.Texture2D,
                0,
                InternalFormat.Rgba8,
                (uint)width,
                (uint)height,
                0,
                PixelFormat.Rgba,
                PixelType.UnsignedByte,
                ptr);
        }

        int wrapMode = repeat ? (int)GLEnum.Repeat : (int)GLEnum.ClampToEdge;
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, wrapMode);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, wrapMode);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);

        _gl.GenerateMipmap(TextureTarget.Texture2D);
        _gl.BindTexture(TextureTarget.Texture2D, 0);
    }

    /// <summary>
    /// Loads a 2D image texture (.png / .jpg) relative to AppContext.BaseDirectory using StbImageSharp.
    /// </summary>
    public static Texture LoadFromFile(GL gl, string relativePath, bool flipVertically = true, bool repeat = true)
    {
        string fullPath = Path.IsPathRooted(relativePath)
            ? relativePath
            : Path.Combine(AppContext.BaseDirectory, relativePath);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Texture file not found: {fullPath}");

        StbImage.stbi_set_flip_vertically_on_load(flipVertically ? 1 : 0);

        using FileStream stream = File.OpenRead(fullPath);
        ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);

        return new Texture(gl, image.Data, image.Width, image.Height, repeat);
    }

    /// <summary>
    /// Creates a seamless procedural deep-sea sandy seabed texture with subtle ripples and pebbles.
    /// </summary>
    public static Texture CreateSeabedTexture(GL gl, int size = 256)
    {
        byte[] data = new byte[size * size * 4];
        const float twoPi = MathF.PI * 2f;

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;

                // Seamless periodic sand ripples
                float wave1 = 0.5f + 0.5f * MathF.Sin((u * 4f + MathF.Sin(v * twoPi * 2f) * 0.18f) * twoPi);
                float wave2 = 0.5f + 0.5f * MathF.Sin((v * 3f + u * 2f) * twoPi);
                float grain = Hash2D(x, y);

                float blend = wave1 * 0.55f + wave2 * 0.25f + grain * 0.20f;

                // Dark deep-sea blue-teal sand (not glaring white)
                float r = Lerp(0.08f, 0.16f, blend);
                float g = Lerp(0.18f, 0.30f, blend);
                float b = Lerp(0.24f, 0.37f, blend);

                int idx = (y * size + x) * 4;
                data[idx + 0] = (byte)Math.Clamp((int)(r * 255f), 0, 255);
                data[idx + 1] = (byte)Math.Clamp((int)(g * 255f), 0, 255);
                data[idx + 2] = (byte)Math.Clamp((int)(b * 255f), 0, 255);
                data[idx + 3] = 255;
            }
        }

        return new Texture(gl, data, size, size, repeat: true);
    }

    public void Bind(TextureUnit unit = TextureUnit.Texture0)
    {
        _gl.ActiveTexture(unit);
        _gl.BindTexture(TextureTarget.Texture2D, _handle);
    }

    public void Unbind()
    {
        _gl.BindTexture(TextureTarget.Texture2D, 0);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float Hash2D(int x, int y)
    {
        uint n = (uint)(x * 374761393 + y * 668265263);
        n = (n ^ (n >> 13)) * 1274126177u;
        return ((n ^ (n >> 16)) & 0xFFFFu) / 65535f;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gl.DeleteTexture(_handle);
    }
}
