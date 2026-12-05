namespace DepthMapRender;

public enum RenderMode { Shaded, DepthColor }

// растеризатор: z-буфер и освещение в каждом пикселе
public sealed class Renderer
{
    private readonly CameraConfig _cam;
    private readonly ImageConfig _img;
    private readonly Vec3 _eye, _fwd, _right, _up;
    private readonly bool _perspective;
    // масштаб для перспективы и для ортогональной проекции
    private readonly double _focal;
    private readonly double _orthoScale; // ортогональная проекция: пикселей на единицу длины
    private readonly int _ss, _wp, _hp;

    // положение наблюдателя
    public Vec3 Eye => _eye;

    public Renderer(Mesh mesh, CameraConfig cam, ImageConfig img)
    {
        _cam = cam;
        _img = img;
        _ss = Math.Max(1, img.Supersampling);
        _wp = img.Width * _ss;
        _hp = img.Height * _ss;
        _perspective = !cam.Projection.Trim().ToLowerInvariant().StartsWith("ortho");

        var (mn, mx) = mesh.Bounds();
        Vec3 center = (mn + mx) * 0.5;
        double radius = 0.5 * (mx - mn).Length;
        double fov = cam.FovDeg * Math.PI / 180.0;
        double dist = cam.DistanceFactor * radius / Math.Sin(fov / 2.0);

        Vec3 target = Vec3.FromArray(cam.Target, center);
        if (cam.Position != null && cam.Position.Length >= 3)
        {
            _eye = Vec3.FromArray(cam.Position, center);
        }
        else
        {
            double az = cam.AzimuthDeg * Math.PI / 180.0;
            double el = cam.ElevationDeg * Math.PI / 180.0;
            _eye = target + new Vec3(Math.Cos(el) * Math.Sin(az), Math.Sin(el), Math.Cos(el) * Math.Cos(az)) * dist;
        }

        _fwd = (target - _eye).Normalized();
        Vec3 up0 = Vec3.FromArray(cam.Up, new Vec3(0, 1, 0));
        _right = Vec3.Cross(_fwd, up0).Normalized();
        _up = Vec3.Cross(_right, _fwd);

        _focal = (_hp / 2.0) / Math.Tan(fov / 2.0);
        _orthoScale = _hp / (2.0 * radius * cam.DistanceFactor);
    }

