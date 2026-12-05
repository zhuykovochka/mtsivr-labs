namespace DepthMapRender;

// общий класс для моделей отражения
public abstract class ReflectionModel
{
    public double Ambient { get; protected set; }
    public double Diffuse { get; protected set; }
    public Vec3 BaseColor { get; protected set; }

    // n - нормаль, l - к свету, v - к наблюдателю
    public abstract (double Diffuse, double Specular) Evaluate(Vec3 n, Vec3 l, Vec3 v);

    // цвет пикселя
    public Vec3 Shade(Vec3 n, Vec3 l, Vec3 v, Vec3 lightColor)
    {
        var (diff, spec) = Evaluate(n, l, v);
        double kd = Ambient + diff;
        return new Vec3(
            BaseColor.X * kd * lightColor.X + spec * lightColor.X,
            BaseColor.Y * kd * lightColor.Y + spec * lightColor.Y,
            BaseColor.Z * kd * lightColor.Z + spec * lightColor.Z);
    }

    public static ReflectionModel Create(ReflectionConfig c)
    {
        switch (c.Type.Trim().ToLowerInvariant())
        {
            case "lambert": return new LambertModel(c);
            case "phong": return new PhongModel(c);
            case "oren_nayar":
            case "oren-nayar": return new OrenNayarModel(c);
            default:
                throw new ArgumentException(
                    "Неизвестная модель отражения '" + c.Type + "'. Допустимо: lambert, phong, oren_nayar.");
        }
    }

    protected void Init(ReflectionConfig c)
    {
        Ambient = c.Ambient;
        Diffuse = c.Diffuse;
        BaseColor = Vec3.FromArray(c.BaseColor, new Vec3(0.8, 0.8, 0.8));
    }
}

// Ламберт: ka + kd * max(0, N.L)
public sealed class LambertModel : ReflectionModel
{
    public LambertModel(ReflectionConfig c) { Init(c); }

    public override (double Diffuse, double Specular) Evaluate(Vec3 n, Vec3 l, Vec3 v)
    {
        double nl = Math.Max(0.0, Vec3.Dot(n, l));
        return (Diffuse * nl, 0.0);
    }
}

// Фонг: к Ламберту добавляется блик ks * (R.V)^n
public sealed class PhongModel : ReflectionModel
{
    private readonly double _ks;
    private readonly double _shininess;

    public PhongModel(ReflectionConfig c)
    {
        Init(c);
        _ks = c.Specular;
        _shininess = c.Shininess;
    }

    public override (double Diffuse, double Specular) Evaluate(Vec3 n, Vec3 l, Vec3 v)
    {
        double nlRaw = Vec3.Dot(n, l);
        double nl = Math.Max(0.0, nlRaw);
        double spec = 0.0;
        if (nlRaw > 0.0)
        {
            Vec3 r = n * (2.0 * nlRaw) - l;
            double rv = Math.Max(0.0, Vec3.Dot(r, v));
            spec = _ks * Math.Pow(rv, _shininess);
        }
        return (Diffuse * nl, spec);
    }
}

// Орен-Найар: при sigma = 0 даёт то же, что Ламберт
public sealed class OrenNayarModel : ReflectionModel
{
    private readonly double _a;
    private readonly double _b;

    public OrenNayarModel(ReflectionConfig c)
    {
        Init(c);
        double s2 = c.Sigma * c.Sigma;
        _a = 1.0 - 0.5 * s2 / (s2 + 0.33);
        _b = 0.45 * s2 / (s2 + 0.09);
    }

    public override (double Diffuse, double Specular) Evaluate(Vec3 n, Vec3 l, Vec3 v)
    {
        double nlRaw = Vec3.Dot(n, l);
        double nl = Math.Max(0.0, nlRaw);
        if (nl <= 0.0) return (0.0, 0.0);
        double nv = Vec3.Dot(n, v);

        // у большего угла косинус меньше
        double cmin = Math.Min(nlRaw, nv);
        double cmax = Math.Max(nlRaw, nv);
        double sinAlpha = Math.Sqrt(Math.Clamp(1.0 - cmin * cmin, 0.0, 1.0));
        double tanBeta = cmax > 1e-6
            ? Math.Sqrt(Math.Clamp(1.0 - cmax * cmax, 0.0, 1.0)) / cmax
            : 0.0;

        // проекции L и V на плоскость поверхности
        Vec3 lp = l - n * nlRaw;
        Vec3 vp = v - n * nv;
        double den = lp.Length * vp.Length;
        double cosPhi = den > 1e-8 ? Vec3.Dot(lp, vp) / den : 0.0;

        double factor = _a + _b * Math.Max(0.0, cosPhi) * sinAlpha * tanBeta;
        return (Diffuse * nl * factor, 0.0);
    }
}
