// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

internal sealed partial class GraphEditor
{
    float zoom = 1;
    PointF offset = new();
    string connecting = "";
    Point pending;
    bool movingNode, dragPan;
    Point originalPos;
    PointF panAnchor;
    static readonly Color socket = Hex("#7FDBCE"), header = Hex("#30545F"), targetColor = Hex("#FFBA66");
    Point Local(Point at) => new((int)Math.Round((at.X - offset.X) / zoom), (int)Math.Round((at.Y - offset.Y) / zoom));
    Point ScreenOf(float x, float y) => new((int)Math.Round(x * zoom + offset.X), (int)Math.Round(y * zoom + offset.Y));
    int U(float x) => Math.Max(1, (int)Math.Round(zoom * x));
    Rectangle NodeBounds(JsonObject node)
    {
        var p = ScreenOf((float)node.N("x"), (float)node.N("y")); return new Rectangle(p, new Size(U(161), U(96)));
    }
    Point InputPort(JsonObject node, string slot)
    {
        var r = NodeBounds(node); return new(r.Left, r.Top + U(slot == "a" ? 48 : 74));
    }
    Point OutputPort(JsonObject node)
    {
        var r = NodeBounds(node); return new(r.Right, r.Top + U(48));
    }
    void FrameAll()
    {
        var nodes = Model.Nodes.ToList();
        int left = (int)nodes.Min(n => n.N("x")), top = (int)nodes.Min(n => n.N("y"));
        int width = (int)nodes.Max(n => n.N("x")) - left + 161, height = (int)nodes.Max(n => n.N("y")) - top + 96;
        zoom = Math.Clamp(Math.Min((canvas.Width - 65f) / width, (canvas.Height - 110f) / height), .22f, 1.2f);
        offset = new((canvas.Width - zoom * width) / 2 - left * zoom, (canvas.Height - zoom * height) / 2 - top * zoom);
        canvas.Invalidate(); notice.Invalidate();
    }
    void ZoomAt(Point mouse, float factor)
    {
        var point = Local(mouse);
        zoom = Math.Clamp(zoom * factor, .2f, 2.3f);
        offset = new(mouse.X - point.X * zoom, mouse.Y - point.Y * zoom);
        canvas.Invalidate(); notice.Invalidate();
    }
    void MoveNode(JsonObject node, Point a, Point b, bool last)
    {
        if (!movingNode)
        {
            originalPos = new((int)node.N("x"), (int)node.N("y")); Model.Save(); Select(node.S("id"));
        }
        movingNode = !last;
        node["x"] = Math.Clamp(originalPos.X + (int)((b.X - a.X) / zoom), -10000, 10000);
        node["y"] = Math.Clamp(originalPos.Y + (int)((b.Y - a.Y) / zoom), -10000, 10000);
        canvas.Invalidate(); toolbar.Invalidate();
    }
    void Wire(Sheet s, Point from, Point to, bool active)
    {
        using var pen = new Pen(active ? socket : Hex("#77919A"), Math.Max(1.5f, 2.1f * zoom));
        int dx = Math.Max(U(42), Math.Abs(to.X - from.X) / 2);
        s.G.DrawBezier(pen, from, new Point(from.X + dx, from.Y), new Point(to.X - dx, to.Y), to);
    }
    void PaintNetwork(Sheet s)
    {
        s.G.SmoothingMode = SmoothingMode.AntiAlias;
        s.Fill(s.Bounds, Hex("#222222"));
        int step = U(21);
        for (int x = (int)offset.X % step; x < s.W; x += step) s.Col(x, 0, s.H, Chrome.Field);
        for (int y = (int)offset.Y % step; y < s.H; y += step) s.Rule(0, y, s.W, Chrome.Field);
        s.Area(s.Bounds, "Arraste para deslocar o grafo", null, () => AddMenu(canvas.MouseAt), () => AddMenu(canvas.MouseAt),
            (a, b, last) =>
            {
                if (!dragPan) panAnchor = offset; dragPan = !last;
                offset = new(panAnchor.X + b.X - a.X, panAnchor.Y + b.Y - a.Y); canvas.Invalidate();
            }, Cursors.SizeAll);
        var ordered = Model.Nodes.OrderBy(n => n.S("id") == Model.Active).ToList();
        foreach (var n in ordered)
        {
            foreach (string slot in new[] { "a", "b" }) if (Model.Find(n.S(slot)) is JsonObject source)
                Wire(s, OutputPort(source), InputPort(n, slot), n == Model.Selected || source == Model.Selected);
        }
        foreach (var n in ordered)
        {
            string id = n.S("id"), op = n.S("op"); bool active = id == Model.Active, output = id == Model.Output;
            var r = NodeBounds(n);
            if (!s.Bounds.IntersectsWith(r)) continue;
            var info = MaterialProgram.Info(op);
            s.Fill(new(r.X + 3, r.Y + 5, r.Width, r.Height), Color.FromArgb(114, 0, 0, 0), 4);
            s.Fill(r, Hex("#353535"), 4);
            s.Fill(new(r.X + 1, r.Y + 1, r.Width - 2, U(27)), output ? Hex("#70502E") : info.inputs == 0 ? header : Hex("#43475D"), 3);
            s.Box(r, active ? Chrome.Highlight : output ? targetColor : Chrome.Black);
            float font = Math.Clamp(12.5f * zoom, 8, 19);
            s.Label(NodeName(n), new(r.X + U(8), r.Y, r.Width - U(12), U(28)), Chrome.Light, font, true);
            s.Area(r, info.label, () => Select(id), context: () =>
            {
                Select(id); OptionsMenu([("Definir saída", () => Mutate(Model.SetOutput)), ("Criar nó…", () => AddMenu()), ("Remover", () => Mutate(Model.Remove))]);
            }, slide: (a, b, end) => MoveNode(n, a, b, end), cursor: Cursors.SizeAll);
            for (int i = 0; i < info.inputs; i++)
            {
                string slot = i == 0 ? "a" : "b";
                var p = InputPort(n, slot); var socketRect = new Rectangle(p.X - U(5), p.Y - U(5), U(10), U(10));
                bool hot = connecting != "" && Math.Abs(pending.X - p.X) < 17 && Math.Abs(pending.Y - p.Y) < 17;
                s.Fill(socketRect, hot ? targetColor : socket, U(5));
                s.Label(slot.ToUpperInvariant(), new(p.X + U(11), p.Y - U(9), U(42), U(18)), Chrome.Text, font);
                s.Area(new(p.X - U(9), p.Y - U(11), U(45), U(22)), "Entrada " + slot, () => InputMenu(n, slot), cursor: Cursors.Hand);
            }
            var port = OutputPort(n);
            s.Label(output ? "Saída" : "RGB", new(port.X - U(62), port.Y - U(10), U(51), U(20)), output ? targetColor : Chrome.Light, font, false, 2);
            s.Fill(new(port.X - U(5), port.Y - U(5), U(10), U(10)), output ? targetColor : socket, U(5));
            s.Area(new(port.X - U(14), port.Y - U(13), U(30), U(26)), "Arraste para conectar ou clique para definir como saída",
                () => { Select(id); Mutate(Model.SetOutput); }, slide: (a, b, last) =>
                {
                    pending = b; connecting = last ? "" : id; canvas.Invalidate();
                    if (!last) return;
                    foreach (var dest in ordered.AsEnumerable().Reverse())
                    {
                        int total = MaterialProgram.Info(dest.S("op")).inputs;
                        for (int i = 0; i < total; i++)
                        {
                            var slot = i == 0 ? "a" : "b"; var p = InputPort(dest, slot);
                            if (Math.Abs(p.X - b.X) <= 17 && Math.Abs(p.Y - b.Y) <= 17)
                            {
                                Mutate(() => Model.Connect(id, dest.S("id"), slot)); return;
                            }
                        }
                    }
                }, cursor: Cursors.Cross);
            var field = new Rectangle(r.X + U(53), r.Y + U(64), U(95), U(20));
            if (op == "color")
            {
                s.Fill(field, Hex(n.S("color", "#ffffff")), 3); s.Area(field, "Cor do nó", () => { Select(id); EditColor(); });
            }
            else if (UsesValue(op))
            {
                s.Fill(field, Chrome.Field, 2); s.Label(n.N("value").ToString("0.####"), field, Chrome.Light, font, false, 1);
                s.Area(field, "Editar valor", () => { Select(id); EditNumber(); });
            }
        }
        if (Model.Find(connecting) is JsonObject start) Wire(s, OutputPort(start), pending, true);
        s.Label("COR DE SUPERFÍCIE", new(17, 12, 254, 22), Chrome.Quiet, 11.4f, true);
        s.Label("Espaço   Criar nó       Delete   Remover       Ctrl + Z   Desfazer", new(16, s.H - 34, s.W - 24, 23), Chrome.Quiet, 12);
    }
}
