using System.Globalization;
using System.Security;
using System.Text;

namespace DepthMapRender;

public static class MeshIo
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static readonly string[] SupportedFormats = { "stl", "obj", "ply", "vrml", "amf" };

    private static string F(double v) => v.ToString("F6", Inv);
    private static string E(double v) => v.ToString("e7", Inv);

    private static StreamWriter Open(string path) =>
        new StreamWriter(path, false, new UTF8Encoding(false)) { NewLine = "\n" };

    // запись в выбранный формат
    public static void Write(string path, string format, Mesh mesh, string name)
    {
        switch (format.Trim().ToLowerInvariant())
        {
            case "stl": WriteStl(path, mesh, name); break;
            case "obj": WriteObj(path, mesh, name); break;
            case "ply": WritePly(path, mesh); break;
            case "vrml":
            case "wrl": WriteVrml(path, mesh); break;
            case "amf": WriteAmf(path, mesh, name); break;
            default:
                throw new ArgumentException("Неизвестный формат '" + format +
                    "'. Допустимо: " + string.Join(", ", SupportedFormats));
        }
    }

    // чтение (только stl, obj, ply)
    public static Mesh? Read(string path, string format)
    {
        switch (format.Trim().ToLowerInvariant())
        {
            case "stl": return ReadStl(path);
            case "obj": return ReadObj(path);
            case "ply": return ReadPly(path);
            default: return null;
        }
    }

    // STL (текст)
    private static void WriteStl(string path, Mesh m, string name)
    {
        using var w = Open(path);
        w.WriteLine("solid " + name);
        for (int f = 0; f < m.Faces.Count; f++)
        {
            var t = m.Faces[f];
            Vec3 n = m.FaceNormals[f];
            w.WriteLine("  facet normal " + E(n.X) + " " + E(n.Y) + " " + E(n.Z));
            w.WriteLine("    outer loop");
            for (int k = 0; k < 3; k++)
            {
                Vec3 p = m.Vertices[t[k]];
                w.WriteLine("      vertex " + E(p.X) + " " + E(p.Y) + " " + E(p.Z));
            }
            w.WriteLine("    endloop");
            w.WriteLine("  endfacet");
        }
        w.WriteLine("endsolid " + name);
    }

    private static Mesh ReadStl(string path)
    {
        var mesh = new Mesh();
        // одинаковые вершины объединяем по координатам
        var map = new Dictionary<(long, long, long), int>();
        var face = new List<int>(3);
        foreach (var raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.StartsWith("facet"))
            {
                face.Clear();
            }
            else if (line.StartsWith("vertex"))
            {
                var p = Split(line);
                var v = new Vec3(P(p[1]), P(p[2]), P(p[3]));
                var key = ((long)Math.Round(v.X * 1000.0), (long)Math.Round(v.Y * 1000.0), (long)Math.Round(v.Z * 1000.0));
                if (!map.TryGetValue(key, out int idx))
                {
                    idx = mesh.Vertices.Count;
                    mesh.Vertices.Add(v);
                    map[key] = idx;
                }
                face.Add(idx);
            }
            else if (line.StartsWith("endfacet"))
            {
                if (face.Count != 3) throw new InvalidDataException("В грани STL не три вершины");
                mesh.Faces.Add(new[] { face[0], face[1], face[2] });
            }
        }
        mesh.ComputeNormals();
        return mesh;
    }

    // OBJ
    private static void WriteObj(string path, Mesh m, string name)
    {
        using var w = Open(path);
        w.WriteLine("# Wavefront OBJ, DepthMapRender (ЛР4, вариант 11)");
        w.WriteLine("o " + name);
        foreach (var v in m.Vertices) w.WriteLine("v " + F(v.X) + " " + F(v.Y) + " " + F(v.Z));
        foreach (var n in m.VertexNormals) w.WriteLine("vn " + F(n.X) + " " + F(n.Y) + " " + F(n.Z));
        foreach (var t in m.Faces)
        {
            // в OBJ номера идут с единицы
            int a = t[0] + 1, b = t[1] + 1, c = t[2] + 1;
            w.WriteLine("f " + a + "//" + a + " " + b + "//" + b + " " + c + "//" + c);
        }
    }

    private static Mesh ReadObj(string path)
    {
        var mesh = new Mesh();
        foreach (var raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.StartsWith("v "))
            {
                var p = Split(line);
                mesh.Vertices.Add(new Vec3(P(p[1]), P(p[2]), P(p[3])));
            }
            else if (line.StartsWith("f "))
            {
                var p = Split(line);
                var idx = new List<int>();
                for (int k = 1; k < p.Length; k++)
                    idx.Add(int.Parse(p[k].Split('/')[0], Inv) - 1);
                // если вершин больше трёх, делим на треугольники
                for (int k = 1; k + 1 < idx.Count; k++)
                    mesh.Faces.Add(new[] { idx[0], idx[k], idx[k + 1] });
            }
        }
        mesh.ComputeNormals();
        return mesh;
    }

    // PLY (текст)
    private static void WritePly(string path, Mesh m)
    {
        using var w = Open(path);
        w.WriteLine("ply");
        w.WriteLine("format ascii 1.0");
        w.WriteLine("comment DepthMapRender, LR4 variant 11");
        w.WriteLine("element vertex " + m.Vertices.Count);
        w.WriteLine("property float x");
        w.WriteLine("property float y");
        w.WriteLine("property float z");
        w.WriteLine("property float nx");
        w.WriteLine("property float ny");
        w.WriteLine("property float nz");
        w.WriteLine("element face " + m.Faces.Count);
        w.WriteLine("property list uchar int vertex_indices");
        w.WriteLine("end_header");
        for (int i = 0; i < m.Vertices.Count; i++)
        {
            Vec3 v = m.Vertices[i], n = m.VertexNormals[i];
            w.WriteLine(F(v.X) + " " + F(v.Y) + " " + F(v.Z) + " " + F(n.X) + " " + F(n.Y) + " " + F(n.Z));
        }
        foreach (var t in m.Faces) w.WriteLine("3 " + t[0] + " " + t[1] + " " + t[2]);
    }

    private static Mesh ReadPly(string path)
    {
        var mesh = new Mesh();
        var lines = File.ReadAllLines(path);
        int nv = 0, nf = 0, pos = 0;
        for (; pos < lines.Length; pos++)
        {
            string line = lines[pos].Trim();
            if (line.StartsWith("element vertex")) nv = int.Parse(Split(line)[2], Inv);
            else if (line.StartsWith("element face")) nf = int.Parse(Split(line)[2], Inv);
            else if (line == "end_header") { pos++; break; }
        }
        for (int i = 0; i < nv; i++, pos++)
        {
            var p = Split(lines[pos]);
            mesh.Vertices.Add(new Vec3(P(p[0]), P(p[1]), P(p[2])));
        }
        for (int i = 0; i < nf; i++, pos++)
        {
            var p = Split(lines[pos]);
            int cnt = int.Parse(p[0], Inv);
            var idx = new List<int>();
            for (int k = 1; k <= cnt; k++) idx.Add(int.Parse(p[k], Inv));
            // если вершин больше трёх, делим на треугольники
            for (int k = 1; k + 1 < idx.Count; k++)
                mesh.Faces.Add(new[] { idx[0], idx[k], idx[k + 1] });
        }
        mesh.ComputeNormals();
        return mesh;
    }

    // VRML
    private static void WriteVrml(string path, Mesh m)
    {
        using var w = Open(path);
        w.WriteLine("#VRML V2.0 utf8");
        w.WriteLine("# DepthMapRender, LR4 variant 11");
        w.WriteLine("Shape {");
        w.WriteLine("  appearance Appearance { material Material { diffuseColor 0.86 0.72 0.62 } }");
        w.WriteLine("  geometry IndexedFaceSet {");
        w.WriteLine("    solid FALSE");
        w.WriteLine("    coord Coordinate { point [");
        foreach (var v in m.Vertices) w.WriteLine("      " + F(v.X) + " " + F(v.Y) + " " + F(v.Z) + ",");
        w.WriteLine("    ] }");
        w.WriteLine("    normal Normal { vector [");
        foreach (var n in m.VertexNormals) w.WriteLine("      " + F(n.X) + " " + F(n.Y) + " " + F(n.Z) + ",");
        w.WriteLine("    ] }");
        w.WriteLine("    coordIndex [");
        foreach (var t in m.Faces) w.WriteLine("      " + t[0] + ", " + t[1] + ", " + t[2] + ", -1,");
        w.WriteLine("    ]");
        w.WriteLine("  }");
        w.WriteLine("}");
    }

    // AMF (xml)
    private static void WriteAmf(string path, Mesh m, string name)
    {
        using var w = Open(path);
        w.WriteLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        w.WriteLine("<amf unit=\"millimeter\" version=\"1.1\">");
        w.WriteLine("  <metadata type=\"name\">" + SecurityElement.Escape(name) + "</metadata>");
        w.WriteLine("  <object id=\"0\">");
        w.WriteLine("    <mesh>");
        w.WriteLine("      <vertices>");
        foreach (var v in m.Vertices)
            w.WriteLine("        <vertex><coordinates><x>" + F(v.X) + "</x><y>" + F(v.Y) + "</y><z>" + F(v.Z) +
                        "</z></coordinates></vertex>");
        w.WriteLine("      </vertices>");
        w.WriteLine("      <volume>");
        foreach (var t in m.Faces)
            w.WriteLine("        <triangle><v1>" + t[0] + "</v1><v2>" + t[1] + "</v2><v3>" + t[2] + "</v3></triangle>");
        w.WriteLine("      </volume>");
        w.WriteLine("    </mesh>");
        w.WriteLine("  </object>");
        w.WriteLine("</amf>");
    }

    // наибольшая разница координат вершин
    public static double MaxFaceVertexDifference(Mesh a, Mesh b)
    {
        double max = 0.0;
        for (int f = 0; f < a.Faces.Count; f++)
            for (int k = 0; k < 3; k++)
            {
                Vec3 p = a.Vertices[a.Faces[f][k]], q = b.Vertices[b.Faces[f][k]];
                max = Math.Max(max, Math.Max(Math.Abs(p.X - q.X),
                               Math.Max(Math.Abs(p.Y - q.Y), Math.Abs(p.Z - q.Z))));
            }
        return max;
    }

    private static string[] Split(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static double P(string s) => double.Parse(s, NumberStyles.Float, Inv);
}
