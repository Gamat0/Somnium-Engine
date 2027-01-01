// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;

namespace Somnium.Windows;

internal enum SplinePlane { Ground, Screen, Front, Side }
internal enum SplineTool { Move, Add, Pan, Draw }

internal sealed partial class SplineViewport : Panel
{
    enum Gesture { None, Orbit, Pan, Drag, Stroke }
    readonly record struct Hit(int Knot, SplinePart Part, int Axis, int Segment, float T, int View)
    {
        public static Hit Empty => new(-1, SplinePart.Point, -1, -1, 0, -1);
    }
    static readonly Vector3[] Axes = [UnitX, UnitY, UnitZ];
    internal readonly SplineDocument Document;
    internal readonly ModelingCamera Camera = new() { Yaw = -.58f, Pitch = .72f };
    internal SplinePlane Plane = SplinePlane.Ground;
    internal SplineTool Tool = SplineTool.Move;
    internal SplinePlacement Placement = new("");
    internal bool Grid = true, ControlsVisible = true, FramesVisible = false, ShowMesh = true;
    internal bool Snap = false, Clean = false, Markers = false, Moving = false;
    internal DrawFlags Display = 0;
    internal double Phase = 0;
    internal float Step = .25f;
    internal event Action? Changed;

    readonly bool warp;
    bool framed, dirty = true;
    Gesture gesture;
    Hit hover = Hit.Empty;
    Vector3 focus, original, start;
    Point origin, last;
    int axis = -1;
    float yaw, pitch;
    readonly List<Vector3> stroke = [];
    Point previousStroke;
    bool extend, closeStroke;
    string value = "";
    internal string Status => Document.Notice != "" ? Document.Notice : value;
    internal bool InGesture => gesture != Gesture.None;
    internal SplineState State => Document.Current;
    internal SplineMesh Result => Document.Mesh;
    internal SplineSamples Samples => Result.Samples;

    public SplineViewport(SplineDocument document, bool warp)
    {
        Document = document; this.warp = warp;
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Hex("#303234"); TabStop = true;
    }

    public void Frame(bool all)
    {
        framed = true;
        var center = Result.Center;
        float radius = Result.Radius;
        if (all) FitCurve();
        else
        {
            var knot = State.Knot;
            float reach = Math.Max(knot.In.Length(), knot.Out.Length());
            Camera.Frame(State.Position, Math.Max(radius * .15f, reach * .92f), ClientSize, center, radius);
        }
        RefreshCurve();
    }

    // Enquadramento pela extensão projetada. Para um percurso alongado, a
    // esfera envolvente desperdiçaria grande parte da área útil da vista.
    void FitCurve()
    {
        var center = Result.Center;
        Camera.Frame(center, Result.Radius, ClientSize, center, Result.Radius);
        float tan = Camera.Ortho ? Camera.Extent.Y / Camera.Distance : Camera.Extent.Y;
        float horizontal = tan * Math.Max(Width * .55f, Width - 166) / Camera.Height;
        float vertical = tan * Math.Max(Height * .55f, Height - 147) / Camera.Height;
        float needed = .01f;
        void Include(Vector3 point)
        {
            var p = point - center;
            float toward = Camera.Ortho ? 0 : Dot(p, Camera.Facing);
            float reach = Math.Max(Math.Abs(Dot(p, Camera.Right)) / horizontal, Math.Abs(Dot(p, Camera.Up)) / vertical);
            needed = Math.Max(needed, reach + toward);
        }
        foreach (var vertex in Result.Geometry.Vertices) Include(vertex.Position);
        if (!Clean && ControlsVisible)
        {
            var knot = State.Knot;
            if (State.Index != 0 || State.Path.Closed) Include(knot.Point + knot.In);
            if (State.Index != State.Path.Knots.Length - 1 || State.Path.Closed) Include(knot.Point + knot.Out);
        }
        Camera.Distance = Math.Clamp(needed * 1.03f, .001f, 1e7f);
        Camera.Prepare(ClientSize, center, Result.Radius);
    }

