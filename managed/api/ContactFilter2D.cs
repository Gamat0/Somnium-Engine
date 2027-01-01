// SPDX-License-Identifier: MIT
namespace Somnium;

/// <summary>Critérios de seleção para consultas de física 2D. Os métodos
/// IsFiltering retornam true quando o objeto ou a normal será descartado.</summary>
public struct ContactFilter2D
{
    public const float NormalAngleUpperLimit = 359.9999f;

    public bool useTriggers;
    public bool useLayerMask;
    public bool useDepth;
    public bool useOutsideDepth;
    public bool useNormalAngle;
    public bool useOutsideNormalAngle;
    public LayerMask layerMask;
    public float minDepth, maxDepth;
    public float minNormalAngle, maxNormalAngle;

    public static ContactFilter2D noFilter => new()
    {
        useTriggers = true,
        layerMask = Physics2D.AllLayers,
        minDepth = float.NegativeInfinity,
        maxDepth = float.PositiveInfinity,
        maxNormalAngle = NormalAngleUpperLimit
    };

    // Scripts anteriores à propriedade estática também usam a forma de instância.
    public ContactFilter2D NoFilter() => this = noFilter;
    public readonly bool isFiltering => !useTriggers || useLayerMask || useDepth || useNormalAngle;
    internal readonly int QueryMask => useLayerMask ? layerMask.value : Physics2D.AllLayers;

    public void SetLayerMask(LayerMask layerMask)
    {
        this.layerMask = layerMask;
        useLayerMask = true;
    }

    public void ClearLayerMask() => useLayerMask = false;

    public void SetDepth(float minDepth, float maxDepth)
    {
        this.minDepth = MathF.Min(minDepth, maxDepth);
        this.maxDepth = MathF.Max(minDepth, maxDepth);
        useDepth = true;
    }

    public void ClearDepth() => useDepth = false;

    public void SetNormalAngle(float minNormalAngle, float maxNormalAngle)
    {
        // Preserva o arco ao trocar limites ou atravessar 0°. Por exemplo,
        // [310,410] equivale a [-50,50] e [330,30] é ordenado para [30,330].
        float upper = MathF.Max(minNormalAngle, maxNormalAngle);
        // A largura pode perder a extremidade decimal menor em precisão simples.
        double width = (double)upper - MathF.Min(minNormalAngle, maxNormalAngle);
        if (width >= 360)
        {
            this.minNormalAngle = 0;
            this.maxNormalAngle = 360;
        }
        else
        {
            double end = upper % 360;
            if (end < 0) end += 360;
            this.minNormalAngle = (float)(end - width);
            this.maxNormalAngle = (float)end;
        }
        useNormalAngle = true;
    }

    public void ClearNormalAngle() => useNormalAngle = false;

    public readonly bool IsFilteringTrigger(Collider2D collider) => !useTriggers && collider.isTrigger;

    public readonly bool IsFilteringLayerMask(GameObject obj)
    {
        if (!useLayerMask) return false;
        // O colisor pode pertencer a vários dos 16 grupos físicos. A camada
        // do GameObject é usada para objetos que não possuem volume.
        int bits = (int)Host.Number(obj.Send("bodyGet", "layer"));
        if (bits == 0) bits = 1 << obj.layer;
        return (bits & layerMask.value) == 0;
    }

    public readonly bool IsFilteringDepth(GameObject obj)
    {
        if (!useDepth) return false;
        float z = Queries.Depth2D(obj);
        bool outside = z < MathF.Min(minDepth, maxDepth) || z > MathF.Max(minDepth, maxDepth);
        return outside != useOutsideDepth;
    }

    public readonly bool IsFilteringNormalAngle(Vector2 normal)
    {
        if (!useNormalAngle) return false;
        float angle = (float)(Math.Atan2(normal.y, normal.x) * (180 / Math.PI));
        return IsFilteringNormalAngle(angle);
    }

    public readonly bool IsFilteringNormalAngle(float angle)
    {
        if (!useNormalAngle) return false;
        // NormalAngleUpperLimit é um limite inclusivo distinto de uma volta.
        // Preserve ângulos negativos já dentro de um arco que atravessa zero.
        angle %= 360;
        if (angle < 0 && angle < minNormalAngle) angle += 360;
        else if (minNormalAngle < 0 && angle > maxNormalAngle) angle -= 360;
        bool outside = angle < minNormalAngle || angle > maxNormalAngle;
        return outside != useOutsideNormalAngle;
    }
}
