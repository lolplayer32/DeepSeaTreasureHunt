using Silk.NET.OpenGL;

namespace DeepSeaTreasureHunt;

/// <summary>
/// Wraps an indexed OpenGL mesh with interleaved vertex attributes:
/// Position (vec3), Normal (vec3), TexCoord (vec2) -> 8 floats per vertex.
/// </summary>
public sealed class GlObject : IDisposable
{
    public const int FloatsPerVertex = 8;

    private readonly GL _gl;
    private readonly uint _vao;
    private readonly uint _vbo;
    private readonly uint _ebo;
    private readonly uint _indexCount;
    private bool _disposed;

    public unsafe GlObject(GL gl, float[] vertices, uint[] indices)
    {
        _gl = gl;
        _indexCount = (uint)indices.Length;

        _vao = _gl.GenVertexArray();
        _vbo = _gl.GenBuffer();
        _ebo = _gl.GenBuffer();

        _gl.BindVertexArray(_vao);

        _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        fixed (float* vPtr = vertices)
        {
            _gl.BufferData(
                BufferTargetARB.ArrayBuffer,
                (nuint)(vertices.Length * sizeof(float)),
                vPtr,
                BufferUsageARB.StaticDraw);
        }

        _gl.BindBuffer(BufferTargetARB.ElementArrayBuffer, _ebo);
        fixed (uint* iPtr = indices)
        {
            _gl.BufferData(
                BufferTargetARB.ElementArrayBuffer,
                (nuint)(indices.Length * sizeof(uint)),
                iPtr,
                BufferUsageARB.StaticDraw);
        }

        const uint stride = FloatsPerVertex * sizeof(float);

        // location 0: aPos (vec3)
        _gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, (void*)0);
        _gl.EnableVertexAttribArray(0);

        // location 1: aNormal (vec3)
        _gl.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, (void*)(3 * sizeof(float)));
        _gl.EnableVertexAttribArray(1);

        // location 2: aTexCoord (vec2)
        _gl.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, (void*)(6 * sizeof(float)));
        _gl.EnableVertexAttribArray(2);

        _gl.BindVertexArray(0);
    }

    public unsafe void Render()
    {
        _gl.BindVertexArray(_vao);
        _gl.DrawElements(PrimitiveType.Triangles, _indexCount, DrawElementsType.UnsignedInt, null);
        _gl.BindVertexArray(0);
    }

    /// <summary>
    /// Creates a flat seabed plane at y = 0 with tiled UV coordinates and upward normals.
    /// </summary>
    public static GlObject CreateSeabed(GL gl, float size = 140f, int subdivisions = 40, float uvRepeat = 16f)
    {
        int vertsPerSide = subdivisions + 1;
        float[] vertices = new float[vertsPerSide * vertsPerSide * FloatsPerVertex];
        uint[] indices = new uint[subdivisions * subdivisions * 6];

        float half = size * 0.5f;
        float step = size / subdivisions;

        int vIdx = 0;
        for (int z = 0; z < vertsPerSide; z++)
        {
            for (int x = 0; x < vertsPerSide; x++)
            {
                float px = -half + x * step;
                float pz = -half + z * step;
                float u = (float)x / subdivisions * uvRepeat;
                float v = (float)z / subdivisions * uvRepeat;

                // Position (y = 0)
                vertices[vIdx++] = px;
                vertices[vIdx++] = 0f;
                vertices[vIdx++] = pz;

                // Normal (+Y)
                vertices[vIdx++] = 0f;
                vertices[vIdx++] = 1f;
                vertices[vIdx++] = 0f;

                // TexCoord
                vertices[vIdx++] = u;
                vertices[vIdx++] = v;
            }
        }

        int iIdx = 0;
        for (int z = 0; z < subdivisions; z++)
        {
            for (int x = 0; x < subdivisions; x++)
            {
                uint topLeft = (uint)(z * vertsPerSide + x);
                uint topRight = topLeft + 1;
                uint bottomLeft = (uint)((z + 1) * vertsPerSide + x);
                uint bottomRight = bottomLeft + 1;

                // Counter-clockwise winding viewed from +Y
                indices[iIdx++] = topLeft;
                indices[iIdx++] = bottomLeft;
                indices[iIdx++] = topRight;

                indices[iIdx++] = topRight;
                indices[iIdx++] = bottomLeft;
                indices[iIdx++] = bottomRight;
            }
        }

        return new GlObject(gl, vertices, indices);
    }

    /// <summary>
    /// Creates a box centered at the origin with per-face normals and UVs.
    /// </summary>
    public static GlObject CreateBox(GL gl, float width = 1f, float height = 1f, float depth = 1f)
    {
        float hx = width * 0.5f;
        float hy = height * 0.5f;
        float hz = depth * 0.5f;

        float[] vertices =
        {
            // Front (+Z)
            -hx, -hy,  hz,   0f,  0f,  1f,   0f, 0f,
             hx, -hy,  hz,   0f,  0f,  1f,   1f, 0f,
             hx,  hy,  hz,   0f,  0f,  1f,   1f, 1f,
            -hx,  hy,  hz,   0f,  0f,  1f,   0f, 1f,

            // Back (-Z)
             hx, -hy, -hz,   0f,  0f, -1f,   0f, 0f,
            -hx, -hy, -hz,   0f,  0f, -1f,   1f, 0f,
            -hx,  hy, -hz,   0f,  0f, -1f,   1f, 1f,
             hx,  hy, -hz,   0f,  0f, -1f,   0f, 1f,

            // Left (-X)
            -hx, -hy, -hz,  -1f,  0f,  0f,   0f, 0f,
            -hx, -hy,  hz,  -1f,  0f,  0f,   1f, 0f,
            -hx,  hy,  hz,  -1f,  0f,  0f,   1f, 1f,
            -hx,  hy, -hz,  -1f,  0f,  0f,   0f, 1f,

            // Right (+X)
             hx, -hy,  hz,   1f,  0f,  0f,   0f, 0f,
             hx, -hy, -hz,   1f,  0f,  0f,   1f, 0f,
             hx,  hy, -hz,   1f,  0f,  0f,   1f, 1f,
             hx,  hy,  hz,   1f,  0f,  0f,   0f, 1f,

            // Top (+Y)
            -hx,  hy,  hz,   0f,  1f,  0f,   0f, 0f,
             hx,  hy,  hz,   0f,  1f,  0f,   1f, 0f,
             hx,  hy, -hz,   0f,  1f,  0f,   1f, 1f,
            -hx,  hy, -hz,   0f,  1f,  0f,   0f, 1f,

            // Bottom (-Y)
            -hx, -hy, -hz,   0f, -1f,  0f,   0f, 0f,
             hx, -hy, -hz,   0f, -1f,  0f,   1f, 0f,
             hx, -hy,  hz,   0f, -1f,  0f,   1f, 1f,
            -hx, -hy,  hz,   0f, -1f,  0f,   0f, 1f,
        };

        uint[] indices = new uint[36];
        for (uint face = 0; face < 6; face++)
        {
            uint vBase = face * 4;
            uint iBase = face * 6;
            indices[iBase + 0] = vBase + 0;
            indices[iBase + 1] = vBase + 1;
            indices[iBase + 2] = vBase + 2;
            indices[iBase + 3] = vBase + 2;
            indices[iBase + 4] = vBase + 3;
            indices[iBase + 5] = vBase + 0;
        }

        return new GlObject(gl, vertices, indices);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gl.DeleteBuffer(_vbo);
        _gl.DeleteBuffer(_ebo);
        _gl.DeleteVertexArray(_vao);
    }
}
