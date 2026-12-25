using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace DeepSeaTreasureHunt;

internal static class Program
{
    private static IWindow _window = null!;
    private static GL _gl = null!;
    private static IInputContext _input = null!;

    private static void Main()
    {
        WindowOptions options = WindowOptions.Default;
        options.Title = "Melytengeri kincsvadaszat - Deep Sea Treasure Hunt";
        options.Size = new Vector2D<int>(1280, 720);
        options.PreferredDepthBufferBits = 24;
        options.API = new GraphicsAPI(
            ContextAPI.OpenGL,
            ContextProfile.Core,
            ContextFlags.ForwardCompatible,
            new APIVersion(3, 3));

        _window = Window.Create(options);
        _window.Load += OnLoad;
        _window.Render += OnRender;
        _window.FramebufferResize += OnFramebufferResize;
        _window.Closing += OnClosing;

        _window.Run();
        _window.Dispose();
    }

    private static void OnLoad()
    {
        _gl = GL.GetApi(_window);
        _input = _window.CreateInput();

        foreach (IKeyboard keyboard in _input.Keyboards)
        {
            keyboard.KeyDown += (_, key, _) =>
            {
                if (key == Key.Escape)
                    _window.Close();
            };
        }

        _gl.Enable(EnableCap.DepthTest);
        _gl.ClearColor(0.03f, 0.14f, 0.26f, 1.0f);
    }

    private static void OnRender(double deltaTime)
    {
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    private static void OnFramebufferResize(Vector2D<int> size)
    {
        _gl.Viewport(size);
    }

    private static void OnClosing()
    {
        _input?.Dispose();
        _gl?.Dispose();
    }
}
