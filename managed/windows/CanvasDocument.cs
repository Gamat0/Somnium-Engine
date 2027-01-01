// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed class CanvasItem(string id, string name, JsonObject data, bool active, bool locked, bool added)
{
    public string Id { get; } = id;
    public string Name { get; set; } = name;
    public JsonObject Data { get; } = data;
    public bool Active { get; } = active;
    public bool Locked { get; } = locked;
    public bool Added { get; } = added;
    public CanvasItem Copy() => new(Id, Name, Data.DeepClone().AsObject(), Active, Locked, Added);
}

// As propriedades de posição e tamanho são percentuais no .somnium. A edição
// opera em pixels do projeto, sem depender do zoom ou do tamanho da janela.
internal sealed class CanvasDocument
{
    public Size Resolution { get; }
    public List<CanvasItem> Items { get; private set; } = [];
    public HashSet<string> Selection { get; private set; } = [];
    public CanvasItem? Active => Items.FirstOrDefault(item => item.Id == Current);
    public string Current { get; private set; } = "";
    public bool CanUndo => past.Count > 0;
    public bool CanRedo => future.Count > 0;
    public bool Changed => revision != 0;
    public bool CanAdd => entityCount + Items.Count(item => item.Added) < 8192;
    public bool InGesture => initial != null;
    public bool Snap { get; set; }
    public int Step { get; set; } = 8;
    public bool Guides { get; set; } = true;
    public float? GuideX { get; private set; }
    public float? GuideY { get; private set; }
    public IEnumerable<CanvasItem> Editable => Items.Where(item => Selection.Contains(item.Id) && !item.Locked);

    readonly JsonObject catalog;
    readonly string defaultImage;
    readonly int entityCount;
    int serial, revision;
    string? group;
    sealed record Snapshot(int Revision, List<CanvasItem> Items, HashSet<string> Selection, string Current);
    readonly List<Snapshot> past = [], future = [];
    Snapshot? initial;
    readonly Dictionary<CanvasItem, RectangleF> origins = [];
    Point handle;
    RectangleF startingArea;
    bool dragged;

    public CanvasDocument(JsonObject project, JsonObject scene, JsonObject catalog, string selected)
    {
        this.catalog = catalog;
        defaultImage = project.Objects("assets").FirstOrDefault(asset => asset.S("kind") == "image").S("id");
        Resolution = new(Math.Clamp((int)project.N("width", 1280), 160, 7680),
            Math.Clamp((int)project.N("height", 720), 90, 4320));
        var map = scene.Objects("entities").ToDictionary(entity => entity.S("id"));
        entityCount = map.Count;
        foreach (var entity in scene.Objects("entities"))
        {
            if (entity["ui"] is not JsonObject ui) continue;
            bool visible = entity.B("active", true);
            var current = entity;
            for (int depth = 0; visible && depth < 64 && map.TryGetValue(current.S("parent"), out var parent); depth++)
            {
                current = parent;
                visible = parent.B("active", true);
            }
            Items.Add(new(entity.S("id"), entity.S("name"), ui.DeepClone().AsObject(), visible, entity.B("locked"), false));
        }
        Select(Items.FirstOrDefault(item => item.Id == selected)?.Id ?? Items.LastOrDefault()?.Id ?? "");
    }

    public void Select(string id, bool toggle = false)
    {
        group = null;
        if (!toggle) Selection.Clear();
        if (id != "" && !Selection.Add(id)) Selection.Remove(id);
        Current = Selection.Contains(id) ? id : Selection.LastOrDefault() ?? "";
    }

    public void SelectAll()
    {
        group = null;
        Selection = Items.Select(item => item.Id).ToHashSet();
        Current = Items.LastOrDefault()?.Id ?? "";
    }

    public void EndInput() => group = null;

    Snapshot Capture() => new(revision, Items.Select(item => item.Copy()).ToList(), new(Selection), Current);
    void Restore(Snapshot state)
    {
        Items = state.Items;
        Selection = state.Selection;
        Current = state.Current;
        revision = state.Revision;
        group = null;
    }

