// SPDX-License-Identifier: MIT
namespace Somnium;

// O jogo usa os pixels lógicos do projeto, independentemente do zoom da janela de prévia.
public static class Screen
{
    public static int width => (int)Host.Number(Host.Send("unity:width"));
    public static int height => (int)Host.Number(Host.Send("unity:height"));
}

public sealed partial class Camera
{
    internal float ReadLens(string key) => (float)Host.Number(gameObject.Send("unity:lens", key));
    internal void WriteLens(string key, float value) => gameObject.Send("unity:setLens", key, value);
    public bool enabled { get => ReadLens("enabled") != 0; set => WriteLens("enabled", value ? 1 : 0); }
    public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy;
    public float fieldOfView { get => ReadLens("fov"); set => WriteLens("fov", value); }
    public bool orthographic { get => ReadLens("ortho") != 0; set => WriteLens("ortho", value ? 1 : 0); }
    public float orthographicSize { get => ReadLens("size") * .5f; set => WriteLens("size", value * 2); }
    public int cullingMask { get => (int)ReadLens("mask"); set => WriteLens("mask", value & 65535); }
    public int pixelWidth => Screen.width;
    public int pixelHeight => Screen.height;
    public float aspect => (float)pixelWidth / pixelHeight;
    public float nearClipPlane { get => ReadLens("near"); set => WriteLens("near", value); }
    public float farClipPlane { get => ReadLens("far"); set => WriteLens("far", value); }
    public Color backgroundColor
    {
        get => Color.FromHex(gameObject.Send("unity:cameraColor"));
        set => gameObject.Send("unity:setCameraColor", value.ToHex());
    }

    public static Camera[] allCameras => Array.ConvertAll(
        Host.Send("unity:cameras").Split(',', StringSplitOptions.RemoveEmptyEntries),
        id => Runtime.Reference(id)!.GetComponent<Camera>()!);
    public static int allCamerasCount => allCameras.Length;
    public static int GetAllCameras(Camera[] cameras)
    {
        ArgumentNullException.ThrowIfNull(cameras);
        var active = allCameras;
        if (cameras.Length < active.Length) throw new ArgumentException("O vetor não comporta as câmeras ativas.");
        active.CopyTo(cameras, 0);
        return active.Length;
    }

    public static float VerticalToHorizontalFieldOfView(float verticalFieldOfView, float aspectRatio) =>
        2 * MathF.Atan(MathF.Tan(verticalFieldOfView * (.5f * Mathf.Deg2Rad)) * aspectRatio) * Mathf.Rad2Deg;
    public static float HorizontalToVerticalFieldOfView(float horizontalFieldOfView, float aspectRatio) =>
        VerticalToHorizontalFieldOfView(horizontalFieldOfView, 1 / aspectRatio);

    // O pivô herda a posição e a orientação do mundo, sem deformar a lente pela escala.
    public Matrix4x4 cameraToWorldMatrix =>
        Matrix4x4.TRS(transform.worldPosition, transform.worldRotation, Vector3.one);
    public Matrix4x4 worldToCameraMatrix =>
        Matrix4x4.Rotate(Quaternion.Inverse(transform.worldRotation)) * Matrix4x4.Translate(-transform.worldPosition);

    public Matrix4x4 projectionMatrix
    {
        get
        {
            if (!orthographic) return Matrix4x4.Perspective(fieldOfView, aspect, nearClipPlane, farClipPlane);
            float y = orthographicSize, x = y * aspect;
            return Matrix4x4.Ortho(-x, x, -y, y, nearClipPlane, farClipPlane);
        }
    }

    // A Somnium não desloca amostras entre quadros.
    public Matrix4x4 nonJitteredProjectionMatrix => projectionMatrix;
    public Matrix4x4 cullingMatrix => projectionMatrix * worldToCameraMatrix;

    public enum MonoOrStereoscopicEye { Left, Right, Mono }

    public void CalculateFrustumCorners(Rect viewport, float z, MonoOrStereoscopicEye eye, Vector3[] outCorners)
    {
        ArgumentNullException.ThrowIfNull(outCorners);
        if (outCorners.Length < 4) throw new ArgumentException("São necessários quatro cantos.");
        if (eye != MonoOrStereoscopicEye.Mono)
            throw new NotSupportedException("A câmera da Somnium usa projeção mono.");
        // CalculateFrustumCorners ajusta os vetores por Z também na projeção
        // ortográfica, com a distância de referência a 97,5% do intervalo de corte.
        // ViewportToWorldPoint e os planos de recorte conservam a altura constante.
        float h = orthographic
            ? orthographicSize * z / Mathf.Lerp(nearClipPlane, farClipPlane, .975f)
            : HalfHeight(z);
        float w = h * aspect;
        Vector3 Corner(float x, float y) => new((2 * x - 1) * w, (2 * y - 1) * h, -z);
        outCorners[0] = Corner(viewport.xMin, viewport.yMin);
        outCorners[1] = Corner(viewport.xMin, viewport.yMax);
        outCorners[2] = Corner(viewport.xMax, viewport.yMax);
        outCorners[3] = Corner(viewport.xMax, viewport.yMin);
    }

    // A projeção dos dois renderizadores usa -Z à frente e campo de visão vertical.
    private float HalfHeight(float depth) =>
        orthographic ? orthographicSize : depth * MathF.Tan(fieldOfView * (.5f * Mathf.Deg2Rad));

    public Vector3 WorldToViewportPoint(Vector3 position)
    {
        var local = Quaternion.Inverse(transform.worldRotation) * (position - transform.worldPosition);
        float depth = -local.z, h = HalfHeight(depth);
        if (h == 0) return new(.5f, .5f, depth);
        return new(.5f * (local.x / (h * aspect) + 1), .5f * (local.y / h + 1), depth);
    }

    public Vector3 ViewportToWorldPoint(Vector3 position)
    {
        float h = HalfHeight(position.z);
        var local = new Vector3((2 * position.x - 1) * h * aspect, (2 * position.y - 1) * h, -position.z);
        return transform.worldPosition + transform.worldRotation * local;
    }

    public Vector3 ViewportToScreenPoint(Vector3 position) =>
        new(position.x * pixelWidth, position.y * pixelHeight, position.z);
    public Vector3 ScreenToViewportPoint(Vector3 position) =>
        new(position.x / pixelWidth, position.y / pixelHeight, position.z);
    public Vector3 WorldToScreenPoint(Vector3 position) => ViewportToScreenPoint(WorldToViewportPoint(position));
    public Vector3 ScreenToWorldPoint(Vector3 position) => ViewportToWorldPoint(ScreenToViewportPoint(position));
    public Ray ScreenPointToRay(Vector3 pos) => ViewportPointToRay(ScreenToViewportPoint(pos));
    public Ray ViewportPointToRay(Vector3 pos)
    {
        float h = HalfHeight(nearClipPlane);
        var local = new Vector3((2 * pos.x - 1) * h * aspect, (2 * pos.y - 1) * h, -nearClipPlane);
        var turn = transform.worldRotation;
        return new Ray(transform.worldPosition + turn * local, turn * (orthographic ? Vector3.forward : local));
    }
}
