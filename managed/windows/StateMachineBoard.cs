// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// As posições do grafo vivem no documento, em unidades independentes do zoom.
// O enquadramento e o fio temporário pertencem apenas à janela.
internal sealed partial class StateMachineBoard : Control
{
    const float BoxWidth = 177, BoxHeight = 66;
    const string Entry = StateMachineModel.Entry, Any = StateMachineModel.Any;
    readonly StateMachineEditor owner;
    StateMachineModel Model => owner.Model;
    MachineGraph Graph => Model.Graph;
    static readonly Color InkColor = Hex("#ededed"), Quiet = Hex("#bdbdbd"),
        AccentColor = Hex("#78bdf5"), Green = Hex("#75c599"), Amber = Hex("#efa951");
    float zoom = 1;
    PointF origin, panOrigin, nodeOrigin;
    Point pressed, mouse;
    string dragId = "", linkStart = "";
    PointF? ghost;
    bool panning, moving, linkGesture;
    public string Linking => linkStart;
    public bool Dragging => panning || moving || linkStart != "";
    static readonly PointF EntryPoint = new(-242, 0), AnyPoint = new(-242, 118);
    readonly record struct Line(string Id, PointF A, PointF B, PointF C, PointF D, int Rank)
    {
        public PointF At(float t)
        {
            float a = 1 - t;
            return new(a * a * a * A.X + 3 * a * a * t * B.X + 3 * a * t * t * C.X + t * t * t * D.X,
                a * a * a * A.Y + 3 * a * a * t * B.Y + 3 * a * t * t * C.Y + t * t * t * D.Y);
        }
    }
    public StateMachineBoard(StateMachineEditor owner)
    {
        this.owner = owner;
        BackColor = Hex("#242424");
        AccessibleName = "Grafo de estados e transições";
        TabStop = DoubleBuffered = ResizeRedraw = true;
        SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true);
    }
    PointF World(PointF p) => new((p.X - origin.X) / zoom, (p.Y - origin.Y) / zoom);
    PointF Screen(PointF p) => new(origin.X + p.X * zoom, origin.Y + p.Y * zoom);
    PointF Position(string id)
    {
        if (id == dragId && ghost is { } draft) return draft;
        return id == Entry ? EntryPoint : id == Any ? AnyPoint : Graph.State(id)?.Point ?? PointF.Empty;
    }
    RectangleF BoundsOf(string id)
    {
        var p = Screen(Position(id));
        return new RectangleF(p.X, p.Y, BoxWidth * zoom, BoxHeight * zoom);
    }
    static PointF Center(RectangleF rect) => new(rect.Left + rect.Width * .5f, rect.Top + rect.Height * .5f);
    public void Fit()
    {
        var points = Graph.States.Select(s => s.Point).Append(EntryPoint).Append(AnyPoint).ToArray();
        float x = points.Min(p => p.X), y = points.Min(p => p.Y);
        float w = points.Max(p => p.X) - x + BoxWidth, h = points.Max(p => p.Y) - y + BoxHeight;
        zoom = Math.Clamp(Math.Min((Width - 66) / w, (Height - 66) / h), .14f, 1.18f);
        origin = new((Width - w * zoom) * .5f - x * zoom, (Height - h * zoom) * .5f - y * zoom);
        Invalidate();
    }
    public void Reveal(string id)
    {
        if (id == "") return;
        var box = BoundsOf(id);
        if (box.Left < 22 || box.Right > Width - 22 || box.Top < 22 || box.Bottom > Height - 22)
        {
            var center = Center(box);
            origin = new(origin.X + Width * .5f - center.X, origin.Y + Height * .5f - center.Y);
        }
        Invalidate();
    }
    public void StartWire(string from)
    {
        if (from == "") return;
        CancelGesture();
        linkStart = from;
        mouse = PointToClient(Cursor.Position);
        Cursor = Cursors.Cross;
        Focus();
        owner.WireChanged();
        Invalidate();
    }
    public void CancelGesture()
    {
        bool changed = linkStart != "";
        linkStart = dragId = "";
        ghost = null;
        panning = moving = linkGesture = false;
        if (Capture) Capture = false;
        Cursor = Cursors.Default;
        if (changed) owner.WireChanged();
        Invalidate();
    }
    static PointF Offset(PointF a, PointF dir, float distance) => new(a.X + dir.X * distance, a.Y + dir.Y * distance);
    static PointF Direction(PointF a, PointF b)
    {
        float x = b.X - a.X, y = b.Y - a.Y, length = MathF.Sqrt(x * x + y * y);
        return length < .01f ? new PointF(1, 0) : new PointF(x / length, y / length);
    }
    static float Border(RectangleF box, PointF dir) =>
        Math.Min(box.Width / (2 * Math.Max(.001f, Math.Abs(dir.X))), box.Height / (2 * Math.Max(.001f, Math.Abs(dir.Y))));
    Line Arc(string id, string from, string to, int priority, float bend)
    {
        var src = BoundsOf(from);
        var dest = BoundsOf(to);
        var a = Center(src);
        var b = Center(dest);
        var dir = Direction(a, b);
        var side = new PointF(-dir.Y, dir.X);
        var p = Offset(a, dir, Border(src, dir));
        var q = Offset(b, dir, -Border(dest, dir));
        var c1 = new PointF((p.X * 2 + q.X) / 3, (p.Y * 2 + q.Y) / 3);
        var c2 = new PointF((p.X + q.X * 2) / 3, (p.Y + q.Y * 2) / 3);
        return new(id, p, Offset(c1, side, bend * zoom), Offset(c2, side, bend * zoom), q, priority);
    }
    IEnumerable<Line> Edges()
    {
        if (Graph.Initial != "") yield return Arc("", Entry, Graph.Initial, 0, 0);
        var routes = Graph.Transitions.Select(t => (t.From, t.To)).ToHashSet();
        Dictionary<(string, string), int> lanes = [];
        for (int i = 0; i < Graph.Transitions.Length; ++i)
        {
            var t = Graph.Transitions[i];
            var key = (t.From, t.To);
            int slot = lanes.GetValueOrDefault(key);
            lanes[key] = slot + 1;
            float bend = (routes.Contains((t.To, t.From)) ? 20 : 0) + slot * 32;
            var a = Center(BoundsOf(t.From));
            var b = Center(BoundsOf(t.To));
            if (Math.Abs(a.Y - b.Y) < BoxHeight * zoom && Math.Abs(a.X - b.X) > BoxWidth * 2 * zoom)
                bend += 92;
            else if (Math.Abs(a.X - b.X) < BoxWidth * zoom && Math.Abs(a.Y - b.Y) > BoxHeight * 3 * zoom)
                bend += 160;
            yield return Arc(t.Id, t.From, t.To, i + 1, bend);
        }
    }
    bool IsSelected(string id) => Model.Route == "" && Model.Node == id;
    void DrawEdge(Graphics g, Line arc)
    {
        bool entry = arc.Id == "", selected = !entry && Model.Route == arc.Id;
        bool current = !entry && owner.Player.LastTransition?.Id == arc.Id &&
            (owner.Player.Blending || owner.Player.Elapsed < .2);
        var tint = selected ? AccentColor : current ? Green : entry ? Green : Hex("#a7a7a7");
        using var pen = new Pen(tint, selected || current ? 2.7f : 1.5f);
        g.DrawBezier(pen, arc.A, arc.B, arc.C, arc.D);
        float t = entry ? .53f : .72f;
        var at = arc.At(t);
        var dir = Direction(arc.At(t - .06f), arc.At(t + .06f));
        var side = new PointF(-dir.Y, dir.X);
        float r = Math.Clamp(zoom * 6, 3, 9);
        var tail = Offset(at, dir, -r);
        using var arrow = new SolidBrush(tint);
        g.FillPolygon(arrow, new PointF[] { Offset(at, dir, r), Offset(tail, side, r * .72f), Offset(tail, side, -r * .72f) });
        if (!entry && zoom > .65f)
        {
            var mid = arc.At(.34f);
            int size = arc.Rank > 99 ? 24 : 18;
            var badge = new Rectangle((int)mid.X - size / 2, (int)mid.Y - 9, size, 18);
            Round(g, selected ? Hex("#27547b") : Hex("#383838"), badge, 8);
            PaintText(g, arc.Rank.ToString(), badge, 10.5f, selected ? InkColor : Quiet, true,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
    void DrawNode(Graphics g, string id, MachineState? node)
    {
        var box = BoundsOf(id);
        if (!box.IntersectsWith(ClientRectangle)) return;
        bool current = node != null && owner.Player.Active?.Id == id;
        bool initial = Graph.Initial == id;
        bool selected = IsSelected(id) || linkStart == id;
        var fill = id == Entry ? Hex("#37684b") : id == Any ? Hex("#28676a") : initial ? Hex("#955c2f") : Hex("#505050");
        if (selected) fill = id == Entry ? fill : Hex("#2c5d87");
        Round(g, Hex("#111111"), new RectangleF(box.X + 2, box.Y + 3, box.Width, box.Height), 4);
        if (current || selected)
        {
            var outline = box;
            outline.Inflate(2, 2);
            Round(g, selected ? AccentColor : Green, outline, 5);
        }
        Round(g, fill, box, 4);
        var rect = Rectangle.Round(box);
        var mark = id == Entry ? Green : id == Any ? Hex("#7fd9d2") : initial ? Amber : Hex("#bababa");
        using var brush = new SolidBrush(mark);
        g.FillRectangle(brush, box.X + 3, box.Y + 3, 3, box.Height - 6);
        if (zoom > .42f)
        {
            string title = node?.Name ?? (id == Entry ? "Entrada" : "Qualquer estado");
            var text = new Rectangle(rect.X + 9, rect.Top + 2, Math.Max(5, rect.Width - 18), Math.Max(10, rect.Height / 2));
            PaintText(g, title, text, Math.Clamp(13 * zoom, 9, 16), InkColor, true);
            if (zoom > .62f)
            {
                string subtitle = node == null ? id == Entry ? "Estado inicial" : "Transições globais" :
                    $"{node.Clip.N("duration"):0.##} s   ·   {node.Clip.A("keys").Count} chaves" + (node.Clip.B("loop") ? "   ↻" : "");
                text.Y += rect.Height / 2 - 4;
                PaintText(g, subtitle, text, Math.Clamp(11.5f * zoom, 9, 14), Hex("#dbdbdb"));
            }
        }
        if (current)
        {
            float length = Math.Max(0, box.Width - 18);
            using var track = new SolidBrush(Hex("#1f2927"));
            using var progress = new SolidBrush(Green);
            g.FillRectangle(track, box.X + 10, box.Bottom - 6, length, 3);
            g.FillRectangle(progress, box.X + 10, box.Bottom - 6, length * (float)owner.Player.Progress, 3);
        }
        float cy = box.Top + box.Height / 2;
        if (zoom > .35f)
        {
            using var port = new SolidBrush(InkColor);
            g.FillEllipse(port, box.Right - 5, cy - 5, 10, 10);
            using var center = new SolidBrush(fill);
            g.FillEllipse(center, box.Right - 2.4f, cy - 2.4f, 4.8f, 4.8f);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using var cell = new Pen(Hex("#2b2b2b"));
        using var thick = new Pen(Hex("#313131"));
        float gap = 24 * zoom;
        if (gap < 9) gap *= 4;
        for (int depth = 0; depth < 2; ++depth)
        {
            float spacing = gap * (depth == 0 ? 1 : 4);
            var line = depth == 0 ? cell : thick;
            for (float x = origin.X % spacing; x < Width; x += spacing) g.DrawLine(line, x, 0, x, Height);
            for (float y = origin.Y % spacing; y < Height; y += spacing) g.DrawLine(line, 0, y, Width, y);
        }
        if (Graph.States.Length == 0)
        {
            var center = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter;
            PaintText(g, "Crie o primeiro estado", new Rectangle(10, Height / 2 - 30, Width - 20, 32), 16, InkColor, true, center);
            PaintText(g, "Use + Estado ou dê dois cliques na grade.", new Rectangle(10, Height / 2 + 1, Width - 20, 26), 12.5f, Quiet, false, center);
            return;
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (var line in Edges()) DrawEdge(g, line);
        DrawNode(g, Entry, null);
        DrawNode(g, Any, null);
        foreach (var node in Graph.States) DrawNode(g, node.Id, node);
        if (linkStart != "")
        {
            var box = BoundsOf(linkStart);
            using var pen = new Pen(AccentColor, 2) { DashStyle = DashStyle.Dash };
            g.DrawLine(pen, new PointF(box.Right, box.Top + box.Height / 2), mouse);
        }
        PaintText(g, $"{zoom * 100:0}%", new Rectangle(Width - 76, Height - 27, 64, 20), 11.5f, Quiet, false,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }
    string FindNode(Point point)
    {
        if (Graph.States.Length == 0) return "";
        foreach (var id in Graph.States.Select(n => n.Id).Reverse().Append(Any).Append(Entry))
        {
            var box = BoundsOf(id);
            box.Inflate(6, 3);
            if (box.Contains(point)) return id;
        }
        return "";
    }
    bool OnPort(string id, Point point)
    {
        var box = BoundsOf(id);
        return Math.Abs(point.X - box.Right) < 9 && Math.Abs(point.Y - box.Top - box.Height / 2) < 10;
    }
    string FindEdge(Point point)
    {
        using var pen = new Pen(Color.White, 12);
        foreach (var edge in Edges().Reverse())
        {
            if (edge.Id == "") continue;
            using var path = new GraphicsPath();
            path.AddBezier(edge.A, edge.B, edge.C, edge.D);
            if (path.IsOutlineVisible(point, pen)) return edge.Id;
        }
        return "";
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (moving || panning) return;
        var focus = World(e.Location);
        zoom = Math.Clamp(zoom * MathF.Pow(1.18f, e.Delta / 120f), .14f, 2.4f);
        var at = Screen(focus);
        origin = new(origin.X + e.X - at.X, origin.Y + e.Y - at.Y);
        Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        pressed = mouse = e.Location;
        if (e.Button == MouseButtons.Middle)
        {
            panning = true; panOrigin = origin; Capture = true;
            Cursor = Cursors.SizeAll; return;
        }
        var id = FindNode(e.Location);
        if (linkStart != "")
        {
            string from = linkStart;
            CancelGesture();
            if (e.Button == MouseButtons.Left && Graph.State(id) != null) owner.Link(from, id);
            return;
        }
        string edge = id == "" ? FindEdge(e.Location) : "";
        if (e.Button == MouseButtons.Right)
        {
            if (edge != "") owner.SelectEdge(edge);
            else if (id != Entry) owner.SelectNode(id);
            owner.ShowBoardMenu(e.Location, World(e.Location), id, edge);
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (edge != "") { owner.SelectEdge(edge); return; }
        if (id == "")
        {
            owner.SelectNode("");
            if (e.Clicks > 1) owner.AddState(World(e.Location));
            return;
        }
        if (id != Entry) owner.SelectNode(id);
        if (OnPort(id, e.Location) || ModifierKeys.HasFlag(Keys.Control))
        {
            StartWire(id);
            linkGesture = true;
            Capture = true;
            return;
        }
        if (id == Entry) { owner.SelectNode(Graph.Initial); return; }
        if (id == Any) return;
        if (e.Clicks > 1) { owner.EditKeys(); return; }
        dragId = id;
        nodeOrigin = Position(id);
        moving = true;
        Capture = true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        mouse = e.Location;
        int dx = e.X - pressed.X, dy = e.Y - pressed.Y;
        if (panning) origin = new(panOrigin.X + dx, panOrigin.Y + dy);
        else if (moving)
        {
            if (Math.Abs(dx) + Math.Abs(dy) < 3 && ghost == null) return;
            float Align(float n) => ModifierKeys.HasFlag(Keys.Shift) ? n : MathF.Round(n / 8) * 8;
            ghost = new PointF(Align(nodeOrigin.X + dx / zoom), Align(nodeOrigin.Y + dy / zoom));
        }
        else if (linkStart == "")
        {
            var id = FindNode(mouse);
            Cursor = id != "" && OnPort(id, mouse) ? Cursors.Cross : id != "" ? Cursors.Hand : Cursors.Default;
            return;
        }
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (panning) { panning = false; Capture = false; Cursor = Cursors.Default; return; }
        if (linkGesture)
        {
            string from = linkStart, to = FindNode(e.Location);
            bool click = Math.Abs(e.X - pressed.X) + Math.Abs(e.Y - pressed.Y) < 4;
            CancelGesture();
            if (click) StartWire(from);
            else if (Graph.State(to) != null) owner.Link(from, to);
            return;
        }
        if (!moving) return;
        var draft = ghost;
        string id = dragId;
        CancelGesture();
        if (draft != null) owner.MoveNode(id, draft.Value);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture && (moving || linkGesture || panning)) CancelGesture();
        base.OnMouseCaptureChanged(e);
    }
}