    void Record(Snapshot state)
    {
        past.Add(state);
        int limit = Math.Clamp(16000 / Math.Max(1, Items.Count), 2, 32);
        while (past.Count > limit) past.RemoveAt(0);
        future.Clear();
        revision = ++serial;
        group = null;
    }

    public void History(bool redo)
    {
        if (InGesture) { Finish(true); return; }
        var from = redo ? future : past;
        var to = redo ? past : future;
        if (from.Count == 0) return;
        to.Add(Capture());
        Restore(from[^1]);
        from.RemoveAt(from.Count - 1);
    }

    public void Rename(string name)
    {
        if (Active is not { Locked: false } item || name == item.Name || string.IsNullOrWhiteSpace(name)) return;
        if (group != "name") Record(Capture());
        group = "name";
        item.Name = name;
    }

    public void Field(string key, JsonNode value, bool merge = false)
    {
        if (Active is not { Locked: false } item || JsonNode.DeepEquals(item.Data[key], value)) return;
        if (!merge || group != key) Record(Capture());
        group = merge ? key : null;
        item.Data[key] = value;
    }

    public void Create(string type)
    {
        if (!CanAdd) return;
        Record(Capture());
        string title = type switch { "button" => "Botão", "bar" => "Barra", "image" => "Imagem", _ => "Texto" };
        var data = catalog["defaults"]!["ui"]!.DeepClone().AsObject();
        data["x"] = 50;
        data["y"] = 50;
        data["type"] = type;
        data["width"] = type == "button" ? 18 : 24;
        data["height"] = type switch { "image" => 24, "button" => 9, "bar" => 5, _ => 8 };
        data["text"] = type switch { "button" => "Jogar", "bar" => "75", "image" => "", _ => "Texto" };
        data["asset"] = type == "image" ? defaultImage : "";
        data["opacity"] = type == "label" ? 0 : type == "image" && defaultImage != "" ? 0 : .9;
        if (type == "button") data["background"] = "#3366b0";
        if (type == "bar") data["color"] = "#4fd7a7";
        var item = new CanvasItem(Id(), title, data, true, false, true);
        Items.Add(item);
        Select(item.Id);
    }

    public void SetType(string type)
    {
        if (Active is not { Locked: false } item || item.Data.S("type") == type) return;
        Record(Capture());
        var data = item.Data;
        data["type"] = type;
        if (type == "image" && data.S("asset") == "") data["asset"] = defaultImage;
        if (type == "bar" && !data.S("text").Contains('{') &&
            !double.TryParse(data.S("text"), NumberStyles.Float, CultureInfo.InvariantCulture, out _)) data["text"] = "75";
        if (type == "button" && data.S("text") == "") data["text"] = "Jogar";
        if (type == "label" && data.S("text") == "") data["text"] = "Texto";
    }

    public void Duplicate()
    {
        if (Active is not { } source || !CanAdd) return;
        Record(Capture());
        var copy = new CanvasItem(Id(), (source.Name.Length > 245 ? source.Name[..245] : source.Name) + " (cópia)",
            source.Data.DeepClone().AsObject(), true, false, true);
        var area = Bounds(copy);
        area.Offset(Step * 2, Step * 2);
        SetBounds(copy, area);
        Items.Add(copy);
        Select(copy.Id);
    }

    public void Remove()
    {
        if (!Editable.Any()) return;
        Record(Capture());
        Items.RemoveAll(item => Selection.Contains(item.Id) && !item.Locked);
        Select(Items.LastOrDefault()?.Id ?? "");
    }

    public void Order(int direction, bool end)
    {
        if (Active is not { Locked: false } item) return;
        int old = Items.IndexOf(item);
        int next = Math.Clamp(old + direction * (end ? Items.Count : 1), 0, Items.Count - 1);
        if (old == next) return;
        Record(Capture());
        Items.RemoveAt(old);
        Items.Insert(next, item);
    }

