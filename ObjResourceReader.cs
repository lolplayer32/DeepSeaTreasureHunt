using System.Globalization;
using Silk.NET.Maths;
using Silk.NET.OpenGL;

namespace DeepSeaTreasureHunt;

/// <summary>
/// Robust Wavefront .obj parser supporting:
/// - v, vt, vn records
/// - All 4 face formats: v, v/vt, v//vn, v/vt/vn
/// - Negative (relative) indices
/// - N-gon faces via triangle-fan triangulation
/// - Automatic face normal calculation when vn is missing
/// - Automatic centering and uniform scaling to a target max extent
/// </summary>
public static class ObjResourceReader
{
    private readonly record struct FaceCorner(int V, int Vt, int Vn);

    public sealed record LoadedMeshData(float[] Vertices, uint[] Indices, Vector3D<float> NormalizedSize);

    public static GlObject Load(GL gl, string relativePath, float targetMaxExtent = 2.0f)
    {
        string fullPath = Path.IsPathRooted(relativePath)
            ? relativePath
            : Path.Combine(AppContext.BaseDirectory, relativePath);

        LoadedMeshData data = ParseFile(fullPath, targetMaxExtent);
        return new GlObject(gl, data.Vertices, data.Indices);
    }

    public static LoadedMeshData ParseFile(string fullPath, float targetMaxExtent = 2.0f)
    {
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"OBJ model file not found: {fullPath}");

        List<Vector3D<float>> positions = new();
        List<Vector2D<float>> texCoords = new();
        List<Vector3D<float>> normals = new();
        List<(FaceCorner A, FaceCorner B, FaceCorner C)> triangles = new();

        foreach (string rawLine in File.ReadLines(fullPath))
        {
            string line = rawLine;
            int commentIdx = line.IndexOf('#');
            if (commentIdx >= 0)
                line = line[..commentIdx];

            line = line.Trim();
            if (line.Length == 0)
                continue;

            string[] tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
                continue;

            switch (tokens[0])
            {
                case "v" when tokens.Length >= 4:
                    positions.Add(new Vector3D<float>(
                        ParseFloat(tokens[1]),
                        ParseFloat(tokens[2]),
                        ParseFloat(tokens[3])));
                    break;

                case "vt" when tokens.Length >= 2:
                    float u = ParseFloat(tokens[1]);
                    float v = tokens.Length >= 3 ? ParseFloat(tokens[2]) : 0f;
                    texCoords.Add(new Vector2D<float>(u, v));
                    break;

                case "vn" when tokens.Length >= 4:
                    Vector3D<float> n = new(
                        ParseFloat(tokens[1]),
                        ParseFloat(tokens[2]),
                        ParseFloat(tokens[3]));
                    normals.Add(n.LengthSquared > 1e-10f ? Vector3D.Normalize(n) : Vector3D<float>.UnitY);
                    break;

                case "f" when tokens.Length >= 4:
                {
                    int cornerCount = tokens.Length - 1;
                    FaceCorner[] face = new FaceCorner[cornerCount];
                    bool validFace = true;

                    for (int i = 0; i < cornerCount; i++)
                    {
                        if (!TryParseFaceCorner(tokens[i + 1], positions.Count, texCoords.Count, normals.Count, out face[i]))
                        {
                            validFace = false;
                            break;
                        }
                    }

                    if (!validFace)
                        continue;

                    // Triangle fan triangulation for quads and n-gons
                    for (int i = 1; i < cornerCount - 1; i++)
                    {
                        triangles.Add((face[0], face[i], face[i + 1]));
                    }
                    break;
                }
            }
        }

        if (positions.Count == 0 || triangles.Count == 0)
            throw new InvalidDataException($"OBJ file contains no valid geometry: {fullPath}");

        // Compute bounding box and normalize (center & uniform scale to targetMaxExtent)
        Vector3D<float> min = positions[0];
        Vector3D<float> max = positions[0];
        for (int i = 1; i < positions.Count; i++)
        {
            Vector3D<float> p = positions[i];
            min = new Vector3D<float>(MathF.Min(min.X, p.X), MathF.Min(min.Y, p.Y), MathF.Min(min.Z, p.Z));
            max = new Vector3D<float>(MathF.Max(max.X, p.X), MathF.Max(max.Y, p.Y), MathF.Max(max.Z, p.Z));
        }

