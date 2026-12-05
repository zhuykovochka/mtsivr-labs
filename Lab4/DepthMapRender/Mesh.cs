namespace DepthMapRender;

// оболочка: вершины и треугольники
public sealed class Mesh
{
    public List<Vec3> Vertices { get; } = new();
    // каждая грань - три номера вершин
    public List<int[]> Faces { get; } = new();
    // нормали вершин (среднее по граням)
    public Vec3[] VertexNormals { get; private set; } = Array.Empty<Vec3>();
    // нормали граней
    public Vec3[] FaceNormals { get; private set; } = Array.Empty<Vec3>();

    public Vec3 ComputeFaceNormal(int f)
    {
        var t = Faces[f];
        Vec3 a = Vertices[t[0]], b = Vertices[t[1]], c = Vertices[t[2]];
        return Vec3.Cross(b - a, c - a).Normalized();
    }

    // считаем нормали граней и вершин
    public void ComputeNormals()
    {
        FaceNormals = new Vec3[Faces.Count];
        var acc = new Vec3[Vertices.Count];
        for (int f = 0; f < Faces.Count; f++)
        {
            var t = Faces[f];
            Vec3 a = Vertices[t[0]], b = Vertices[t[1]], c = Vertices[t[2]];
            Vec3 raw = Vec3.Cross(b - a, c - a);
            FaceNormals[f] = raw.Normalized();
            for (int k = 0; k < 3; k++) acc[t[k]] = acc[t[k]] + raw;
        }
        VertexNormals = new Vec3[Vertices.Count];
        for (int v = 0; v < acc.Length; v++) VertexNormals[v] = acc[v].Normalized();
    }

    // границы по x, y, z
    public (Vec3 Min, Vec3 Max) Bounds()
    {
        var mn = new Vec3(double.MaxValue, double.MaxValue, double.MaxValue);
        var mx = new Vec3(double.MinValue, double.MinValue, double.MinValue);
        foreach (var v in Vertices)
        {
            mn = new Vec3(Math.Min(mn.X, v.X), Math.Min(mn.Y, v.Y), Math.Min(mn.Z, v.Z));
            mx = new Vec3(Math.Max(mx.X, v.X), Math.Max(mx.Y, v.Y), Math.Max(mx.Z, v.Z));
        }
        return (mn, mx);
    }
}

public static class MeshBuilder
{
    // строим сетку из карты глубины
    public static Mesh Build(DepthMap map, double zScale)
    {
        var (_, zMax, _) = map.Statistics();
        int h = map.Height, w = map.Width;
        var mesh = new Mesh();

        // 1. помечаем пиксели, которые войдут в сетку
        var used = new bool[h, w];
        for (int i = 0; i < h - 1; i++)
            for (int j = 0; j < w - 1; j++)
            {
                if (!CellValid(map, i, j)) continue;
                used[i, j] = true; used[i, j + 1] = true;
                used[i + 1, j] = true; used[i + 1, j + 1] = true;
            }

        // 2. нумеруем вершины
        var index = new int[h, w];
        for (int i = 0; i < h; i++)
            for (int j = 0; j < w; j++)
            {
                index[i, j] = -1;
                if (!used[i, j]) continue;
                index[i, j] = mesh.Vertices.Count;
                mesh.Vertices.Add(new Vec3(j, h - 1 - i, (zMax - map.Data[i, j]) * zScale));
            }

        // 3. на каждую ячейку две грани (против часовой стрелки)
        for (int i = 0; i < h - 1; i++)
            for (int j = 0; j < w - 1; j++)
            {
                if (!CellValid(map, i, j)) continue;
                int p00 = index[i, j], p01 = index[i, j + 1];
                int p10 = index[i + 1, j], p11 = index[i + 1, j + 1];
                mesh.Faces.Add(new[] { p10, p11, p01 });
                mesh.Faces.Add(new[] { p10, p01, p00 });
            }

        mesh.ComputeNormals();
        return mesh;
    }

    private static bool CellValid(DepthMap m, int i, int j) =>
        m.IsValid(i, j) && m.IsValid(i, j + 1) && m.IsValid(i + 1, j) && m.IsValid(i + 1, j + 1);
}
