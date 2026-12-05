using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace DepthMapToStl;

// окно OpenGL. Клавиши: 1, 2, 3 - режимы показа, W - сетка/заливка,
// Z и X - масштаб по z, R - сброс вида, Esc - выход. Мышь: вращение и колесо.
public sealed class Viewer : GameWindow
{
    private enum Mode { Map, Stl, Overlay }

    private const string VertexShader = @"#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aColor;
layout(location = 2) in vec3 aNormal;
uniform mat4 uMvp;
uniform mat4 uRot;
out vec3 vColor;
out vec3 vNormal;
void main()
{
    gl_Position = uMvp * vec4(aPos, 1.0);
    vColor = aColor;
    vNormal = normalize((uRot * vec4(aNormal, 0.0)).xyz);
}
";

    private const string FragmentShader = @"#version 330 core
in vec3 vColor;
in vec3 vNormal;
uniform vec4 uFlat;
out vec4 FragColor;
void main()
{
    if (uFlat.w > 0.5)
    {
        FragColor = vec4(uFlat.rgb, 1.0);
        return;
    }
    vec3 lightDir = normalize(vec3(0.3, 0.4, 1.0));
    float diff = abs(dot(normalize(vNormal), lightDir));
    float k = 0.25 + 0.75 * diff;
    FragColor = vec4(vColor * k, 1.0);
}
";

    private sealed class GpuMesh
    {
        public int Vao, Vbo, VertexCount;
    }

    private readonly IReadOnlyList<Triangle> _fromMap;
    private readonly IReadOnlyList<Triangle> _fromStl;
    private GpuMesh _meshMap = new(), _meshStl = new();
    private int _program, _locMvp, _locRot, _locFlat;
    private Mode _mode = Mode.Map;
    private bool _wire;
    private float _rotX, _rotY, _zoom = 1f, _zScale = 1f;
    private readonly Vector3 _center;
    private readonly float _scale;
    private readonly double _zMin, _zMax;

    public Viewer(IReadOnlyList<Triangle> fromMap, IReadOnlyList<Triangle> fromStl)
        : base(GameWindowSettings.Default,
               new NativeWindowSettings
               {
                   ClientSize = new Vector2i(1000, 800),
                   Title = "Карта глубины -> STL",
                   APIVersion = new Version(3, 3),
                   Profile = ContextProfile.Core,
                   Flags = ContextFlags.ForwardCompatible
               })
    {
        _fromMap = fromMap;
        _fromStl = fromStl;

        double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
        foreach (var t in fromMap)
            foreach (var v in new[] { t.A, t.B, t.C })
            {
                minX = Math.Min(minX, v.X); maxX = Math.Max(maxX, v.X);
                minY = Math.Min(minY, v.Y); maxY = Math.Max(maxY, v.Y);
                minZ = Math.Min(minZ, v.Z); maxZ = Math.Max(maxZ, v.Z);
            }
        _zMin = minZ;
        _zMax = maxZ;
        _center = new Vector3((float)((minX + maxX) / 2), (float)((minY + maxY) / 2), (float)((minZ + maxZ) / 2));
        _scale = 2f / (float)Math.Max(maxX - minX, maxY - minY);
    }

    protected override void OnLoad()
    {
        base.OnLoad();
        Console.WriteLine("GL: " + GL.GetString(StringName.Version));
        Console.WriteLine("Renderer: " + GL.GetString(StringName.Renderer));

        GL.ClearColor(0.12f, 0.12f, 0.14f, 1f);
        GL.Enable(EnableCap.DepthTest);

        _program = BuildProgram();
        _locMvp = GL.GetUniformLocation(_program, "uMvp");
        _locRot = GL.GetUniformLocation(_program, "uRot");
        _locFlat = GL.GetUniformLocation(_program, "uFlat");

        _meshMap = CreateMesh(_fromMap, byDepth: true);
        _meshStl = CreateMesh(_fromStl, byDepth: false);

        Console.WriteLine($"Вершин на GPU: карта = {_meshMap.VertexCount}, STL = {_meshStl.VertexCount}");
        Console.WriteLine("GL error: " + GL.GetError());
        UpdateTitle();
    }

    private static int BuildProgram()
    {
        int vs = CompileShader(ShaderType.VertexShader, VertexShader);
        int fs = CompileShader(ShaderType.FragmentShader, FragmentShader);
        int prog = GL.CreateProgram();
        GL.AttachShader(prog, vs);
        GL.AttachShader(prog, fs);
        GL.LinkProgram(prog);
        GL.GetProgram(prog, GetProgramParameterName.LinkStatus, out int ok);
        if (ok == 0)
            throw new InvalidOperationException("Ошибка линковки шейдеров: " + GL.GetProgramInfoLog(prog));
        GL.DeleteShader(vs);
        GL.DeleteShader(fs);
        return prog;
    }

    private static int CompileShader(ShaderType type, string source)
    {
        int s = GL.CreateShader(type);
        GL.ShaderSource(s, source);
        GL.CompileShader(s);
        GL.GetShader(s, ShaderParameter.CompileStatus, out int ok);
        if (ok == 0)
            throw new InvalidOperationException($"Ошибка компиляции {type}: " + GL.GetShaderInfoLog(s));
        return s;
    }

