// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Somnium;

public partial class Collider
{
    public bool Raycast(Ray ray, out RaycastHit hitInfo, float maxDistance)
    {
        hitInfo = default;
        if (this is Collider2D || gameObject.Removed || gameObject.PendingDestroy || maxDistance < 0) return false;
        if (float.IsNaN(maxDistance)) throw new ArgumentOutOfRangeException(nameof(maxDistance));
        Vector3 d = ray.direction;
        if (d == Vector3.zero) return false;
        string args = string.Create(CultureInfo.InvariantCulture,
            $"{gameObject.id},{(double)maxDistance:R},{(double)d.x:R},{(double)d.y:R},{(double)d.z:R}");
        hitInfo = Queries.DecodeHit(Host.Send("query", "colliderRay3", args, ray.origin.x, ray.origin.y, ray.origin.z));
        return hitInfo.hasHit;
    }
}

public partial class Rigidbody
{
    public bool SweepTest(Vector3 direction, out RaycastHit hitInfo, float maxDistance = Mathf.Infinity,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
    {
        hitInfo = Queries.DecodeHit(Sweep("bodySweep3", direction, maxDistance, queryTriggerInteraction));
        return hitInfo.hasHit;
    }

    public RaycastHit[] SweepTestAll(Vector3 direction, float maxDistance = Mathf.Infinity,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal) =>
        Queries.DecodeHits(Sweep("bodySweepAll3", direction, maxDistance, queryTriggerInteraction));

    public bool UnitySweepTest(Vector3 direction, out RaycastHit hitInfo, float maxDistance = Mathf.Infinity,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
    {
        hitInfo = Queries.DecodeHit(Sweep("bodySweep3", direction, maxDistance, queryTriggerInteraction, true));
        return hitInfo.hasHit;
    }

    public RaycastHit[] UnitySweepTestAll(Vector3 direction, float maxDistance = Mathf.Infinity,
        QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal) =>
        Queries.DecodeHits(Sweep("bodySweepAll3", direction, maxDistance, queryTriggerInteraction, true));

    private string Sweep(string kind, Vector3 direction, float limit, QueryTriggerInteraction interaction, bool converted = false)
    {
        if (this is Rigidbody2D || gameObject.Removed || gameObject.PendingDestroy || limit < 0 ||
            direction == Vector3.zero) return "";
        if (float.IsNaN(limit)) throw new ArgumentOutOfRangeException(nameof(limit));
        int sensors = Physics.Triggers(interaction, null) ? 1 : 0;
        string args = string.Create(CultureInfo.InvariantCulture,
            $"{gameObject.id},{sensors},{(double)limit:R},{(converted ? 1 : 0)}");
        return Host.Send("query", kind, args, direction.x, direction.y, direction.z);
    }
}
