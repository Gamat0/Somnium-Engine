// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    // Preferência da sessão. Não serializar IDs do editor no documento nem no Player.
    readonly Dictionary<string, string> defaultParents = [];
    string DefaultParent => defaultParents.GetValueOrDefault(scene.S("id"), "");
    bool FirstPersonCamera(JsonObject obj) => obj.S("id") == scene.S("camera") &&
        scene.Objects("entities").Any(e => e["controller"].S("mode") == "first");

    void ClearDefaultParent()
    {
        if (!defaultParents.Remove(scene.S("id"))) return;
        left.Invalidate();
        Log("Os próximos objetos serão criados na raiz da cena.");
    }

    void SetDefaultParent()
    {
        if (!CanEdit || inspectHierarchy) return;
        if (selection.Count != 1 || ActiveEntity is not { } parent)
        {
            Log("Escolha um único objeto como pai padrão."); return;
        }
        if (parent.B("locked")) { Log("Desbloqueie o objeto para usá-lo como pai padrão."); return; }
        if (HierarchyLevel(parent) >= 64)
        {
            Log("Este objeto já ocupa o último nível da Hierarquia."); return;
        }
        defaultParents[scene.S("id")] = selected;
        left.Invalidate();
        Log($"Pai padrão da cena   ·   {parent.S("name")}");
    }

    int HierarchyLevel(JsonObject obj)
    {
        int level = 0;
        while (obj.S("parent") != "")
        {
            if (++level > 64 || !treeById.TryGetValue(obj.S("parent"), out var parent))
                throw new InvalidDataException("Confira os pais e o limite de 64 níveis da hierarquia.");
            obj = parent;
        }
        return level;
    }

    // Corpos, agentes e controles continuam no espaço da cena, mesmo com um pai fixado.
    string CreationParent(JsonObject item)
    {
        if (DefaultParent == "" || inspectHierarchy || HasBody(item)) return "";
        if (item["camera"] != null && scene.S("camera") == "" &&
            (inactiveTree.Contains(DefaultParent) || scene.Objects("entities").Any(e => e["controller"].S("mode") == "first")))
            return "";
        return DefaultParent;
    }

    void MoveSelectionToRoot()
    {
        if (!CanEdit || inspectHierarchy || selection.Count == 0) return;
        if (SelectionRoots().All(e => e.S("parent") == "")) { Log("A seleção já está na raiz da cena."); return; }
        try { ParentTo(""); RevealInHierarchy(); }
        catch (InvalidDataException ex) { Log(ex.Message, true); }
    }

    // Inserir um nível entre irmãos preserva o referencial local, mesmo com escala
    // não uniforme nos ancestrais. Só a translação dos filhos precisa ser ajustada.
    void CreateEmptyParent()
    {
        if (!CanEdit || inspectHierarchy || currentDrop != null) return;
        var roots = SelectionRoots();
        if (roots.Count == 0) { Log("Selecione os objetos que receberão o novo pai."); return; }
        if (scene.A("entities").Count >= 8192) { Log("O limite é de 8.192 objetos por cena.", true); return; }
        string container = roots[0].S("parent");
        if (roots.Any(o => o.S("parent") != container))
        {
            Log("Escolha irmãos para criar um pai vazio. Para reunir ramos diferentes, use Agrupar seleção."); return;
        }
        if (roots.Any(o => o.B("locked"))) { Log("Desbloqueie os objetos antes de criar o pai."); return; }
        if (roots.Any(HasBody) || roots.Any(FirstPersonCamera))
        {
            Log("Corpos físicos, agentes, controles e a câmera em primeira pessoa precisam ficar na raiz."); return;
        }
        if (roots.Any(o => o["prefabLink"].S("root") is { Length: > 0 } root && root != o.S("id")))
        {
            Log("Para inserir um pai dentro de uma instância, edite o prefab ou desvincule a instância."); return;
        }
        var children = scene.Objects("entities").ToLookup(e => e.S("parent"));
        bool Fits(JsonObject obj, int level) => level <= 64 && children[obj.S("id")].All(child => Fits(child, level + 1));
        int depth = HierarchyLevel(roots[0]) + 1;
        if (!roots.All(o => Fits(o, depth))) { Log("A hierarquia ultrapassa o limite de 64 níveis."); return; }

        var positions = roots.Select(o => SceneData.Vec(o["position"])).ToArray();
        var center = new Vector3(positions.Average(p => p.X), positions.Average(p => p.Y), positions.Average(p => p.Z));
        var offsets = positions.Select(p => p - center).ToArray();
        if (offsets.Any(v => Math.Abs(v.X) > 1e6f || Math.Abs(v.Y) > 1e6f || Math.Abs(v.Z) > 1e6f))
        {
            Log("A distância entre os objetos excede o limite de posição local."); return;
        }
        var parent = NewEmptyIn(container);
        parent["position"] = Coordinates(center);
        string id = parent.S("id");
        int index = scene.A("entities").IndexOf(roots[0]);
        Change(() =>
        {
            scene.A("entities").Insert(index, parent);
            for (int i = 0; i < roots.Count; ++i)
            {
                roots[i]["parent"] = id;
                roots[i]["position"] = Coordinates(offsets[i]);
            }
            SetSelectionOnly(id);
        });
        RevealInHierarchy();
    }
}
