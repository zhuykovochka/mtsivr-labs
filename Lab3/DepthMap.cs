namespace DepthMapToStl;

// карта глубины
public sealed class DepthMap
{
    public int Height { get; }
    public int Width { get; }
    public double[,] Data { get; }

    public DepthMap(int height, int width, double[,] data)
    {
        Height = height;
        Width = width;
        Data = data;
    }

    // ноль - это фон
    public bool IsValid(int i, int j) => Data[i, j] != 0.0;

    // читаем файл: Height, Width, потом данные по строкам
    public static DepthMap Load(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);

        double hRaw = reader.ReadDouble();
        double wRaw = reader.ReadDouble();
        int height = (int)hRaw;
        int width = (int)wRaw;

        if (height <= 0 || width <= 0 || hRaw != height || wRaw != width)
            throw new InvalidDataException($"Некорректный заголовок: Height={hRaw}, Width={wRaw}");

        long expected = 16L + 8L * height * width;
        if (stream.Length != expected)
            throw new InvalidDataException($"Размер файла {stream.Length} байт, ожидалось {expected}");

        var data = new double[height, width];
        for (int i = 0; i < height; i++)
            for (int j = 0; j < width; j++)
                data[i, j] = reader.ReadDouble();

        return new DepthMap(height, width, data);
    }

    // мин, макс и сколько ненулевых
    public (double Min, double Max, int Count) Statistics()
    {
        double min = double.MaxValue, max = double.MinValue;
        int count = 0;
        for (int i = 0; i < Height; i++)
            for (int j = 0; j < Width; j++)
            {
                if (!IsValid(i, j)) continue;
                double d = Data[i, j];
                if (d < min) min = d;
                if (d > max) max = d;
                count++;
            }
        return (min, max, count);
    }
}