    public RectangleF Bounds(CanvasItem item)
    {
        var ui = item.Data;
        float w = Math.Max(0, (float)ui.N("width") * Resolution.Width / 100);
        float h = Math.Max(0, (float)ui.N("height") * Resolution.Height / 100);
        return new((float)ui.N("x") * Resolution.Width / 100 - w / 2,
            (float)ui.N("y") * Resolution.Height / 100 - h / 2, w, h);
    }

    public CanvasItem? Hit(PointF point) =>
        Items.LastOrDefault(item => item.Active && !item.Locked && Bounds(item).Contains(point));

    void SetBounds(CanvasItem item, RectangleF area)
    {
        static double Percent(float pixels, int total) => Math.Round(pixels * 100.0 / total, 6);
        item.Data["x"] = Math.Clamp(Percent(area.X + area.Width / 2, Resolution.Width), -1e6, 1e6);
        item.Data["y"] = Math.Clamp(Percent(area.Y + area.Height / 2, Resolution.Height), -1e6, 1e6);
        item.Data["width"] = Percent(area.Width, Resolution.Width);
        item.Data["height"] = Percent(area.Height, Resolution.Height);
    }

    public static RectangleF Group(IEnumerable<RectangleF> rectangles) => rectangles.Aggregate(RectangleF.Union);

    public void Nudge(float x, float y)
    {
        if (!Editable.Any() || x == 0 && y == 0) return;
        Record(Capture());
        foreach (var item in Editable)
        {
            var box = Bounds(item);
            box.Offset(x, y);
            SetBounds(item, box);
        }
    }

    public void Align(bool vertical, int side)
    {
        var items = Editable.ToArray();
        if (items.Length == 0) return;
        var area = items.Length == 1 ? new RectangleF(Point.Empty, Resolution) : Group(items.Select(Bounds));
        Record(Capture());
        foreach (var item in items)
        {
            var box = Bounds(item);
            if (vertical) box.Y = area.Top + (area.Height - box.Height) * (side + 1) / 2;
            else box.X = area.Left + (area.Width - box.Width) * (side + 1) / 2;
            SetBounds(item, box);
        }
    }

    public void Distribute(bool vertical)
    {
        float Center(RectangleF area) => vertical ? area.Y + area.Height / 2 : area.X + area.Width / 2;
        var items = Editable.OrderBy(item => Center(Bounds(item))).ToArray();
        if (items.Length < 3) return;
        float start = Center(Bounds(items[0]));
        float step = (Center(Bounds(items[^1])) - start) / (items.Length - 1);
        Record(Capture());
        for (int i = 1; i < items.Length - 1; i++)
        {
            var box = Bounds(items[i]);
            if (vertical) box.Y = start + step * i - box.Height / 2;
            else box.X = start + step * i - box.Width / 2;
            SetBounds(items[i], box);
        }
    }

    public void Begin(Point grip)
    {
        if (InGesture || !Editable.Any()) return;
        initial = Capture();
        origins.Clear();
        foreach (var item in Editable) origins[item] = Bounds(item);
        handle = grip;
        startingArea = Group(origins.Values);
        dragged = false;
    }

    float Adjust(bool vertical, float start, float end, int edge, float tolerance, out float? guide)
    {
        guide = null;
        var value = edge > 0 ? end : start;
        if (Snap) return MathF.Round(value / Step) * Step - value;
        if (!Guides) return 0;
        float best = tolerance, delta = 0;
        float? found = null;
        void Candidate(float coordinate)
        {
            void Try(float feature)
            {
                float distance = Math.Abs(coordinate - feature);
                if (distance > best) return;
                best = distance;
                delta = coordinate - feature;
                found = coordinate;
            }
            Try(value);
            if (edge == 0) { Try((start + end) * .5f); Try(end); }
        }
        void Targets(float a, float b) { Candidate(a); Candidate((a + b) * .5f); Candidate(b); }
        Targets(0, vertical ? Resolution.Height : Resolution.Width);
        foreach (var item in Items)
        {
            if (!item.Active || Selection.Contains(item.Id)) continue;
            var box = Bounds(item);
            if (vertical) Targets(box.Top, box.Bottom);
            else Targets(box.Left, box.Right);
        }
        guide = found;
        return delta;
    }

