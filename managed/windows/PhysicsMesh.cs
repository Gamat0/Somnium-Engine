// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class PhysicsModel
{
    public void BakeMesh(JsonObject? project)
    {
        if (Flat) throw new InvalidDataException("A malha de colisão exige uma cena 3D.");
        var entity = Root();
        var data = PhysicsMesh.Bake(entity, project);
        if (JsonNode.DeepEquals(Collider?["triangleMesh"], data)) return;
        if (Collider == null) AddBody(false);
        else Remember();
        Collider!["triangleMesh"] = data;
    }

    public void RemoveMesh()
    {
        if (Collider?["triangleMesh"] == null) return;
        Remember();
        Collider.Remove("triangleMesh");
    }
}
