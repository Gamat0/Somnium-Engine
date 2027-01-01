// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class Studio
{
    JsonObject TerrainDraft()
    {
        var obj = Catalog["entity"]!.DeepClone().AsObject();
        ApplyPatch(obj, CatalogObjects()["terrain"]!.AsObject(), Catalog["defaults"]!.AsObject());
        obj["id"] = Id();
        obj["name"] = "Terreno";
        obj["parent"] = "";
        return obj;
    }

    void CreateTerrain()
    {
        if (!CanEdit) return;
        if (scene.S("mode") != "3D") { Log("Para gerar o relevo, abra uma cena 3D.", true); return; }
        if (scene.A("entities").Count >= 8192) { Log("O limite é de 8.192 objetos por cena.", true); return; }
        var obj = TerrainDraft();
        var document = new LandscapeData(obj, true);
        using var window = new LandscapeGenerationWindow(document, warp);
        if (window.ShowDialog(this) != DialogResult.OK) return;
        document.CommitTerrain(obj);
        Change(() =>
        {
            scene.A("entities").Add(obj);
            selected = obj.S("id");
            search.Clear();
        });
        expanded.Add("terrain");
        RevealInHierarchy();
    }

    void OpenTerrainNeighbors()
    {
        if (!CanEdit || ActiveEntity is not JsonObject source || source.B("locked")) return;
        void Add(int x, int z)
        {
            if (!CanEdit || source.Root != project || source.B("locked")) return;
            try
            {
                var tile = TerrainNeighbors.Create(scene, source, x, z, Id());
                Change(() =>
                {
                    source["terrain"]!["group"] = tile["terrain"].S("group");
                    scene.A("entities").Add(tile);
                    selected = tile.S("id");
                });
                RevealInHierarchy();
            }
            catch (InvalidOperationException e) { MessageBox.Show(this, e.Message, "Terrenos vizinhos", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }
        MenuAt([("Direita   +X", () => Add(1, 0)), ("Esquerda   −X", () => Add(-1, 0)),
                ("Frente   +Z", () => Add(0, 1)), ("Fundo   −Z", () => Add(0, -1))]);
    }
}
