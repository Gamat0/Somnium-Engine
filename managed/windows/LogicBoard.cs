// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class LogicBoard : Control
{
    const float NodeWidth = 196, NodeHeight = 88;
    readonly LogicEditor owner;
    LogicModel Model => owner.Model;
    LogicGraph Graph => Model.Graph;
    static readonly Color White = Hex("#f0f0f0"), Quiet = Hex("#c8c8c8"), Green = Hex("#80d5a4"),
        Alert = Hex("#ff9d84"), AccentColor = Hex("#77bdff");
    PointF origin, panStart, nodeStart;
    Point pressed, mouse;
    PointF? ghost;
    float zoom = 1;
    bool panning, dragPort;
    string moving = "";
    readonly record struct Port(string Id, bool Negative);
    Port? connecting;
    public bool Dragging => panning || moving != "" || connecting != null;
    public bool Wiring => connecting != null;
    public LogicBoard(LogicEditor owner)
    {
        this.owner = owner;
        AccessibleName = "Blocos da programação visual";
        BackColor = Hex("#242424");
        TabStop = DoubleBuffered = ResizeRedraw = true;
        SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, true);
    }
    PointF World(PointF p) => new((p.X - origin.X) / zoom, (p.Y - origin.Y) / zoom);
    PointF Canvas(PointF p) => new(p.X * zoom + origin.X, p.Y * zoom + origin.Y);
    RectangleF Box(LogicBlock n)
    {
        var p = Canvas(moving == n.Id && ghost != null ? ghost.Value : n.Point);
        return new(p.X, p.Y, NodeWidth * zoom, NodeHeight * zoom);
    }
    static PointF Input(RectangleF box) => new(box.X, box.Top + box.Height * .55f);
    static PointF Output(RectangleF box, bool branch, bool negative) =>
        new(box.Right, box.Top + box.Height * (branch ? negative ? .81f : .435f : .55f));
    static Color Tint(string kind) => kind switch
    {
        "event" => Hex("#f1ba65"),
        "branch" => Hex("#67ced4"),
        "variable" => Hex("#9bd694"),
        "wait" => Hex("#bca2ed"),
        _ => Hex("#83baf1")
    };
    static Color Header(string kind) => kind switch
    {
        "event" => Hex("#714b25"),
        "branch" => Hex("#216168"),
        "variable" => Hex("#355b39"),
        "wait" => Hex("#57466e"),
        _ => Hex("#34536f")
    };
    public void Fit()
    {
        if (Graph.Nodes.Length == 0)
        {
            zoom = 1; origin = new(32, Height * .5f - NodeHeight * .5f);
        }
        else
        {
            var left = (float)Graph.Nodes.Min(n => n.X);
            var top = (float)Graph.Nodes.Min(n => n.Y);
            float w = (float)Graph.Nodes.Max(n => n.X) - left + NodeWidth;
            float h = (float)Graph.Nodes.Max(n => n.Y) - top + NodeHeight;
            zoom = Math.Clamp(Math.Min((Width - 48) / w, (Height - 48) / h), .18f, 1.15f);
            origin = new((Width - w * zoom) * .5f - left * zoom, (Height - h * zoom) * .5f - top * zoom);
        }
        Invalidate();
    }
    public void Reveal(string id)
    {
        if (Graph.Find(id) is not { } n) return;
        var box = Box(n);
        if (box.Left < 15 || box.Top < 15 || box.Right > Width - 15 || box.Bottom > Height - 15)
            origin = new(origin.X + Width * .5f - box.Left - box.Width * .5f, origin.Y + Height * .5f - box.Top - box.Height * .5f);
        Invalidate();
    }
    public void BeginLink(string source, bool negative)
    {
        if (Graph.Find(source) is not { } n || negative && !n.Decision) return;
        CancelDrag();
        connecting = new Port(source, negative);
        Cursor = Cursors.Cross;
        mouse = PointToClient(Cursor.Position);
        owner.Status();
        Focus(); Invalidate();
    }
    public void CancelDrag()
    {
        bool wire = Wiring;
        panning = dragPort = false;
        connecting = null;
        moving = "";
        ghost = null;
        if (Capture) Capture = false;
        Cursor = Cursors.Default;
        if (wire) owner.Status();
        Invalidate();
    }
    GraphicsPath Wire(PointF a, PointF b)
    {
        var path = new GraphicsPath();
        float bend = Math.Max(20 * zoom, Math.Min((b.X - a.X) * .55f, 150 * zoom));
        if (b.X >= a.X + 7 * zoom)
            path.AddBezier(a, new PointF(a.X + bend, a.Y), new PointF(b.X - bend, b.Y), b);
        else
        {
            float y = Math.Max(a.Y, b.Y) + NodeHeight * .9f * zoom;
            float k = 42 * zoom;
            var mid = new PointF((a.X + b.X) * .5f, y);
            path.AddBezier(a, new PointF(a.X + k, a.Y), new PointF(a.X + k, y), mid);
            path.AddBezier(mid, new PointF(b.X - k, y), new PointF(b.X - k, b.Y), b);
        }
        return path;
    }
    IEnumerable<(Port Port, PointF A, PointF B)> Wires()
    {
        var nodes = Graph.Nodes.ToDictionary(n => n.Id);
        foreach (var n in Graph.Nodes)
        {
            if (nodes.TryGetValue(n.Next, out var next))
                yield return (new(n.Id, false), Output(Box(n), n.Decision, false), Input(Box(next)));
            if (n.Decision && nodes.TryGetValue(n.Otherwise, out var other))
                yield return (new(n.Id, true), Output(Box(n), true, true), Input(Box(other)));
        }
    }
    void DrawWires(Graphics g)
    {
        HashSet<Port> traversed = [];
        for (int i = 1; i < owner.Visits.Count; i++)
        {
            var previous = owner.Visits[i - 1];
            var n = Graph.Find(previous.Id);
            if (n != null && (previous.Branch == false ? n.Otherwise : n.Next) == owner.Visits[i].Id)
                traversed.Add(new(previous.Id, previous.Branch == false));
        }
        foreach (var (port, a, b) in Wires())
        {
            using var path = Wire(a, b);
            bool selected = Model.Selected == port.Id;
            bool live = traversed.Contains(port);
            var color = live ? Green : selected ? AccentColor : port.Negative ? Hex("#e1a18b") : Hex("#a6acb1");
            using var pen = new Pen(color, live ? 3 : selected ? 2.4f : 1.6f);
            g.DrawPath(pen, path);
            using var brush = new SolidBrush(color);
            float k = Math.Clamp(zoom * 5, 3, 7);
            g.FillPolygon(brush, new PointF[] { new(b.X - k, b.Y), new(b.X - 3 * k, b.Y - k), new(b.X - 3 * k, b.Y + k) });
        }
        if (connecting is { } link && Graph.Find(link.Id) is { } current)
        {
            using var path = Wire(Output(Box(current), current.Decision, link.Negative), mouse);
            using var pen = new Pen(AccentColor, 2.3f) { DashStyle = DashStyle.Dash };
            g.DrawPath(pen, path);
        }
    }
    static void DrawSymbol(Graphics g, string kind, float x, float y, float scale, Color color)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(scale, scale);
        using var pen = new Pen(color, 1.5f);
        using var brush = new SolidBrush(color);
        if (kind == "event")
            g.FillPolygon(brush, new Point[] { new(6, 0), new(13, 0), new(8, 6), new(12, 6), new(3, 15), new(6, 8), new(1, 8) });
        else if (kind == "branch") g.DrawPolygon(pen, new Point[] { new(7, 1), new(14, 7), new(7, 14), new(0, 7) });
        else if (kind == "wait")
        {
            g.DrawEllipse(pen, 1, 1, 12, 12);
            g.DrawLines(pen, new Point[] { new(7, 3), new(7, 7), new(10, 9) });
        }
        else if (kind == "variable")
        {
            g.DrawLines(pen, new Point[] { new(4, 1), new(1, 1), new(1, 13), new(4, 13) });
            g.DrawLines(pen, new Point[] { new(10, 1), new(13, 1), new(13, 13), new(10, 13) });
            g.DrawLine(pen, 5, 5, 9, 9); g.DrawLine(pen, 9, 5, 5, 9);
        }
        else g.FillPolygon(brush, new Point[] { new(2, 1), new(13, 7), new(2, 13) });
        g.Restore(state);
    }
    void DrawNode(Graphics g, LogicBlock n, int index, bool visited)
    {
        var area = Box(n);
        if (!area.IntersectsWith(ClientRectangle)) return;
        bool selected = Model.Selected == n.Id;
        var tint = Tint(n.Kind);
        var issue = Model.Issues.FirstOrDefault(i => i.Id == n.Id);
        Round(g, Hex("#101010"), new RectangleF(area.X + 3, area.Y + 4, area.Width, area.Height), 5);
        if (selected || visited || issue?.Error == true)
        {
            var border = area;
            border.Inflate(2, 2);
            Round(g, issue?.Error == true ? Alert : selected ? AccentColor : Green, border, 6);
        }
        Round(g, selected ? Hex("#314758") : Hex("#404040"), area, 4);
        float head = area.Height * .29f;
        Round(g, Header(n.Kind), new RectangleF(area.X, area.Y, area.Width, head), 4);
        if (zoom > .38f)
        {
            var r = Rectangle.Round(area);
            DrawSymbol(g, n.Kind, area.X + 8 * zoom, area.Y + 5 * zoom, zoom, tint);
            var header = new Rectangle(r.X + (int)(27 * zoom), r.Y, (int)(130 * zoom), (int)head);
            string label = n.Decision ? "Condição" : LogicBlock.Types[n.Kind];
            PaintText(g, label, header, Math.Clamp(12.5f * zoom, 9, 16), tint, true);
            var id = new Rectangle(r.Right - (int)(37 * zoom), r.Y, (int)(31 * zoom), (int)head);
            PaintText(g, (index + 1).ToString(), id, Math.Clamp(11.5f * zoom, 8, 14), White, false, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            var title = new Rectangle(r.X + (int)(10 * zoom), r.Top + (int)(29 * zoom), (int)((n.Decision ? 141 : 176) * zoom), (int)(23 * zoom));
            PaintText(g, n.Title, title, Math.Clamp(13.5f * zoom, 9, 17), White, true);
            var sub = new Rectangle(title.X, r.Top + (int)(52 * zoom), title.Width, (int)(25 * zoom));
            PaintText(g, n.Summary(Model.Project, Model.Scene), sub, Math.Clamp(12.5f * zoom, 8, 16), Quiet);
            if (n.Decision)
            {
                int x = r.Right - (int)(42 * zoom), w = (int)(34 * zoom), h = (int)(20 * zoom);
                var align = TextFormatFlags.Right | TextFormatFlags.VerticalCenter;
                PaintText(g, "Sim", new Rectangle(x, (int)(Output(area, true, false).Y - h * .5), w, h), Math.Clamp(11.5f * zoom, 8, 14), Green, true, align);
                PaintText(g, "Não", new Rectangle(x, (int)(Output(area, true, true).Y - h * .5), w, h), Math.Clamp(11.5f * zoom, 8, 14), Alert, true, align);
            }
            if (issue != null)
            {
                using var mark = new SolidBrush(issue.Error ? Alert : Hex("#f6cd84"));
                g.FillEllipse(mark, area.Right - 42 * zoom, area.Y + 9 * zoom, 8 * zoom, 8 * zoom);
            }
        }
        if (visited)
        {
            using var green = new SolidBrush(Green);
            g.FillRectangle(green, area.X + 4, area.Bottom - 4, Math.Max(1, area.Width - 8), 3);
        }
        if (n.Kind != "event") Socket(g, Input(area), Quiet, false);
        if (!n.Terminal || n.Next != "") Socket(g, Output(area, n.Decision, false), n.Decision ? Green : tint, n.Next != "");
        if (n.Decision) Socket(g, Output(area, true, true), Alert, n.Otherwise != "");
    }
    void Socket(Graphics g, PointF point, Color color, bool linked)
    {
        float d = Math.Clamp(zoom * 11, 7, 15);
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, point.X - d / 2, point.Y - d / 2, d, d);
        if (!linked)
        {
            using var inner = new SolidBrush(BackColor);
            g.FillEllipse(inner, point.X - d / 4, point.Y - d / 4, d * .5f, d * .5f);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using var minor = new Pen(Hex("#2b2b2b"));
        using var major = new Pen(Hex("#343434"));
        float size = 24 * zoom;
        if (size < 9) size *= 4;
        for (int k = 0; k < 2; k++)
        {
            float spacing = k == 0 ? size : size * 4;
            var line = k == 0 ? minor : major;
            for (float x = origin.X % spacing; x < Width; x += spacing) g.DrawLine(line, x, 0, x, Height);
            for (float y = origin.Y % spacing; y < Height; y += spacing) g.DrawLine(line, 0, y, Width, y);
        }
        if (Graph.Nodes.Length == 0)
        {
            var align = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            PaintText(g, "Comece por um evento", new Rectangle(8, Height / 2 - 34, Width - 16, 33), 16, White, true, align);
            PaintText(g, "Use + Evento ou abra o exemplo de três cliques no painel à direita.", new Rectangle(8, Height / 2, Width - 16, 28), 12.5f, Quiet, false, align);
            return;
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var visited = new Dictionary<string, LogicPreview.Visit>();
        foreach (var step in owner.Visits) visited[step.Id] = step;
        DrawWires(g);
        for (int i = 0; i < Graph.Nodes.Length; i++) DrawNode(g, Graph.Nodes[i], i, visited.ContainsKey(Graph.Nodes[i].Id));
        PaintText(g, $"{zoom * 100:0}%", new Rectangle(Width - 72, Height - 26, 62, 20), 11.5f, Quiet, false, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }
    LogicBlock? Hit(Point p)
    {
        foreach (var n in Graph.Nodes.Reverse())
        {
            var box = Box(n); box.Inflate(7, 4);
            if (box.Contains(p)) return n;
        }
        return null;
    }
    Port? HitPort(LogicBlock n, Point p)
    {
        bool Near(PointF a) => Math.Abs(p.X - a.X) < 9 && Math.Abs(p.Y - a.Y) < 10;
        if ((!n.Terminal || n.Next != "") && Near(Output(Box(n), n.Decision, false))) return new(n.Id, false);
        if (n.Decision && Near(Output(Box(n), true, true))) return new(n.Id, true);
        return null;
    }
    Port? HitWire(Point p)
    {
        using var stroke = new Pen(Color.White, 11);
        foreach (var (port, a, b) in Wires())
        {
            using var wire = Wire(a, b);
            if (wire.IsOutlineVisible(p, stroke)) return port;
        }
        return null;
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (panning || moving != "") return;
        var focus = World(e.Location);
        zoom = Math.Clamp(zoom * MathF.Pow(1.18f, e.Delta / 120f), .18f, 2.3f);
        var p = Canvas(focus);
        origin = new(origin.X + e.X - p.X, origin.Y + e.Y - p.Y);
        Invalidate();
    }
    void EndLink(Port port, Point p)
    {
        if (Hit(p) is { } target) owner.Connect(port.Id, port.Negative, target.Id);
        else owner.CreationMenu(p, World(p), port.Id, port.Negative);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        pressed = mouse = e.Location;
        if (e.Button == MouseButtons.Middle)
        {
            panStart = origin;
            panning = true; Capture = true;
            Cursor = Cursors.SizeAll; return;
        }
        if (connecting is { } link)
        {
            CancelDrag();
            if (e.Button == MouseButtons.Left) EndLink(link, e.Location);
            return;
        }
        var node = Hit(e.Location);
        if (node == null)
        {
            if (HitWire(e.Location) is { } wire)
            {
                owner.Choose(wire.Id);
                if (e.Button == MouseButtons.Right) owner.WireMenu(e.Location, wire.Id, wire.Negative);
                return;
            }
            owner.Choose("");
            if (e.Button == MouseButtons.Right || e.Clicks > 1) owner.CreationMenu(e.Location, World(e.Location));
            return;
        }
        owner.Choose(node.Id);
        if (e.Button == MouseButtons.Right) { owner.BlockMenu(e.Location, node); return; }
        if (e.Button != MouseButtons.Left) return;
        if (HitPort(node, e.Location) is { } port)
        {
            BeginLink(port.Id, port.Negative);
            dragPort = true; Capture = true;
            return;
        }
        moving = node.Id;
        nodeStart = node.Point;
        Capture = true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        mouse = e.Location;
        int dx = mouse.X - pressed.X, dy = mouse.Y - pressed.Y;
        if (panning) origin = new(panStart.X + dx, panStart.Y + dy);
        else if (moving != "")
        {
            if (Math.Abs(dx) + Math.Abs(dy) < 3 && ghost == null) return;
            float Align(float n) => ModifierKeys.HasFlag(Keys.Shift) ? n : MathF.Round(n / 8) * 8;
            ghost = new PointF(Align(nodeStart.X + dx / zoom), Align(nodeStart.Y + dy / zoom));
        }
        else if (!Wiring)
        {
            var n = Hit(e.Location);
            Cursor = n == null ? Cursors.Default : HitPort(n, e.Location) != null ? Cursors.Cross : Cursors.Hand;
            return;
        }
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (panning) { panning = false; Capture = false; Cursor = Cursors.Default; return; }
        if (dragPort && connecting is { } link)
        {
            bool click = Math.Abs(e.X - pressed.X) + Math.Abs(e.Y - pressed.Y) < 4;
            CancelDrag();
            if (click) BeginLink(link.Id, link.Negative); else EndLink(link, e.Location);
            return;
        }
        if (moving == "") return;
        var point = ghost;
        var id = moving;
        CancelDrag();
        if (point != null) owner.MoveBlock(id, point.Value);
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture && (panning || moving != "" || dragPort)) CancelDrag();
        base.OnMouseCaptureChanged(e);
    }
}