    // возвращает rgb по строкам сверху вниз
    public byte[] Render(Mesh mesh, RenderMode mode, ReflectionModel? model, Vec3 lightDir, Vec3 lightColor, bool smooth)
    {
        int n = mesh.Vertices.Count;
        var sx = new double[n];
        var sy = new double[n];
        var zc = new double[n];
        for (int v = 0; v < n; v++)
        {
            Vec3 rel = mesh.Vertices[v] - _eye;
            double x = Vec3.Dot(rel, _right);
            double y = Vec3.Dot(rel, _up);
            double z = Vec3.Dot(rel, _fwd);
            zc[v] = z;
            if (_perspective)
            {
                double zz = z > 1e-9 ? z : 1e-9;
                sx[v] = _wp / 2.0 + x / zz * _focal;
                sy[v] = _hp / 2.0 - y / zz * _focal;
            }
            else
            {
                sx[v] = _wp / 2.0 + x * _orthoScale;
                sy[v] = _hp / 2.0 - y * _orthoScale;
            }
        }

        var bg = Vec3.FromArray(_img.Background, new Vec3(0.1, 0.1, 0.1));
        var color = new double[_wp * _hp * 3];
        var zbuf = new double[_wp * _hp];
        for (int p = 0; p < _wp * _hp; p++)
        {
            color[p * 3 + 0] = bg.X; color[p * 3 + 1] = bg.Y; color[p * 3 + 2] = bg.Z;
            zbuf[p] = double.PositiveInfinity;
        }

        Vec3 l = lightDir.Normalized();
        var (mn, mx) = mesh.Bounds();
        double zRange = mx.Z - mn.Z;
        if (zRange <= 0.0) zRange = 1.0;

        for (int t = 0; t < mesh.Faces.Count; t++)
        {
            int i0 = mesh.Faces[t][0], i1 = mesh.Faces[t][1], i2 = mesh.Faces[t][2];
            if (_perspective && (zc[i0] <= 1e-6 || zc[i1] <= 1e-6 || zc[i2] <= 1e-6)) continue;

            double x0 = sx[i0], y0 = sy[i0], x1 = sx[i1], y1 = sy[i1], x2 = sx[i2], y2 = sy[i2];
            double area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
            if (Math.Abs(area) < 1e-12) continue;

            int xa = Math.Max((int)Math.Floor(Math.Min(x0, Math.Min(x1, x2)) - 0.5), 0);
            int xb = Math.Min((int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2)) - 0.5), _wp - 1);
            int ya = Math.Max((int)Math.Floor(Math.Min(y0, Math.Min(y1, y2)) - 0.5), 0);
            int yb = Math.Min((int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2)) - 0.5), _hp - 1);

            for (int py = ya; py <= yb; py++)
            {
                double fy = py + 0.5;
                for (int px = xa; px <= xb; px++)
                {
                    double fx = px + 0.5;
                    double l0 = ((x1 - fx) * (y2 - fy) - (x2 - fx) * (y1 - fy)) / area;
                    double l1 = ((x2 - fx) * (y0 - fy) - (x0 - fx) * (y2 - fy)) / area;
                    double l2 = 1.0 - l0 - l1;
                    if (l0 < -1e-9 || l1 < -1e-9 || l2 < -1e-9) continue;

                    double w0, w1, w2, depth;
                    if (_perspective)
                    {
                        // интерполяция с учётом перспективы
                        double a0 = l0 / zc[i0], a1 = l1 / zc[i1], a2 = l2 / zc[i2];
                        double s = a0 + a1 + a2;
                        w0 = a0 / s; w1 = a1 / s; w2 = a2 / s;
                        depth = 1.0 / s;
                    }
                    else
                    {
                        w0 = l0; w1 = l1; w2 = l2;
                        depth = l0 * zc[i0] + l1 * zc[i1] + l2 * zc[i2];
                    }

                    int pix = py * _wp + px;
                    if (depth >= zbuf[pix]) continue;
                    zbuf[pix] = depth;

                    Vec3 pos = mesh.Vertices[i0] * w0 + mesh.Vertices[i1] * w1 + mesh.Vertices[i2] * w2;
                    Vec3 c;
                    if (mode == RenderMode.DepthColor)
                    {
                        c = JetColor((pos.Z - mn.Z) / zRange);
                    }
                    else
                    {
                        Vec3 nrm = smooth
                            ? (mesh.VertexNormals[i0] * w0 + mesh.VertexNormals[i1] * w1 + mesh.VertexNormals[i2] * w2).Normalized()
                            : mesh.FaceNormals[t];
                        Vec3 view = _perspective ? (_eye - pos).Normalized() : -_fwd;
                        // если нормаль смотрит от наблюдателя, разворачиваем
                        if (Vec3.Dot(nrm, view) < 0.0) nrm = -nrm;
                        c = model!.Shade(nrm, l, view, lightColor);
                    }
                    color[pix * 3 + 0] = c.X; color[pix * 3 + 1] = c.Y; color[pix * 3 + 2] = c.Z;
                }
            }
        }
        return Downsample(color, mode == RenderMode.DepthColor ? 1.0 : _img.Gamma);
    }

    // цвет по глубине: дальше - синий, ближе - красный
    private static Vec3 JetColor(double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        return new Vec3(
            Math.Clamp(1.5 - Math.Abs(4.0 * t - 3.0), 0.0, 1.0),
            Math.Clamp(1.5 - Math.Abs(4.0 * t - 2.0), 0.0, 1.0),
            Math.Clamp(1.5 - Math.Abs(4.0 * t - 1.0), 0.0, 1.0));
    }

    // усредняем подпиксели и применяем гамму
    private byte[] Downsample(double[] color, double gamma)
    {
        int w = _img.Width, h = _img.Height;
        var rgb = new byte[w * h * 3];
        double inv = 1.0 / (_ss * _ss);
        double g = 1.0 / (gamma > 0.0 ? gamma : 1.0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                for (int ch = 0; ch < 3; ch++)
                {
                    double sum = 0.0;
                    for (int sy = 0; sy < _ss; sy++)
                        for (int sx = 0; sx < _ss; sx++)
                            sum += color[((y * _ss + sy) * _wp + (x * _ss + sx)) * 3 + ch];
                    double v = Math.Pow(Math.Clamp(sum * inv, 0.0, 1.0), g);
                    rgb[(y * w + x) * 3 + ch] = (byte)Math.Clamp((int)(v * 255.0 + 0.5), 0, 255);
                }
        return rgb;
    }
}