    private GpuMesh CreateMesh(IReadOnlyList<Triangle> triangles, bool byDepth)
    {
        // на вершину: позиция, цвет, нормаль
        var data = new float[triangles.Count * 3 * 9];
        int p = 0;
        foreach (var t in triangles)
        {
            float nx = (float)t.Normal.X, ny = (float)t.Normal.Y, nz = (float)t.Normal.Z;
            foreach (var v in new[] { t.A, t.B, t.C })
            {
                float r, g, b;
                if (byDepth)
                {
                    float f = _zMax > _zMin ? (float)((v.Z - _zMin) / (_zMax - _zMin)) : 0.5f;
                    float u = 2f * f - 1f;
                    r = Math.Max(u, 0f);          // красный - ближе
                    g = 1f - Math.Abs(u);
                    b = Math.Max(-u, 0f);         // синий - дальше
                }
                else
                {
                    r = 1f; g = 0.6f; b = 0.1f;
                }
                data[p++] = (float)v.X; data[p++] = (float)v.Y; data[p++] = (float)v.Z;
                data[p++] = r; data[p++] = g; data[p++] = b;
                data[p++] = nx; data[p++] = ny; data[p++] = nz;
            }
        }

        var mesh = new GpuMesh { VertexCount = triangles.Count * 3 };
        mesh.Vao = GL.GenVertexArray();
        mesh.Vbo = GL.GenBuffer();
        GL.BindVertexArray(mesh.Vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, mesh.Vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, data.Length * sizeof(float), data, BufferUsageHint.StaticDraw);
        int stride = 9 * sizeof(float);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
        GL.BindVertexArray(0);
        return mesh;
    }

    private void Draw(GpuMesh mesh)
    {
        GL.BindVertexArray(mesh.Vao);
        GL.DrawArrays(PrimitiveType.Triangles, 0, mesh.VertexCount);
        GL.BindVertexArray(0);
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        base.OnRenderFrame(args);
        if (ClientSize.X <= 0 || ClientSize.Y <= 0) return;

        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        GL.UseProgram(_program);

        // сначала поворот и масштаб, потом вид и проекция
        Matrix4 rot = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(_rotX)) *
                      Matrix4.CreateRotationY(MathHelper.DegreesToRadians(_rotY));
        Matrix4 model = Matrix4.CreateTranslation(-_center) *
                        Matrix4.CreateScale(_scale, _scale, _scale * _zScale) *
                        rot;
        Matrix4 view = Matrix4.CreateTranslation(0f, 0f, -3f / _zoom);
        Matrix4 proj = Matrix4.CreatePerspectiveFieldOfView(
            MathHelper.DegreesToRadians(45f), ClientSize.X / (float)ClientSize.Y, 0.1f, 100f);
        Matrix4 mvp = model * view * proj;

        GL.UniformMatrix4(_locMvp, false, ref mvp);
        GL.UniformMatrix4(_locRot, false, ref rot);
        GL.Uniform4(_locFlat, 0f, 0f, 0f, 0f);

        GL.PolygonMode(MaterialFace.FrontAndBack, _wire ? PolygonMode.Line : PolygonMode.Fill);
        switch (_mode)
        {
            case Mode.Map:
                Draw(_meshMap);
                break;
            case Mode.Stl:
                Draw(_meshStl);
                break;
            case Mode.Overlay:
                GL.Enable(EnableCap.PolygonOffsetFill);
                GL.PolygonOffset(1f, 1f);
                GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
                Draw(_meshMap);
                GL.Disable(EnableCap.PolygonOffsetFill);
                GL.Uniform4(_locFlat, 1f, 0.6f, 0.1f, 1f);
                GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Line);
                Draw(_meshStl);
                break;
        }
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
        SwapBuffers();
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        base.OnUpdateFrame(args);
        float dt = (float)args.Time;
        if (KeyboardState.IsKeyDown(Keys.Escape)) Close();
        if (KeyboardState.IsKeyDown(Keys.Left)) _rotY -= 60f * dt;
        if (KeyboardState.IsKeyDown(Keys.Right)) _rotY += 60f * dt;
        if (KeyboardState.IsKeyDown(Keys.Up)) _rotX -= 60f * dt;
        if (KeyboardState.IsKeyDown(Keys.Down)) _rotX += 60f * dt;
        if (MouseState.IsButtonDown(MouseButton.Left))
        {
            _rotY += MouseState.Delta.X * 0.4f;
            _rotX += MouseState.Delta.Y * 0.4f;
        }
    }

    protected override void OnKeyDown(KeyboardKeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Keys.D1: _mode = Mode.Map; break;
            case Keys.D2: _mode = Mode.Stl; break;
            case Keys.D3: _mode = Mode.Overlay; break;
            case Keys.W: _wire = !_wire; break;
            case Keys.Z: _zScale *= 1.25f; break;
            case Keys.X: _zScale /= 1.25f; break;
            case Keys.R: _rotX = _rotY = 0f; _zoom = 1f; _zScale = 1f; break;
        }
        UpdateTitle();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        _zoom *= (float)Math.Pow(1.1, e.OffsetY);
    }

    protected override void OnResize(ResizeEventArgs e)
    {
        base.OnResize(e);
        GL.Viewport(0, 0, e.Width, e.Height);
    }

    protected override void OnUnload()
    {
        GL.DeleteBuffer(_meshMap.Vbo);
        GL.DeleteBuffer(_meshStl.Vbo);
        GL.DeleteVertexArray(_meshMap.Vao);
        GL.DeleteVertexArray(_meshStl.Vao);
        GL.DeleteProgram(_program);
        base.OnUnload();
    }

    private void UpdateTitle()
    {
        string m = _mode switch
        {
            Mode.Map => "из карты глубины",
            Mode.Stl => "из STL-файла",
            _ => "наложение (STL - сетка)"
        };
        Title = $"Карта глубины -> STL | {m} | масштаб Z x{_zScale:0.##}";
    }
}
