using System.Text;

namespace DepthMapRender;

public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string configPath = args.Length > 0 ? args[0] : "config_lambert.json";

        try
        {
            return Run(configPath);
        }
        catch (Exception ex)
        {
            Console.WriteLine("ОШИБКА: " + ex.Message);
            return 1;
        }
    }

    private static int Run(string configPath)
    {
        // 0. читаем настройки
        var cfg = AppConfig.Load(configPath);
        Console.WriteLine("Конфигурация: " + configPath);
        Console.WriteLine("Модель отражения: " + cfg.ReflectionModel.Type + ", формат оболочки: " + cfg.Output.Format);

        // 1. читаем карту глубины
        var map = DepthMap.Load(cfg.Input.FileName);
        var (min, max, count) = map.Statistics();
        Console.WriteLine("Файл: " + cfg.Input.FileName);
        Console.WriteLine("Height = " + map.Height + ", Width = " + map.Width);
        Console.WriteLine("Ненулевых значений глубины: " + count + " из " + (map.Height * map.Width));
        Console.WriteLine("Глубина: min = " + min.ToString("F4") + ", max = " + max.ToString("F4"));

        // 2. строим оболочку
        var mesh = MeshBuilder.Build(map, cfg.Input.ZScale);
        var (bmin, bmax) = mesh.Bounds();
        Console.WriteLine("Вершин: " + mesh.Vertices.Count + ", граней: " + mesh.Faces.Count);
        Console.WriteLine("Габариты: x " + bmin.X + ".." + bmax.X + ", y " + bmin.Y + ".." + bmax.Y +
                          ", z " + bmin.Z.ToString("F2") + ".." + bmax.Z.ToString("F2"));

        // 3. записываем оболочку в файл
        string name = Path.GetFileNameWithoutExtension(cfg.Output.FileName);
        MeshIo.Write(cfg.Output.FileName, cfg.Output.Format, mesh, name);
        Console.WriteLine("Оболочка записана: " + cfg.Output.FileName + " (" +
                          new FileInfo(cfg.Output.FileName).Length + " байт)");

        // 4. рисуем изображение
        var model = ReflectionModel.Create(cfg.ReflectionModel);
        Vec3 lightDir = Vec3.FromArray(cfg.Light.Direction, new Vec3(0, 0, 1)).Normalized();
        Vec3 lightColor = Vec3.FromArray(cfg.Light.Color, new Vec3(1, 1, 1)) * cfg.Light.Intensity;
        bool smooth = !cfg.Output.Normals.Trim().ToLowerInvariant().StartsWith("flat");

        var renderer = new Renderer(mesh, cfg.Camera, cfg.Output.Image);
        Console.WriteLine("Наблюдатель: (" + renderer.Eye.X.ToString("F1") + ", " + renderer.Eye.Y.ToString("F1") +
                          ", " + renderer.Eye.Z.ToString("F1") + "), проекция: " + cfg.Camera.Projection);
        Console.WriteLine("Направление на источник света: (" + lightDir.X.ToString("F3") + ", " +
                          lightDir.Y.ToString("F3") + ", " + lightDir.Z.ToString("F3") + ")");

        var img = cfg.Output.Image;
        byte[] rgb = renderer.Render(mesh, RenderMode.Shaded, model, lightDir, lightColor, smooth);
        BmpWriter.Write(img.FileName, rgb, img.Width, img.Height);
        Console.WriteLine("Изображение записано: " + img.FileName + " (" + img.Width + "x" + img.Height + ")");

        // 5. картинка по глубине для проверки
        if (!string.IsNullOrWhiteSpace(cfg.Output.DepthImage))
        {
            byte[] depthRgb = renderer.Render(mesh, RenderMode.DepthColor, null, lightDir, lightColor, smooth);
            BmpWriter.Write(cfg.Output.DepthImage!, depthRgb, img.Width, img.Height);
            Console.WriteLine("Изображение глубины записано: " + cfg.Output.DepthImage);
        }

        // 6. читаем файл обратно и сравниваем картинки
        if (cfg.Output.VerifyReadback)
        {
            var fromFile = MeshIo.Read(cfg.Output.FileName, cfg.Output.Format);
            if (fromFile == null)
            {
                Console.WriteLine("Обратное чтение формата '" + cfg.Output.Format + "' не реализовано, проверка пропущена.");
            }
            else if (fromFile.Faces.Count != mesh.Faces.Count)
            {
                Console.WriteLine("ОШИБКА ПРОВЕРКИ: граней в файле " + fromFile.Faces.Count +
                                  ", ожидалось " + mesh.Faces.Count);
                return 2;
            }
            else
            {
                double diff = MeshIo.MaxFaceVertexDifference(mesh, fromFile);
                Console.WriteLine("Из файла: вершин " + fromFile.Vertices.Count + ", граней " + fromFile.Faces.Count +
                                  ", макс. отклонение вершин: " + diff.ToString("E2"));

                var rendererFile = new Renderer(fromFile, cfg.Camera, cfg.Output.Image);
                byte[] rgb2 = rendererFile.Render(fromFile, RenderMode.Shaded, model, lightDir, lightColor, smooth);
                string fromFileBmp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(img.FileName)) ?? ".",
                                                  Path.GetFileNameWithoutExtension(img.FileName) + "_fromfile.bmp");
                BmpWriter.Write(fromFileBmp, rgb2, img.Width, img.Height);

                int differing = 0, maxDelta = 0;
                for (int k = 0; k < rgb.Length; k += 3)
                {
                    int d = Math.Max(Math.Abs(rgb[k] - rgb2[k]),
                            Math.Max(Math.Abs(rgb[k + 1] - rgb2[k + 1]), Math.Abs(rgb[k + 2] - rgb2[k + 2])));
                    if (d > 0) differing++;
                    if (d > maxDelta) maxDelta = d;
                }
                Console.WriteLine("Сравнение изображений: отличающихся пикселей " + differing + " из " +
                                  (img.Width * img.Height) + ", макс. разность канала " + maxDelta + " из 255");
                Console.WriteLine("Изображение по файлу записано: " + fromFileBmp);
            }
        }
        return 0;
    }
}