    public void Drag(float dx, float dy, float tolerance, bool bypass, bool preserveAspect)
    {
        if (!InGesture) return;
        var area = startingArea;
        float l = area.Left, r = area.Right, t = area.Top, b = area.Bottom;
        if (handle == Point.Empty) { l += dx; r += dx; t += dy; b += dy; }
        else
        {
            if (handle.X == -1) l += dx;
            if (handle.X == 1) r += dx;
            if (handle.Y == -1) t += dy;
            if (handle.Y == 1) b += dy;
        }
        float? gx = null, gy = null;
        if (!bypass)
        {
            float x = Adjust(false, l, r, handle.X, tolerance, out gx);
            float y = Adjust(true, t, b, handle.Y, tolerance, out gy);
            if (handle == Point.Empty) { l += x; r += x; t += y; b += y; }
            else
            {
                if (handle.X == -1) l += x;
                if (handle.X == 1) r += x;
                if (handle.Y == -1) t += y;
                if (handle.Y == 1) b += y;
                if (handle.X == 0) gx = null;
                if (handle.Y == 0) gy = null;
            }
        }
        if (handle.X < 0) l = Math.Min(l, r - 1); else r = Math.Max(l + 1, r);
        if (handle.Y < 0) t = Math.Min(t, b - 1); else b = Math.Max(t + 1, b);
        if (preserveAspect && handle.X != 0 && handle.Y != 0 && area.Width > 0 && area.Height > 0)
        {
            float ratio = Math.Max((r - l) / area.Width, (b - t) / area.Height);
            if (handle.X == 1) r = l + ratio * area.Width; else l = r - ratio * area.Width;
            if (handle.Y == 1) b = t + ratio * area.Height; else t = b - ratio * area.Height;
            gx = gy = null;
        }
        GuideX = gx;
        GuideY = gy;
        float sx = (r - l) / Math.Max(1, area.Width), sy = (b - t) / Math.Max(1, area.Height);
        foreach (var (item, box) in origins)
        {
            var next = new RectangleF(l + (box.Left - area.Left) * sx, t + (box.Top - area.Top) * sy,
                Math.Max(1, box.Width * sx), Math.Max(1, box.Height * sy));
            SetBounds(item, next);
        }
        dragged = true;
    }

    public void Finish(bool cancel = false)
    {
        if (initial == null) return;
        if (cancel) Restore(initial);
        else if (dragged) Record(initial);
        initial = null;
        origins.Clear();
        GuideX = GuideY = null;
    }

    public void Commit(JsonObject scene)
    {
        // O HUD é desenhado na ordem das entidades. Preserve os lugares dos
        // objetos sem interface e os outros componentes das entidades editadas.
        var list = scene.A("entities");
        var original = list.OfType<JsonObject>().ToList();
        var entities = original.ToDictionary(item => item.S("id"));
        var retained = Items.Select(item => item.Id).ToHashSet();
        var slots = new List<int>();
        for (int i = 0; i < original.Count; i++)
        {
            var entity = original[i];
            if (entity["ui"] == null) continue;
            if (retained.Contains(entity.S("id"))) slots.Add(i);
            else entity.Remove("ui");
        }
        foreach (var added in Items.Where(item => item.Added))
        {
            var created = catalog["entity"]!.DeepClone().AsObject();
            created["id"] = added.Id;
            entities.Add(added.Id, created);
            slots.Add(original.Count);
            original.Add(created);
        }
        for (int i = 0; i < Items.Count; i++)
        {
            var item = Items[i];
            var entity = entities[item.Id];
            entity["name"] = item.Name;
            entity["ui"] = item.Data.DeepClone();
            original[slots[i]] = entity;
        }
        list.Clear();
        foreach (var entity in original) list.Add(entity);
    }
}
