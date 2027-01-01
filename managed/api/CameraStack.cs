// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Somnium;

public enum CameraRenderType { Base, Overlay }

public sealed partial class UniversalAdditionalCameraData
{
    // A API URP expõe List<Camera>, cujas mutações não podem ser interceptadas.
    // Só acompanhamos listas já consultadas e só enviamos a ordem quando mudou.
    private static readonly HashSet<UniversalAdditionalCameraData> observed = [];
    private List<Camera>? stack;
    private Camera[] saved = [];

    public CameraRenderType renderType
    {
        get => (CameraRenderType)Lens.ReadLens("renderType");
        set
        {
            if (value == renderType) return;
            if (!Host.Flag(gameObject.Send("unity:setRenderType", x: (int)value)))
            {
                Debug.LogWarning("A câmera principal deve ser Base. Escolha uma câmera de sobreposição diferente.");
                return;
            }
            if (value == CameraRenderType.Overlay)
            {
                stack?.Clear();
                saved = [];
            }
            else Forget(gameObject, false);
        }
    }

    public bool clearDepth
    {
        get => Lens.ReadLens("clearDepth") != 0;
        set => Lens.WriteLens("clearDepth", value ? 1 : 0);
    }

    public List<Camera> cameraStack
    {
        get
        {
            // Assim como no URP, uma câmera Overlay não possui uma pilha própria.
            if (renderType != CameraRenderType.Base) return null!;
            if (stack != null) return stack;
            stack = [];
            using var ids = JsonDocument.Parse(gameObject.Send("unity:cameraStack"));
            foreach (var id in ids.RootElement.EnumerateArray())
                if (Runtime.Reference(id.GetString()!)?.GetComponent<Camera>() is { } camera)
                    stack.Add(camera);
            saved = stack.ToArray();
            observed.Add(this);
            return stack;
        }
    }

    internal static void FlushStacks()
    {
        foreach (var data in observed)
        {
            var list = data.stack!;
            if (list.Count == data.saved.Length && list.SequenceEqual(data.saved)) continue;
            if (list.Count <= 8 && list.All(c => c != null) &&
                Host.Flag(data.gameObject.Send("unity:setCameraStack", JsonSerializer.Serialize(list.Select(c => c.gameObject.id).ToArray()))))
            {
                data.saved = list.ToArray();
                continue;
            }
            // O script pode conservar uma referência à lista. Reverta no mesmo objeto.
            list.Clear();
            list.AddRange(data.saved);
            Debug.LogWarning("Pilha inválida. Use até oito câmeras Overlay distintas. A pilha anterior foi preservada.");
        }
    }

    internal static void Forget(GameObject owner, bool removed = true)
    {
        if (removed) observed.RemoveWhere(data => data.gameObject == owner);
        foreach (var data in observed)
        {
            data.stack!.RemoveAll(c => c is not null && c.gameObject == owner);
            if (Array.Exists(data.saved, c => c.gameObject == owner))
                data.saved = data.saved.Where(c => c.gameObject != owner).ToArray();
        }
    }

    internal static void ResetStacks() => observed.Clear();
}