    public void Align(int axis, bool reverse)
    {
        if (axis < 0) Camera.Ortho = !Camera.Ortho;
        else Camera.Align(axis, reverse);
        RefreshCurve();
    }
    public void Select(int index, SplinePart part = SplinePart.Point)
    {
        CancelGesture();
        Document.Select(index, part);
        RefreshCurve();
    }

    public void RefreshCurve()
    {
        value = "";
        hover = Hit.Empty;
        Cursor = Tool == SplineTool.Pan ? Cursors.SizeAll : Tool is SplineTool.Add or SplineTool.Draw ? Cursors.Cross : Cursors.Default;
        Changed?.Invoke();
        Redraw();
    }
    void Redraw()
    {
        dirty = true;
        Invalidate();
    }
    void Prepare()
    {
        if (!framed)
        {
            FitCurve();
            framed = true;
        }
        Camera.Prepare(ClientSize, Result.Center, Result.Radius);
    }

    internal Vector3 OnPlane(Point screen, Vector3 through)
    {
        var extent = Camera.Right * (screen.X - Camera.Width * .5f) - Camera.Up * (screen.Y - Camera.Height * .5f);
        var shift = extent * Camera.UnitsPerPixel(Camera.Target);
        var eye = Camera.Eye + (Camera.Ortho ? shift : Zero);
        var ray = -Camera.Facing + (Camera.Ortho ? Zero : shift / Camera.Distance);
        var normal = Plane switch
        {
            SplinePlane.Ground => UnitY,
            SplinePlane.Front => UnitZ,
            SplinePlane.Side => UnitX,
            _ => Camera.Facing
        };
        if (Math.Abs(Dot(ray, normal)) < .025f || Math.Abs(Dot(Camera.Facing, normal)) < .025f) normal = Camera.Facing;
        return eye + ray * (Dot(normal, through - eye) / Dot(ray, normal));
    }
    static Vector2 V(Point p) => new(p.X, p.Y);
    static Vector2 XY(Vector3 p) => new(p.X, p.Y);
    bool Project(Vector3 world, out Vector2 screen, float margin = 100)
    {
        var p = Camera.Screen(world);
        screen = XY(p);
        return p.Z is >= 0 and <= 1 && p.X > -margin && p.Y > -margin && p.X < Width + margin && p.Y < Height + margin;
    }
    Vector2 Widget => new(Width - 70, 66);
    Vector2 WidgetPoint(int id) => Widget + Camera.Pixels(Axes[id % 3]) * (id < 3 ? 41 : -41);
    internal Vector2 AxisEnd(Vector2 center, int id) => center + Camera.Pixels(Axes[id]) * 79;