        Vector3D<float> center = (min + max) * 0.5f;
        Vector3D<float> extent = max - min;
        float maxExtent = MathF.Max(extent.X, MathF.Max(extent.Y, extent.Z));
        float scale = maxExtent > 1e-6f ? targetMaxExtent / maxExtent : 1f;

        for (int i = 0; i < positions.Count; i++)
        {
            positions[i] = (positions[i] - center) * scale;
        }

        Vector3D<float> normalizedSize = extent * scale;

        // Build interleaved vertex + index buffers
        List<float> vertexData = new(triangles.Count * 3 * GlObject.FloatsPerVertex);
        List<uint> indexData = new(triangles.Count * 3);
        Dictionary<FaceCorner, uint> uniqueVertexMap = new();

        foreach (var (a, b, c) in triangles)
        {
            Vector3D<float> pa = positions[a.V];
            Vector3D<float> pb = positions[b.V];
            Vector3D<float> pc = positions[c.V];

            Vector3D<float> fallbackNormal = Vector3D<float>.UnitY;
            if (a.Vn < 0 || b.Vn < 0 || c.Vn < 0)
            {
                Vector3D<float> cross = Vector3D.Cross(pb - pa, pc - pa);
                if (cross.LengthSquared > 1e-10f)
                    fallbackNormal = Vector3D.Normalize(cross);
            }

            EmitCorner(a, pa, fallbackNormal);
            EmitCorner(b, pb, fallbackNormal);
            EmitCorner(c, pc, fallbackNormal);
        }

        void EmitCorner(FaceCorner corner, Vector3D<float> pos, Vector3D<float> fallbackNormal)
        {
            if (corner.Vn >= 0 && uniqueVertexMap.TryGetValue(corner, out uint existingIdx))
            {
                indexData.Add(existingIdx);
                return;
            }

            Vector3D<float> normal = corner.Vn >= 0 ? normals[corner.Vn] : fallbackNormal;
            Vector2D<float> uv = corner.Vt >= 0 ? texCoords[corner.Vt] : Vector2D<float>.Zero;

            uint newIdx = (uint)(vertexData.Count / GlObject.FloatsPerVertex);
            vertexData.Add(pos.X);
            vertexData.Add(pos.Y);
            vertexData.Add(pos.Z);
            vertexData.Add(normal.X);
            vertexData.Add(normal.Y);
            vertexData.Add(normal.Z);
            vertexData.Add(uv.X);
            vertexData.Add(uv.Y);

            indexData.Add(newIdx);
            if (corner.Vn >= 0)
                uniqueVertexMap[corner] = newIdx;
        }

        return new LoadedMeshData(vertexData.ToArray(), indexData.ToArray(), normalizedSize);
    }

    private static bool TryParseFaceCorner(
        string token,
        int posCount,
        int uvCount,
        int normCount,
        out FaceCorner corner)
    {
        corner = default;
        string[] parts = token.Split('/');

        if (parts.Length == 0 || !TryResolveIndex(parts[0], posCount, out int vIdx))
            return false;

        int vtIdx = -1;
        if (parts.Length >= 2 && parts[1].Length > 0)
        {
            if (!TryResolveIndex(parts[1], uvCount, out vtIdx))
                vtIdx = -1;
        }

        int vnIdx = -1;
        if (parts.Length >= 3 && parts[2].Length > 0)
        {
            if (!TryResolveIndex(parts[2], normCount, out vnIdx))
                vnIdx = -1;
        }

        corner = new FaceCorner(vIdx, vtIdx, vnIdx);
        return true;
    }

    private static bool TryResolveIndex(string text, int count, out int zeroBasedIndex)
    {
        zeroBasedIndex = -1;
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int raw) || raw == 0)
            return false;

        int resolved = raw > 0 ? raw - 1 : count + raw;
        if (resolved < 0 || resolved >= count)
            return false;

        zeroBasedIndex = resolved;
        return true;
    }

    private static float ParseFloat(string s) =>
        float.Parse(s, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture);
}
