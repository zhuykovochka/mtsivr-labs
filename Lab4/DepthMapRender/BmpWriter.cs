namespace DepthMapRender;

// запись bmp
public static class BmpWriter
{
    // rgb лежит по строкам сверху вниз
    public static void Write(string path, byte[] rgb, int width, int height)
    {
        int rowSize = (width * 3 + 3) / 4 * 4;
        int imageSize = rowSize * height;
        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);

        // заголовок файла
        w.Write((byte)'B'); w.Write((byte)'M');
        w.Write(54 + imageSize);
        w.Write(0);
        w.Write(54);
        // заголовок изображения
        w.Write(40);
        w.Write(width);
        w.Write(height);
        w.Write((short)1);
        w.Write((short)24);
        w.Write(0);
        w.Write(imageSize);
        w.Write(2835);
        w.Write(2835);
        w.Write(0);
        w.Write(0);

        var row = new byte[rowSize];
        // в bmp строки идут снизу вверх
        for (int y = height - 1; y >= 0; y--)
        {
            Array.Clear(row, 0, row.Length);
            for (int x = 0; x < width; x++)
            {
                int s = (y * width + x) * 3;
                row[x * 3 + 0] = rgb[s + 2];
                row[x * 3 + 1] = rgb[s + 1];
                row[x * 3 + 2] = rgb[s + 0];
            }
            w.Write(row);
        }
    }
}