    Hit Locate(Point point)
    {
        var p = V(point);
        var empty = Hit.Empty;
        if (Clean) return empty;
        if (Vector2.Distance(p, Widget) < 12 || Math.Abs(p.X - Widget.X) < 38 && p.Y > Widget.Y + 54 && p.Y < Widget.Y + 82)
            return empty with { View = 6 };
        for (int k = 0; k < 6; k++)
            if (Vector2.Distance(WidgetPoint(k), p) < 11) return empty with { View = k };
        if (!ControlsVisible || Tool is SplineTool.Pan or SplineTool.Draw) return empty;
        if (Tool == SplineTool.Move)
            foreach (var part in new[] { SplinePart.Incoming, SplinePart.Outgoing })
                if (Project(State.Knot.Position(part), out var arm) && Vector2.Distance(p, arm) < 10 &&
                    Vector2.Distance(arm, XY(Camera.Screen(State.Knot.Point))) > 9)
                    return empty with { Knot = State.Index, Part = part };
        for (int i = 0; i < State.Path.Knots.Length; i++)
            if (Project(State.Path.Knots[i].Point, out var pos) && Vector2.Distance(p, pos) < 11)
                return empty with { Knot = i };
        if (Tool == SplineTool.Move && Project(State.Position, out var center) && Vector2.Distance(p, center) < 90)
        {
            float best = 7;
            int candidate = -1;
            for (int i = 0; i < 3; i++)
            {
                var end = AxisEnd(center, i);
                if (Vector2.Distance(center, end) < 15) continue;
                float distance = ModelingDepth.Segment(p, center, end, out _);
                if (distance < best) { best = distance; candidate = i; }
            }
            if (candidate >= 0) return empty with { Knot = State.Index, Part = State.Part, Axis = candidate };
        }
        float limit = 9;
        var hit = empty;
        var frames = Samples.Frames;
        for (int i = 0; i < frames.Length - 1; i++)
        {
            if (!Project(frames[i].Point, out var a, 5000) || !Project(frames[i + 1].Point, out var b, 5000)) continue;
            float d = ModelingDepth.Segment(p, a, b, out float t);
            if (d >= limit) continue;
            int segment = frames[i].Segment;
            float stop = frames[i + 1].Segment == segment ? frames[i + 1].T : 1;
            hit = empty with { Segment = segment, T = Math.Clamp(float.Lerp(frames[i].T, stop, t), .001f, .999f) };
            limit = d;
        }
        return hit;
    }

    Vector3 Rounded(Vector3 p, Keys keys)
    {
        if (!Snap && (keys & Keys.Control) == 0) return p;
        return new(MathF.Round(p.X / Step) * Step, MathF.Round(p.Y / Step) * Step, MathF.Round(p.Z / Step) * Step);
    }

    internal void Begin(Point point, MouseButtons button, Keys keys, int clicks = 1)
    {
        if (InGesture) return;
        Focus(); Prepare();
        origin = last = point;
        focus = Camera.Target; yaw = Camera.Yaw; pitch = Camera.Pitch;
        value = ""; axis = -1;
        if (button == MouseButtons.Right || button == MouseButtons.Left && ((keys & Keys.Alt) != 0 || Clean))
            gesture = Gesture.Orbit;
        else if (button == MouseButtons.Middle) gesture = Gesture.Pan;
        else if (button == MouseButtons.Left)
        {
            var hit = Locate(point);
            if (hit.View >= 0) { Align(hit.View == 6 ? -1 : hit.View % 3, hit.View >= 3); return; }
            if (Tool == SplineTool.Pan || !ControlsVisible) gesture = Gesture.Pan;
            else if (Tool == SplineTool.Draw)
            {
                gesture = Gesture.Stroke;
                stroke.Clear(); extend = (keys & Keys.Shift) != 0; closeStroke = false;
                original = State.Knot.Point;
                stroke.Add(Rounded(OnPlane(point, original), keys));
                previousStroke = point;
            }
            else if (hit.Knot >= 0)
            {
                Document.Select(hit.Knot, hit.Part);
                original = State.Position;
                start = OnPlane(point, original);
                axis = hit.Axis;
                gesture = Gesture.Drag; Document.Begin();
            }
            else if (hit.Segment >= 0)
            {
                if (clicks > 1 || Tool == SplineTool.Add) Document.Apply(s => s.Split(hit.Segment, hit.T));
                else Document.Select((hit.Segment + (hit.T > .5f ? 1 : 0)) % State.Path.Knots.Length, SplinePart.Point);
                RefreshCurve(); return;
            }
            else if (Tool == SplineTool.Add)
            {
                var p = Rounded(OnPlane(point, State.Knot.Point), keys);
                Document.Apply(s => s.Append(p)); RefreshCurve(); return;
            }
            else gesture = Gesture.Pan;
        }
        if (!InGesture) return;
        hover = Hit.Empty;
        Capture = true;
        Changed?.Invoke(); Redraw();
    }

