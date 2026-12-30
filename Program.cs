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

    private static ShaderProgram _phongShader = null!;
    private static Skybox _skybox = null!;
    private static Texture _seabedTexture = null!;
    private static GlObject _seabed = null!;
    private static GlObject _demoBlock = null!;

    private static float _elapsedTime;

    // Deep-sea color palette & slightly angled underwater sunlight
    private static readonly Vector3D<float> DeepSeaFogColor = new(0.03f, 0.14f, 0.26f);
    private static readonly Vector3D<float> LightPosition = new(24f, 45f, 18f);
    private static readonly Vector3D<float> LightColor = new(0.75f, 0.90f, 1.0f);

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
        _window.Update += OnUpdate;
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
        _gl.DepthFunc(DepthFunction.Less);
        _gl.ClearColor(DeepSeaFogColor.X, DeepSeaFogColor.Y, DeepSeaFogColor.Z, 1.0f);

        _phongShader = new ShaderProgram(_gl, Path.Combine("Shaders", "phong.vert"), Path.Combine("Shaders", "phong.frag"));
        _skybox = new Skybox(_gl, faceResolution: 256);
        _seabedTexture = Texture.CreateSeabedTexture(_gl, size: 256);
        _seabed = GlObject.CreateSeabed(_gl, size: 140f, subdivisions: 48, uvRepeat: 18f);
        _demoBlock = GlObject.CreateBox(_gl, 2.2f, 1.6f, 2.2f);
    }

    private static void OnUpdate(double deltaTime)
    {
        _elapsedTime += (float)deltaTime;
    }

    private static void OnRender(double deltaTime)
    {
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        float aspect = _window.FramebufferSize.X / MathF.Max(1f, _window.FramebufferSize.Y);

        // Slow camera orbit so the 360-degree underwater skybox & sunlight shafts are clearly visible
        float orbitAngle = _elapsedTime * 0.25f;
        Vector3D<float> cameraPos = new(
            MathF.Sin(orbitAngle) * 16f,
            6.5f,
            MathF.Cos(orbitAngle) * 16f);
        Vector3D<float> cameraTarget = new(0f, 3.2f, 0f);

        Matrix4X4<float> view = Matrix4X4.CreateLookAt(cameraPos, cameraTarget, Vector3D<float>.UnitY);
        Matrix4X4<float> projection = Matrix4X4.CreatePerspectiveFieldOfView(
            MathF.PI / 3f,
            aspect,
            0.1f,
            200f);

        _phongShader.Use();
        _phongShader.SetMatrix4("uView", view);
        _phongShader.SetMatrix4("uProjection", projection);
        _phongShader.SetVector3("uLightPos", LightPosition);
        _phongShader.SetVector3("uLightColor", LightColor);
        _phongShader.SetVector3("uViewPos", cameraPos);
        _phongShader.SetVector3("uFogColor", DeepSeaFogColor);
        _phongShader.SetFloat("uFogDensity", 0.015f);
        _phongShader.SetFloat("uAlpha", 1.0f);

        // Render textured seabed (y = 0)
        _seabedTexture.Bind(TextureUnit.Texture0);
        _phongShader.SetModelAndNormal(Matrix4X4<float>.Identity);
        _phongShader.SetInt("uTexture", 0);
        _phongShader.SetBool("uUseTexture", true);
        _phongShader.SetBool("uUseSeabedPattern", false);
        _phongShader.SetVector3("uObjectColor", Vector3D<float>.One);
        _phongShader.SetFloat("uAmbientStrength", 0.42f);
        _phongShader.SetFloat("uSpecularStrength", 0.14f);
        _phongShader.SetFloat("uShininess", 16f);
        _seabed.Render();
        _seabedTexture.Unbind();

        // Temporary lit test block (will be replaced by submarine.obj in the next commit)
        Matrix4X4<float> blockModel =
            Matrix4X4.CreateRotationY(_elapsedTime * 0.45f) *
            Matrix4X4.CreateTranslation(0f, 0.8f, 0f);
        _phongShader.SetModelAndNormal(blockModel);
        _phongShader.SetBool("uUseTexture", false);
        _phongShader.SetBool("uUseSeabedPattern", false);
        _phongShader.SetVector3("uObjectColor", new Vector3D<float>(0.24f, 0.45f, 0.56f));
        _phongShader.SetFloat("uAmbientStrength", 0.25f);
        _phongShader.SetFloat("uSpecularStrength", 0.45f);
        _phongShader.SetFloat("uShininess", 32f);
        _demoBlock.Render();

        // Render underwater skybox last with DepthFunc.Lequal
        _skybox.Render(view, projection);
    }

    private static void OnFramebufferResize(Vector2D<int> size)
    {
        _gl.Viewport(size);
    }

    private static void OnClosing()
    {
        _demoBlock?.Dispose();
        _seabed?.Dispose();
        _seabedTexture?.Dispose();
        _skybox?.Dispose();
        _phongShader?.Dispose();
        _input?.Dispose();
        _gl?.Dispose();
    }
}
