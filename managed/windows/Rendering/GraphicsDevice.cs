// SPDX-License-Identifier: MIT
using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Somnium.Windows;

// Os tamanhos e a ordem dos campos acompanham native/d3d12/Renderer.h.
[StructLayout(LayoutKind.Sequential)]
internal readonly struct Vertex(Vector3 position, Vector3 normal, Vector2 uv, Vector4 color)
{
    public readonly Vector3 Position = position;
    public readonly Vector3 Normal = normal;
    public readonly Vector2 UV = uv;
    public readonly Vector4 Color = color;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PointSource
{
    public Vector4 PositionRange, ColorPower;
}

[StructLayout(LayoutKind.Sequential)]
internal struct LocalLight
{
    public PointSource Light;
    public Vector4 Direction, Cone;
}

[StructLayout(LayoutKind.Sequential)]
internal struct SpriteLight
{
    public Vector4 CenterRadii, ColorExponent, DirectionAngles, Ambient;
}

[StructLayout(LayoutKind.Sequential)]
internal struct FrameData
{
    public Matrix4x4 ViewProjection;
    public Vector4 EyeTime, BackgroundFog, SkyPower, Ground, SunDirection, SunPower;
    public PointSource Light0, Light1, Light2, Light3;
    public Vector4 Shadow;
    public Vector4 Direction0, Direction1, Direction2, Direction3;
}

[Flags]
internal enum DrawFlags : uint
{
    Unlit = 1, Alpha = 2, Additive = 4, Overlay = 8, Point = 16,
    Particles = 32, Wrap = 64, CastShadow = 128, AlphaWrite = 256,
    Backdrop = 512, Grid = 1024, Lagoon = 2048, NoReceive = 4096,
    Wireframe = 8192, Normals = 16384, UV = 32768, Depth = 65536, Albedo = 131072,
    Roughness = 262144, Metallic = 524288, DetailMaps = 1048576, Selected = 2097152,
    IgnoreAlpha = 4194304, NormalYUp = 8388608, UnlitEmission = 16777216,
    CullBack = 33554432, CullFront = 67108864, Skybox = 134217728, SpriteLit = 268435456,
    ShadowsOnly = 536870912, TwoSidedShadow = 1073741824
}

[StructLayout(LayoutKind.Sequential)]
internal struct DrawData
{
    public int Mesh, Texture;
    public DrawFlags Flags;
    public uint Program;
    public Matrix4x4 World;
    public Vector4 Color, EmissionMetal, UVTransform, Surface, VelocityGravity, EndColor;

    public void SetMaps(int normal, int metallicRoughness, int occlusion, int emission, float normalScale, float occlusionStrength)
    {
        if ((normal | metallicRoughness | occlusion | emission) == 0) return;
        Flags |= DrawFlags.DetailMaps;
        VelocityGravity = new(normal, metallicRoughness, occlusion, emission);
        EndColor = new(normalScale, occlusionStrength, 0, 0);
    }

    public DrawData(int mesh, Matrix4x4 world)
    {
        Mesh = mesh;
        World = world;
        Color = Vector4.One;
        UVTransform = new(1, 1, 0, 0);
        Surface = new(0.75f, 0, 0, 0);
    }
}

internal sealed class GraphicsException(string message) : InvalidOperationException(message);

internal sealed unsafe class GraphicsDevice : IDisposable
{
    private const string Library = "Somnium.Graphics.dll";

    [DllImport(Library, ExactSpelling = true, CharSet = CharSet.Unicode)]
    static extern nint sg_create(nint hwnd, string shaderDirectory, int forceWarp);
    [DllImport(Library)] static extern void sg_destroy(nint device);
    [DllImport(Library)] static extern nint sg_error();
    [DllImport(Library)] static extern nint sg_adapter(nint device);
    [DllImport(Library)] static extern double sg_gpu_milliseconds(nint device);
    [DllImport(Library)] static extern int sg_batches(nint device, int shadows);
    [DllImport(Library)] static extern int sg_instancing(nint device, int enabled);
    [DllImport(Library)] static extern int sg_frustum(nint device, int enabled);
    [DllImport(Library)] static extern int sg_culled(nint device);
    [DllImport(Library)] static extern int sg_volume_wheels(nint device, in ColorVolume volume);
    [DllImport(Library)] static extern int sg_clear(nint device);
    [DllImport(Library)] static extern int sg_surface(nint device, int id, byte* source, int bytes);
    [DllImport(Library)] static extern int sg_screen_program(nint device, int id, byte* source, int bytes);
    [DllImport(Library)] static extern int sg_screen_passes(nint device, int id, in Vector4 strengths);
    [DllImport(Library, ExactSpelling = true, CharSet = CharSet.Unicode)]
    static extern int sg_reload(nint device, string shaderDirectory);
    [DllImport(Library)] static extern int sg_resize(nint device, int width, int height);
    [DllImport(Library)]
    static extern int sg_mesh(nint device, int id, Vertex* vertices, int vertexCount,
                                                   int* indices, int indexCount);
    [DllImport(Library)] static extern int sg_texture(nint device, int id, nint pixels, int width, int height, int stride);
    [DllImport(Library)] static extern int sg_texture_data(nint device, int id, nint pixels, int width, int height, int stride);
    [DllImport(Library)] static extern int sg_render_camera(nint device, in FrameData frame, DrawData* data,
        int count, int layer, int layers, int clearDepth, int vsync);
    [DllImport(Library)] static extern int sg_render(nint device, in FrameData frame, DrawData* data, int count, int vsync);
    [DllImport(Library)] static extern int sg_lights(nint device, LocalLight* data, int count);
    [DllImport(Library)] static extern int sg_sprite_lights(nint device, SpriteLight* data, int count);
    [DllImport(Library)] static extern int sg_light_cells(nint device);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern int sg_shadow_source(nint device, int slot);
    [DllImport(Library)] static extern int sg_capture(nint device, nint pixels, int width, int height, int stride);

    private nint device;
    public string Adapter { get; }
    public double GpuMilliseconds => sg_gpu_milliseconds(device);
    bool instancing = true;
    public void EnableInstancing(bool value)
    {
        if (instancing == value) return;
        Check(sg_instancing(device, value ? 1 : 0));
        instancing = value;
    }
    public int Batches(bool shadow) => sg_batches(device, shadow ? 1 : 0);
    public int Culled => sg_culled(device);
    bool frustum = true;
    public void EnableFrustum(bool value)
    {
        if (frustum == value) return;
        Check(sg_frustum(device, value ? 1 : 0));
        frustum = value;
    }
    bool usingGrid, usingSpriteLights;
    public int LightCells => usingGrid ? sg_light_cells(device) : 0;
    internal bool HasShadowSourceQuery { get; private set; } = true;
    internal int ShadowSource(int slot)
    {
        if (!usingGrid || !HasShadowSourceQuery || (uint)slot >= 3) return -1;
        try { return sg_shadow_source(device, slot); }
        catch (EntryPointNotFoundException)
        {
            // Prévia com a biblioteca gráfica anterior. Não confundir indisponibilidade com atlas vazio.
            HasShadowSourceQuery = false;
            return -1;
        }
    }
    public void SetLights(ReadOnlySpan<LocalLight> lights)
    {
        if (lights.IsEmpty && !usingGrid) return;
        fixed (LocalLight* ptr = lights) Check(sg_lights(device, ptr, lights.Length));
        usingGrid = !lights.IsEmpty;
    }
    public void SetSpriteLights(ReadOnlySpan<SpriteLight> lights)
    {
        if (lights.IsEmpty && !usingSpriteLights) return;
        fixed (SpriteLight* ptr = lights) Check(sg_sprite_lights(device, ptr, lights.Length));
        usingSpriteLights = !lights.IsEmpty;
    }
    ColorVolume previousVolume;
    public void SetVolume(ColorVolume volume)
    {
        if (volume == previousVolume) return;
        Check(sg_volume_wheels(device, in volume));
        previousVolume = volume;
    }
    public int Width { get; private set; }
    public int Height { get; private set; }

    public GraphicsDevice(nint hwnd, int width, int height, string shaderDirectory, bool warp)
    {
        if (sizeof(Vertex) != 48 || sizeof(FrameData) != 368 || sizeof(DrawData) != 176 || sizeof(LocalLight) != 64 ||
            sizeof(SpriteLight) != 64 || sizeof(ColorVolume) != 17 * 16)
            throw new InvalidOperationException("O layout de dados do renderizador é incompatível.");
        device = sg_create(hwnd, Path.GetFullPath(shaderDirectory), warp ? 1 : 0);
        if (device == 0) Check(0);
        try
        {
            Adapter = Marshal.PtrToStringUni(sg_adapter(device)) ?? "Direct3D 12";
            Resize(width, height);
        }
        catch { Dispose(); throw; }
    }

    private static void Check(int result)
    {
        if (result == 0)
            throw new GraphicsException(Marshal.PtrToStringUni(sg_error()) ?? "Falha no Direct3D 12.");
    }

    public void Resize(int width, int height)
    {
        if ((Width == width && Height == height) || width < 1 || height < 1) return;
        Check(sg_resize(device, width, height));
        Width = width;
        Height = height;
    }

    public void Clear()
    {
        Check(sg_clear(device));
        usingGrid = usingSpriteLights = false;
    }
    public void Reload(string directory) => Check(sg_reload(device, directory));
    public void ScreenProgram(int id, string source)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(source);
        fixed (byte* p = bytes) Check(sg_screen_program(device, id, p, bytes.Length));
    }
    public void ScreenPasses(int id, Vector4 strengths) => Check(sg_screen_passes(device, id, in strengths));
    public void Surface(int id, string source)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(source);
        fixed (byte* p = bytes) Check(sg_surface(device, id, p, bytes.Length));
    }

    public void Mesh(int id, Geometry geometry)
    {
        fixed (Vertex* vertices = geometry.Vertices)
        fixed (int* indices = geometry.Indices)
            Check(sg_mesh(device, id, vertices, geometry.Vertices.Length, indices, geometry.Indices.Length));
    }

    public void Texture(int id, Bitmap source, bool linearData = false)
    {
        var bits = source.LockBits(new(0, 0, source.Width, source.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            Check(linearData ? sg_texture_data(device, id, bits.Scan0, bits.Width, bits.Height, bits.Stride)
                : sg_texture(device, id, bits.Scan0, bits.Width, bits.Height, bits.Stride));
        }
        finally { source.UnlockBits(bits); }
    }

    public void Render(in FrameData frame, ReadOnlySpan<DrawData> draws, bool vsync)
    {
        fixed (DrawData* ptr = draws)
            Check(sg_render(device, in frame, ptr, draws.Length, vsync ? 1 : 0));
    }

    public void RenderCamera(in FrameData frame, ReadOnlySpan<DrawData> draws, int layer, int layers, bool clearDepth, bool vsync)
    {
        if (layers == 1) { Render(in frame, draws, vsync); return; }
        fixed (DrawData* ptr = draws)
            Check(sg_render_camera(device, in frame, ptr, draws.Length, layer, layers, clearDepth ? 1 : 0, vsync ? 1 : 0));
    }

    public Bitmap Capture()
    {
        var image = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        try
        {
            var bits = image.LockBits(new(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Check(sg_capture(device, bits.Scan0, Width, Height, bits.Stride)); }
            finally { image.UnlockBits(bits); }
            return image;
        }
        catch { image.Dispose(); throw; }
    }

    public void Dispose()
    {
        if (device == 0) return;
        sg_destroy(device);
        device = 0;
    }
}