    internal void Motion(Point point, Keys keys)
    {
        if (!InGesture)
        {
            Prepare();
            var hit = Locate(point);
            if (hit == hover) return;
            hover = hit;
            Cursor = hit.Knot >= 0 || hit.View >= 0 || hit.Segment >= 0 ? Cursors.Hand
                : Tool is SplineTool.Add or SplineTool.Draw ? Cursors.Cross : Tool == SplineTool.Pan ? Cursors.SizeAll : Cursors.Default;
            Redraw(); return;
        }
        last = point;
        var delta = V(point) - V(origin);
        switch (gesture)
        {
            case Gesture.Orbit:
                Camera.Yaw = yaw - delta.X * .009f;
                Camera.Pitch = Math.Clamp(pitch + delta.Y * .009f, -MathF.PI / 2, MathF.PI / 2);
                break;
            case Gesture.Pan:
                Camera.Target = focus + Camera.Pan(delta);
                break;
            case Gesture.Stroke:
                if (Vector2.Distance(V(point), V(previousStroke)) >= 5 && stroke.Count < 4096)
                {
                    previousStroke = point;
                    var p = Rounded(OnPlane(point, original), keys);
                    if (DistanceSquared(stroke[^1], p) > 1e-8f) stroke.Add(p);
                }
                closeStroke = !extend && stroke.Count > 6 && delta.Length() < 15;
                value = closeStroke ? "Solte para fechar a curva" : extend ? "Estendendo o traçado" : "Desenhando nova curva";
                break;
            case Gesture.Drag:
                {
                    if (delta.LengthSquared() < 4)
                    {
                        Document.Preview(s => s); value = "";
                    }
                    else
                    {
                        float precision = (keys & Keys.Shift) != 0 ? .2f : 1;
                        Vector3 move;
                        if (axis >= 0)
                        {
                            var direction = Camera.Pixels(Axes[axis]);
                            float px = Vector2.Dot(delta, direction) / Math.Max(.01f, direction.LengthSquared());
                            move = Axes[axis] * (px * Camera.UnitsPerPixel(original));
                        }
                        else move = OnPlane(point, original) - start;
                        var target = original + Rounded(move * precision, keys);
                        Document.Preview(s => s.Move(target));
                        value = $"X   {target.X:0.###}      Y   {target.Y:0.###}      Z   {target.Z:0.###}";
                    }
                    Changed?.Invoke();
                    break;
                }
        }
        Redraw();
    }

    internal void Finish(Point point, Keys keys, bool cancel = false)
    {
        if (!InGesture) return;
        if (!cancel && point != last) Motion(point, keys);
        if (cancel && gesture is Gesture.Orbit or Gesture.Pan)
        {
            Camera.Target = focus; Camera.Yaw = yaw; Camera.Pitch = pitch;
        }
        if (Document.Dragging) Document.End(cancel);
        if (gesture == Gesture.Stroke && !cancel)
        {
            var p = Rounded(OnPlane(point, original), keys);
            if (DistanceSquared(stroke[^1], p) > 1e-8f) stroke.Add(p);
            if (stroke.Count > 1 && Document.Apply(s => SplineStroke.Build(s, stroke, closeStroke, extend, Camera.UnitsPerPixel(original) * 4)))
                Tool = SplineTool.Move;
        }
        stroke.Clear();
        gesture = Gesture.None; axis = -1; Capture = false; RefreshCurve();
    }

    public void CancelGesture() => Finish(last, Keys.None, true);
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Begin(e.Location, e.Button, ModifierKeys, e.Clicks); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Motion(e.Location, ModifierKeys); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Finish(e.Location, ModifierKeys); }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && InGesture && Control.MouseButtons == MouseButtons.None) CancelGesture();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (InGesture) return;
        Prepare(); Camera.Zoom(e.Location, e.Delta); RefreshCurve();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (InGesture) return;
        hover = Hit.Empty; Redraw();
    }
}
