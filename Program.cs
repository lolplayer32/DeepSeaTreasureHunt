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

    private static GlObject _submarineMesh = null!;
    private static Texture _submarineTexture = null!;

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

        // Load submarine .obj + texture from Resources/ using ObjResourceReader & StbImageSharp
        _submarineMesh = ObjResourceReader.Load(_gl, Path.Combine("Resources", "submarine.obj"), targetMaxExtent: 2.0f);
        _submarineTexture = Texture.LoadFromFile(_gl, Path.Combine("Resources", "submarine.png"));
    }

    private static void OnUpdate(double deltaTime)
    {
        _elapsedTime += (float)deltaTime;
    }

    private static void OnRender(double deltaTime)
    {
        _gl.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        float aspect = _window.FramebufferSize.X / MathF.Max(1f, _window.FramebufferSize.Y);

        // Orbiting preview camera so the loaded submarine model is visible from all angles
        float orbitAngle = _elapsedTime * 0.45f;
        Vector3D<float> cameraPos = new(
            MathF.Sin(orbitAngle) * 5.2f,
            3.6f,
            MathF.Cos(orbitAngle) * 5.2f);
        Vector3D<float> cameraTarget = new(0f, 2.2f, 0f);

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

        // Render loaded .obj submarine gently bobbing above the seabed
        float bobOffset = 0.16f * MathF.Sin(_elapsedTime * 1.8f);
        Matrix4X4<float> subModel = Matrix4X4.CreateTranslation(0f, 2.2f + bobOffset, 0f);

        _submarineTexture.Bind(TextureUnit.Texture0);
        _phongShader.SetModelAndNormal(subModel);
        _phongShader.SetInt("uTexture", 0);
        _phongShader.SetBool("uUseTexture", true);
        _phongShader.SetBool("uUseSeabedPattern", false);
        _phongShader.SetVector3("uObjectColor", Vector3D<float>.One);
        _phongShader.SetFloat("uAmbientStrength", 0.32f);
        _phongShader.SetFloat("uSpecularStrength", 0.55f);
        _phongShader.SetFloat("uShininess", 48f);
        _submarineMesh.Render();
        _submarineTexture.Unbind();

        // Render underwater skybox last with DepthFunc.Lequal
        _skybox.Render(view, projection);
    }

    private static void OnFramebufferResize(Vector2D<int> size)
    {
        _gl.Viewport(size);
    }

    private static void OnClosing()
    {
        _submarineTexture?.Dispose();
        _submarineMesh?.Dispose();
        _seabed?.Dispose();
        _seabedTexture?.Dispose();
        _skybox?.Dispose();
        _phongShader?.Dispose();
        _input?.Dispose();
        _gl?.Dispose();
    }
}
