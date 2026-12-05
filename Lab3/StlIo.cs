using System.Globalization;
using System.Text;

namespace DepthMapToStl;

public static class StlIo
{
    private static string F(double v) => v.ToString("e7", CultureInfo.InvariantCulture);

    // запись в ASCII STL
    public static void WriteAscii(string path, string name, IReadOnlyList<Triangle> triangles)
    {
        using var w = new StreamWriter(path, false, new UTF8Encoding(false)) { NewLine = "\n" };
        w.WriteLine($"solid {name}");
        foreach (var t in triangles)
        {
            w.WriteLine($"  facet normal {F(t.Normal.X)} {F(t.Normal.Y)} {F(t.Normal.Z)}");
            w.WriteLine("    outer loop");
            w.WriteLine($"      vertex {F(t.A.X)} {F(t.A.Y)} {F(t.A.Z)}");
            w.WriteLine($"      vertex {F(t.B.X)} {F(t.B.Y)} {F(t.B.Z)}");
            w.WriteLine($"      vertex {F(t.C.X)} {F(t.C.Y)} {F(t.C.Z)}");
            w.WriteLine("    endloop");
            w.WriteLine("  endfacet");
        }
        w.WriteLine($"endsolid {name}");
    }

    // чтение ASCII STL
    public static List<Triangle> ReadAscii(string path)
    {
        var result = new List<Triangle>();
        var verts = new List<Vec3>(3);
        var normal = new Vec3();

        foreach (var raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.StartsWith("facet normal"))
            {
                var p = Split(line);
                normal = new Vec3(P(p[2]), P(p[3]), P(p[4]));
                verts.Clear();
            }
            else if (line.StartsWith("vertex"))
            {
                var p = Split(line);
                verts.Add(new Vec3(P(p[1]), P(p[2]), P(p[3])));
            }
            else if (line.StartsWith("endfacet"))
            {
                if (verts.Count != 3)
                    throw new InvalidDataException("В грани не три вершины");
                result.Add(new Triangle(verts[0], verts[1], verts[2], normal));
            }
        }
        return result;
    }

    private static string[] Split(string s) =>
        s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static double P(string s) =>
        double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

    // наибольшая разница между вершинами
    public static double MaxVertexDifference(IReadOnlyList<Triangle> a, IReadOnlyList<Triangle> b)
    {
        double max = 0;
        for (int k = 0; k < a.Count; k++)
        {
            max = Math.Max(max, Diff(a[k].A, b[k].A));
            max = Math.Max(max, Diff(a[k].B, b[k].B));
            max = Math.Max(max, Diff(a[k].C, b[k].C));
        }
        return max;

        static double Diff(Vec3 p, Vec3 q) =>
            Math.Max(Math.Abs(p.X - q.X), Math.Max(Math.Abs(p.Y - q.Y), Math.Abs(p.Z - q.Z)));
    }
}

