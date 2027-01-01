// SPDX-License-Identifier: MIT
namespace Somnium;

// Dados da câmera adaptados ao renderizador da Somnium, sem carregar assemblies de terceiros.
public abstract class CameraVolumeData : Component
{
    private protected CameraVolumeData(GameObject owner) : base(owner) { }
    protected Camera Lens => gameObject.GetComponent<Camera>()!;
    public LayerMask volumeLayerMask
    {
        get => (int)Lens.ReadLens("volumeMask");
        set => Lens.WriteLens("volumeMask", value.value & 65535);
    }
    protected Transform? Anchor
    {
        get => Runtime.Reference(gameObject.Send("unity:volumeAnchor"))?.transform;
        set => gameObject.Send("unity:setVolumeAnchor", value?.gameObject.id ?? "");
    }
}

public enum AntialiasingMode { None, FastApproximateAntialiasing }

public sealed partial class UniversalAdditionalCameraData : CameraVolumeData
{
    internal UniversalAdditionalCameraData(GameObject owner) : base(owner) { }
    public AntialiasingMode antialiasing
    {
        get => (AntialiasingMode)Lens.ReadLens("fxaa");
        set => Lens.WriteLens("fxaa", value == AntialiasingMode.FastApproximateAntialiasing ? 1 : 0);
    }
    public Transform? volumeTrigger { get => Anchor; set => Anchor = value; }
    public bool renderPostProcessing
    {
        get => Lens.ReadLens("post") != 0;
        set => Lens.WriteLens("post", value ? 1 : 0);
    }
    public bool renderShadows
    {
        get => Lens.ReadLens("shadows") != 0;
        set => Lens.WriteLens("shadows", value ? 1 : 0);
    }
}

public sealed class HDAdditionalCameraData : CameraVolumeData
{
    internal HDAdditionalCameraData(GameObject owner) : base(owner) { }
    public enum AntialiasingMode { None, FastApproximateAntialiasing }
    public AntialiasingMode antialiasing
    {
        get => (AntialiasingMode)Lens.ReadLens("fxaa");
        set => Lens.WriteLens("fxaa", value == AntialiasingMode.FastApproximateAntialiasing ? 1 : 0);
    }
    public Transform? volumeAnchorOverride { get => Anchor; set => Anchor = value; }
}

public static class CameraExtensions
{
    public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera) =>
        camera.GetComponent<UniversalAdditionalCameraData>() ?? camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
}

public static class GeometryUtility
{
    public static Plane[] CalculateFrustumPlanes(Camera camera)
    {
        var planes = new Plane[6];
        CalculateFrustumPlanes(camera, planes);
        return planes;
    }

    private static void CheckPlanes(Plane[] planes)
    {
        ArgumentNullException.ThrowIfNull(planes);
        if (planes.Length != 6) throw new ArgumentException("O volume de visão usa seis planos.", nameof(planes));
    }

    public static Plane[] CalculateFrustumPlanes(Matrix4x4 worldToProjectionMatrix)
    {
        var planes = new Plane[6];
        CalculateFrustumPlanes(worldToProjectionMatrix, planes);
        return planes;
    }

    public static void CalculateFrustumPlanes(Matrix4x4 worldToProjectionMatrix, Plane[] planes)
    {
        CheckPlanes(planes);
        var x = worldToProjectionMatrix.GetRow(0);
        var y = worldToProjectionMatrix.GetRow(1);
        var z = worldToProjectionMatrix.GetRow(2);
        var w = worldToProjectionMatrix.GetRow(3);
        // Volume homogêneo do Direct3D, com -w ≤ x,y ≤ w e 0 ≤ z ≤ w.
        planes[0] = ClipPlane(w + x);
        planes[1] = ClipPlane(w - x);
        planes[2] = ClipPlane(w + y);
        planes[3] = ClipPlane(w - y);
        planes[4] = ClipPlane(z);
        planes[5] = ClipPlane(w - z);
    }

    private static Plane ClipPlane(Vector4 row)
    {
        // Normalize também o termo constante. Em projeções de alcance muito longo,
        // o último plano pode ir ao infinito e restar somente a desigualdade constante.
        double x = row.x, y = row.y, z = row.z;
        double length = Math.Sqrt(x * x + y * y + z * z);
        if (length == 0) return new Plane(Vector3.zero, row.w);
        return new Plane(new Vector3((float)(x / length), (float)(y / length), (float)(z / length)),
            (float)(row.w / length));
    }

    public static void CalculateFrustumPlanes(Camera camera, Plane[] planes)
    {
        ArgumentNullException.ThrowIfNull(camera);
        CheckPlanes(planes);
        // Com acesso à lente preservamos os cortes exatos, inclusive quando a razão
        // entre longe e perto excede a precisão da matriz em ponto flutuante.
        var p = camera.transform.worldPosition;
        var q = camera.transform.worldRotation;
        bool ortho = camera.orthographic;
        float y = ortho ? camera.orthographicSize : MathF.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
        float x = y * camera.aspect;
        Plane Side(Vector3 direction, float span) => ortho
            ? new Plane(q * direction, p - q * direction * span)
            : new Plane(q * (direction + Vector3.forward * span), p);
        planes[0] = Side(Vector3.right, x);
        planes[1] = Side(Vector3.left, x);
        planes[2] = Side(Vector3.up, y);
        planes[3] = Side(Vector3.down, y);
        var forward = q * Vector3.forward;
        planes[4] = new Plane(forward, p + forward * camera.nearClipPlane);
        planes[5] = new Plane(-forward, p + forward * camera.farClipPlane);
    }

    public static bool TestPlanesAABB(Plane[] planes, Bounds bounds)
    {
        ArgumentNullException.ThrowIfNull(planes);
        foreach (var plane in planes)
        {
            var n = plane.normal;
            var r = Vector3.Dot(new(MathF.Abs(n.x), MathF.Abs(n.y), MathF.Abs(n.z)), bounds.extents);
            if (plane.GetDistanceToPoint(bounds.center) + r < 0) return false;
        }
        return true;
    }
}
