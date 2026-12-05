using System.Text.Json;
using System.Text.Json.Serialization;

namespace DepthMapRender;


// настройки из json: input, output, reflection_model, light, camera
public sealed class AppConfig
{
    [JsonPropertyName("input")] public InputConfig Input { get; set; } = new();
    [JsonPropertyName("output")] public OutputConfig Output { get; set; } = new();
    [JsonPropertyName("reflection_model")] public ReflectionConfig ReflectionModel { get; set; } = new();
    [JsonPropertyName("light")] public LightConfig Light { get; set; } = new();
    [JsonPropertyName("camera")] public CameraConfig Camera { get; set; } = new();

    public static AppConfig Load(string path)
    {
        var options = new JsonSerializerOptions
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            PropertyNameCaseInsensitive = true
        };
        string text = File.ReadAllText(path);
        var cfg = JsonSerializer.Deserialize<AppConfig>(text, options);
        if (cfg == null) throw new InvalidDataException("Пустой файл конфигурации: " + path);
        return cfg;
    }
}

public sealed class InputConfig
{
    [JsonPropertyName("file_name")] public string FileName { get; set; } = "DepthMap_11.dat";
    // масштаб по z
    [JsonPropertyName("z_scale")] public double ZScale { get; set; } = 1.0;
}

public sealed class OutputConfig
{
    [JsonPropertyName("file_name")] public string FileName { get; set; } = "hand.stl";
    // stl, obj, ply, vrml или amf
    [JsonPropertyName("format")] public string Format { get; set; } = "stl";
    // smooth или flat
    [JsonPropertyName("normals")] public string Normals { get; set; } = "smooth";
    [JsonPropertyName("image")] public ImageConfig Image { get; set; } = new();
    [JsonPropertyName("depth_image")] public string? DepthImage { get; set; }
    // проверка: читаем файл обратно и сравниваем
    [JsonPropertyName("verify_readback")] public bool VerifyReadback { get; set; } = true;
}

public sealed class ImageConfig
{
    [JsonPropertyName("file_name")] public string FileName { get; set; } = "image.bmp";
    [JsonPropertyName("width")] public int Width { get; set; } = 1000;
    [JsonPropertyName("height")] public int Height { get; set; } = 600;
    // сглаживание краёв
    [JsonPropertyName("supersampling")] public int Supersampling { get; set; } = 2;
    [JsonPropertyName("gamma")] public double Gamma { get; set; } = 2.2;
    [JsonPropertyName("background")] public double[] Background { get; set; } = { 0.10, 0.12, 0.16 };
}

public sealed class ReflectionConfig
{
    // lambert, phong или oren_nayar
    [JsonPropertyName("type")] public string Type { get; set; } = "lambert";
    [JsonPropertyName("base_color")] public double[] BaseColor { get; set; } = { 0.86, 0.72, 0.62 };
    [JsonPropertyName("ambient")] public double Ambient { get; set; } = 0.12;
    [JsonPropertyName("diffuse")] public double Diffuse { get; set; } = 0.85;
    [JsonPropertyName("specular")] public double Specular { get; set; } = 0.5;
    // показатель блеска n
    [JsonPropertyName("shininess")] public double Shininess { get; set; } = 40.0;
    // шероховатость, радианы
    [JsonPropertyName("sigma")] public double Sigma { get; set; } = 0.6;
}

public sealed class LightConfig
{
    // от поверхности к источнику света
    [JsonPropertyName("direction")] public double[] Direction { get; set; } = { -0.8, 0.7, 0.6 };
    [JsonPropertyName("color")] public double[] Color { get; set; } = { 1.0, 1.0, 1.0 };
    [JsonPropertyName("intensity")] public double Intensity { get; set; } = 1.0;
}

public sealed class CameraConfig
{
    // perspective или orthographic
    [JsonPropertyName("projection")] public string Projection { get; set; } = "perspective";
    [JsonPropertyName("fov_deg")] public double FovDeg { get; set; } = 30.0;
    // если не задано, считается по углам
    [JsonPropertyName("position")] public double[]? Position { get; set; }
    [JsonPropertyName("target")] public double[]? Target { get; set; }
    [JsonPropertyName("up")] public double[] Up { get; set; } = { 0.0, 1.0, 0.0 };
    [JsonPropertyName("azimuth_deg")] public double AzimuthDeg { get; set; } = 0.0;
    [JsonPropertyName("elevation_deg")] public double ElevationDeg { get; set; } = 0.0;
    // чем больше, тем дальше камера
    [JsonPropertyName("distance_factor")] public double DistanceFactor { get; set; } = 0.62;
}
