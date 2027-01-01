// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    enum TreeSlot { Inside, Before, After }
    readonly record struct TreeDrop(string Target, TreeSlot Slot, bool Valid);
    TreeDrop? currentDrop;
    bool cancellingTreeDrag;
    long nextTreeScroll;
    bool AllowTreeMove => CanEdit && !inspectHierarchy && search.Text.Trim().Length == 0;

    TreeDrop? LocateTreeDrop(string dragged, Point point)
    {
        if (!AllowTreeMove || point.X < TreeGutter || point.X >= TreeWidth || point.Y < TreeBody || point.Y >= TreeBody + TreeHeight)
            return null;
        int index = TreeIndex(point);
        if (index >= hierarchy.Count && index < hierarchy.Count + TreeLinkedScenes) return null;
        // O cabeçalho e o espaço depois da lista designam a raiz.
        var target = index >= 0 && index < hierarchy.Count ? hierarchy[index].obj : null;
        int position = (point.Y - TreeBody + left.Offset) % TreeRow;
        TreeSlot slot = target == null ? TreeSlot.Inside :
            position < 4 ? TreeSlot.Before : position >= TreeRow - 4 ? TreeSlot.After : TreeSlot.Inside;

        bool selectedDrag = selection.Contains(dragged);
        for (var parent = target; parent != null; parent = treeById.GetValueOrDefault(parent.S("parent")))
            if (selectedDrag ? selection.Contains(parent.S("id")) : dragged == parent.S("id"))
                return new(target.S("id"), slot, false);

        bool child = target != null && (slot == TreeSlot.Inside || target.S("parent") != "");
        bool Eligible(JsonObject obj) => !obj.B("locked") && (!child || !HasBody(obj) && !FirstPersonCamera(obj));
        bool valid = selectedDrag && selection.Count > 1 ? SelectionRoots().All(Eligible)
            : treeById.TryGetValue(dragged, out var item) && Eligible(item);
        return new(target.S("id"), slot, valid);
    }

    void DragToParent(string id, Point point, bool end)
    {
        if (cancellingTreeDrag) return;
        if (DropOnEvent(id, point, end))
        {
            currentDrop = null;
            left.Invalidate();
            return;
        }
        if (!end && AllowTreeMove && point.X >= TreeGutter && point.X < TreeWidth &&
            point.Y >= TreeObjectsTop && point.Y < TreeBody + TreeHeight && clock.ElapsedMilliseconds >= nextTreeScroll)
        {
            int direction = point.Y < TreeObjectsTop + 12 ? -1 : point.Y >= TreeBody + TreeHeight - 12 ? 1 : 0;
            if (direction != 0)
            {
                left.ScrollBy(direction * TreeRow, TreeExtent, TreeHeight);
                nextTreeScroll = clock.ElapsedMilliseconds + 90;
            }
        }
        var target = LocateTreeDrop(id, point);
        currentDrop = end ? null : target;
        left.Invalidate();
        if (!end || target is not { Valid: true } destination) return;
        var anchor = scene.Item("entities", destination.Target);
        string parent = destination.Slot == TreeSlot.Inside ? destination.Target : anchor.S("parent");
        if (!selection.Contains(id)) PickEntity(id);
        ParentTo(parent, placement: destination);
        ScrollToSelected();
    }

    void PaintDrop(Sheet s, string id, int start, Rectangle bounds)
    {
        if (currentDrop is not { } drop || drop.Target != id) return;
        if (!drop.Valid || drop.Slot == TreeSlot.Inside)
        {
            var target = new Rectangle(TreeGutter, bounds.Y, bounds.Width - TreeGutter, bounds.Height);
            var color = drop.Valid ? Accent : Chrome.Error;
            s.Fill(target, Color.FromArgb(34, color));
            s.Box(target, color);
            return;
        }
        int y = drop.Slot == TreeSlot.Before ? bounds.Y : bounds.Bottom - 2;
        s.Fill(new(start - 12, y, bounds.Width - start + 10, 2), Accent);
        s.Fill(new(start - 14, y - 1, 4, 4), Accent);
    }

    // A ordem salva é a dos objetos da cena. Os filhos permanecem ligados pelo
    // ID. Reordenar irmãos não recompõe matrizes nem altera valores locais.
    void MoveSiblings(int direction)
    {
        if (!AllowTreeMove || selection.Count == 0) return;
        var roots = SelectionRoots();
        if (roots.Count == 0) return;
        var parent = roots[0].S("parent");
        if (roots.Any(t => t.S("parent") != parent)) { Log("Escolha objetos que tenham o mesmo pai para movê-los na lista."); return; }
        if (roots.Any(t => t.B("locked"))) { Log("Desbloqueie a seleção antes de movê-la."); return; }
        var members = roots.Select(t => t.S("id")).ToHashSet();
        var siblings = scene.Objects("entities").Where(t => t.S("parent") == parent).ToArray();
        bool moved = false;
        for (int i = direction < 0 ? 1 : siblings.Length - 2; i >= 0 && i < siblings.Length; i -= direction)
        {
            int before = i + direction;
            if (!members.Contains(siblings[i].S("id")) || members.Contains(siblings[before].S("id"))) continue;
            (siblings[i], siblings[before]) = (siblings[before], siblings[i]);
            moved = true;
        }
        if (!moved) return;
        int slot = 0;
        var order = scene.Objects("entities").Select(o => o.S("parent") == parent ? siblings[slot++] : o).ToList();
        Change(() => WriteTreeOrder(order));
        ScrollToSelected();
    }

    List<JsonObject>? PlanTreeOrder(List<JsonObject> roots, string parent, TreeDrop placement)
    {
        var movers = roots.Select(t => t.S("id")).ToHashSet();
        var original = scene.Objects("entities").ToList();
        var order = original.Where(t => !movers.Contains(t.S("id"))).ToList();
        int index;
        if (placement.Slot == TreeSlot.Inside)
        {
            index = order.FindLastIndex(o => o.S("parent") == parent);
            if (index < 0 && parent != "") index = order.FindIndex(t => t.S("id") == parent);
            index++;
        }
        else
        {
            index = order.FindIndex(t => t.S("id") == placement.Target);
            if (index < 0) throw new InvalidDataException("O destino não está mais disponível.");
            if (placement.Slot == TreeSlot.After) index++;
        }
        var rank = hierarchy.Select((h, i) => (h.obj, i)).ToDictionary(x => x.obj.S("id"), x => x.i);
        order.InsertRange(index, roots.OrderBy(t => rank.GetValueOrDefault(t.S("id"), int.MaxValue)));
        if (roots.All(t => t.S("parent") == parent) && original.Where(o => o.S("parent") == parent)
            .SequenceEqual(order.Where(o => o.S("parent") == parent))) return null;
        return order;
    }

    void WriteTreeOrder(List<JsonObject> order)
    {
        var array = scene.A("entities");
        array.Clear();
        foreach (var e in order) array.Add(e);
    }

    static (Vector3 position, Vector3 rotation, Vector3 scale) DecomposeHierarchyTransform(Matrix4x4 local)
    {
        if (!Matrix4x4.Decompose(local, out var scale, out var q, out var position))
            throw new InvalidDataException("A transformação contém cisalhamento. Uniformize a escala do pai.");
        var angles = ParentAngles(q);
        CheckParentTransform(local, position, angles, scale);
        return (position, angles, scale);
    }

    static Vector3 ParentAngles(Quaternion rotation)
    {
        var matrix = Matrix4x4.CreateFromQuaternion(rotation);
        if (MathF.Abs(matrix.M32) < .999f) return Euler(matrix);

        // Perto de ±90° o seno do ângulo arredonda para 1. Recupere também
        // o cosseno antes de arredondar para evitar rejeitar poses válidas.
        double x = rotation.X, y = rotation.Y, z = rotation.Z, w = rotation.W;
        double xx = x * x, yy = y * y, zz = z * z, ww = w * w;
        double m31 = 2 * (x * z + y * w), m33 = ww - xx - yy + zz;
        double cosine = Math.Sqrt(m31 * m31 + m33 * m33);
        double pitch = Math.Atan2(2 * (x * w - y * z), cosine);
        double yaw = cosine < 1e-6 ? Math.Atan2(-matrix.M13, matrix.M11) : Math.Atan2(m31, m33);
        double roll = cosine < 1e-6 ? 0 : Math.Atan2(2 * (x * y + z * w), ww - xx + yy - zz);
        return new Vector3((float)pitch, (float)yaw, (float)roll) * (180 / MathF.PI);
    }

    static void CheckParentTransform(Matrix4x4 actual, Vector3 p, Vector3 r, Vector3 scale)
    {
        static bool Valid(Vector3 value) => MathF.Abs(value.X) <= 1e6f && MathF.Abs(value.Y) <= 1e6f && MathF.Abs(value.Z) <= 1e6f;
        if (!Valid(p) || !Valid(r) || !Valid(scale)) throw new InvalidDataException("Ajuste a escala e a posição do novo pai.");
        var rad = r * (MathF.PI / 180);
        var rebuilt = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromYawPitchRoll(rad.Y, rad.X, rad.Z) * Matrix4x4.CreateTranslation(p);
        for (int i = 0; i < 3; ++i)
            for (int j = 0; j < 3; ++j)
                if (MathF.Abs(actual[i, j] - rebuilt[i, j]) > .0001f * MathF.Max(1, Math.Abs(actual[i, j])))
                    throw new InvalidDataException("Essa combinação de rotação e escala deformaria o objeto. Use uma escala uniforme no pai.");
    }
}
