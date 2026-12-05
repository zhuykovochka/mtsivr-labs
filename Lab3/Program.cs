using System.Text;
using DepthMapToStl;

Console.OutputEncoding = Encoding.UTF8;

// аргументы: входной файл, выходной файл, --no-view (без окна)
string input = args.Length > 0 && !args[0].StartsWith("--") ? args[0] : "DepthMap_11.dat";
string output = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : Path.ChangeExtension(input, ".stl");
bool noView = args.Contains("--no-view");

// 1. Чтение карты глубины
var map = DepthMap.Load(input);
var (min, max, count) = map.Statistics();
Console.WriteLine($"Файл: {input}");
Console.WriteLine($"Height = {map.Height}, Width = {map.Width}");
Console.WriteLine($"Ненулевых значений глубины: {count} из {map.Height * map.Width}");
Console.WriteLine($"Глубина: min = {min:F4}, max = {max:F4}");

// 2. Построение триангуляции
var triangles = MeshBuilder.Build(map);
Console.WriteLine($"Построено треугольников: {triangles.Count}");

// 3. Экспорт в ASCII STL
string name = Path.GetFileNameWithoutExtension(output);
StlIo.WriteAscii(output, name, triangles);
Console.WriteLine($"STL записан: {output} ({new FileInfo(output).Length} байт)");

// 4. Обратное чтение STL и сравнение с исходной оболочкой
var fromStl = StlIo.ReadAscii(output);
double diff = fromStl.Count == triangles.Count ? StlIo.MaxVertexDifference(triangles, fromStl) : double.NaN;
Console.WriteLine($"Граней в STL: {fromStl.Count}, макс. отклонение вершин: {diff:E2}");

// 5. Визуализация OpenGL
if (!noView)
{
    try
    {
        using var viewer = new Viewer(triangles, fromStl);
        viewer.Run();
    }
    catch (Exception ex)
    {
        Console.WriteLine("ОШИБКА ОКНА: " + ex);
        Console.ReadLine();
    }
}


