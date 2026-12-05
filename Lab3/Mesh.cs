namespace DepthMapToStl;

// вектор из трёх чисел
public readonly record struct Vec3(double X, double Y, double Z)
{
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static Vec3 Cross(Vec3 a, Vec3 b) =>
        new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

    public Vec3 Normalized()
    {
        double len = Length;
        return len > 0 ? new Vec3(X / len, Y / len, Z / len) : this;
    }
}

// треугольник: три вершины и нормаль
public readonly record struct Triangle(Vec3 A, Vec3 B, Vec3 C, Vec3 Normal);

public static class MeshBuilder
{
    // строим треугольники: каждая ячейка из 4 точек даёт два
    public static List<Triangle> Build(DepthMap map)
    {
        var (_, zMax, _) = map.Statistics();
        var triangles = new List<Triangle>();

        Vec3 V(int i, int j) => new(j, map.Height - 1 - i, zMax - map.Data[i, j]);

        for (int i = 0; i < map.Height - 1; i++)
        {
            for (int j = 0; j < map.Width - 1; j++)
            {
                if (!map.IsValid(i, j) || !map.IsValid(i, j + 1) ||
                    !map.IsValid(i + 1, j) || !map.IsValid(i + 1, j + 1))
                    continue;

                Vec3 p00 = V(i, j), p01 = V(i, j + 1);
                Vec3 p10 = V(i + 1, j), p11 = V(i + 1, j + 1);

                // вершины против часовой стрелки, если смотреть сверху
                triangles.Add(Make(p10, p11, p01));
                triangles.Add(Make(p10, p01, p00));
            }
        }
        return triangles;
    }

    private static Triangle Make(Vec3 a, Vec3 b, Vec3 c) =>
        new(a, b, c, Vec3.Cross(b - a, c - a).Normalized());
}

