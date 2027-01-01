// SPDX-License-Identifier: MIT
using System.Numerics;
using static System.Numerics.Vector3;
using static Somnium.Windows.ModelingDepth;

namespace Somnium.Windows;

internal sealed partial class ModelingViewport : Panel
{
    enum Gesture { None, Orbit, Pan, Drag, Box, Paint, Pick }

    static readonly Vector3[] Axes = [UnitX, UnitY, UnitZ];
    internal readonly ModelingDocument Document;
    internal readonly ModelingCamera Camera = new();
    internal readonly ModelingDepth Depth = new();
    internal ModelingTool Tool = ModelingTool.Move;
    internal bool Grid = true, Wire = true, Through = false, Snap = false, Normals = false, Clean;
    internal float Step = .1f;
    internal int Tint = 0xe79948;
    internal DrawFlags Display = 0;
    internal event Action? Changed;
    readonly bool warp;
    bool framed, overlayDirty = true;
    Gesture gesture;
    Point origin, last;
    int axis = -1, hoverAxis = -1, hoverId = -1, hoverView = -1;
    float pixel;
    Vector3 focus;
    Vector2 pivot, direction;
    bool additive;
    float yaw, pitch;
    readonly HashSet<int> painted = [];
    string value = "";
    internal string Status => Document.Notice != "" ? Document.Notice : value;
    internal bool InGesture => gesture != Gesture.None;
    internal ModelingState State => Document.Current;

    public ModelingViewport(ModelingDocument doc, bool warp)
    {
        this.warp = warp;
        Document = doc;
        SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Hex("#303234");
        TabStop = true;
    }

    public void Frame(bool all = false)
    {
        framed = true;
        Camera.Frame(State, ClientSize, all);
        RefreshView();
    }

    public void Align(int axis, bool reverse)
    {
        if (axis < 0) Camera.Ortho = !Camera.Ortho;
        else Camera.Align(axis, reverse);
        RefreshView();
    }

    public void SetTool(ModelingTool tool)
    {
        CancelGesture();
        Tool = tool;
        if (tool is ModelingTool.Extrude or ModelingTool.Inset or ModelingTool.Paint)
            Document.Select(State.Switch(ModelingMode.Face));
        Clean = false;
        RefreshView();
    }
    public void SetMode(ModelingMode mode)
    {
        CancelGesture();
        Document.Select(State.Switch(mode));
        if (mode != ModelingMode.Face && Tool is ModelingTool.Extrude or ModelingTool.Inset or ModelingTool.Paint)
            Tool = ModelingTool.Move;
        Clean = false;
        RefreshView();
    }

    public void RefreshView()
    {
        hoverId = hoverAxis = hoverView = -1;
        value = "";
        Changed?.Invoke();
        Redraw();
    }

    void Redraw()
    {
        overlayDirty = true;
        Invalidate();
    }

    void Prepare()
    {
        if (!framed)
        {
            Camera.Frame(State, ClientSize, true);
            framed = true;
        }
        Camera.Prepare(ClientSize, State.Mesh);
        if (!Clean) Depth.Update(Camera, State.Mesh);
    }

    static Vector2 V(Point p) => new(p.X, p.Y);
    static Rectangle SelectionBox(Point a, Point b) => Rectangle.FromLTRB(
        Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1);

    internal void Begin(Point point, MouseButtons button, Keys keys, int clicks = 1)
    {
        if (InGesture) return;
        Focus();
        Prepare();
        origin = last = point;
        focus = Camera.Target;
        yaw = Camera.Yaw; pitch = Camera.Pitch;
        value = "";
        additive = (keys & (Keys.Control | Keys.Shift)) != 0;
        if (button == MouseButtons.Right || (keys & Keys.Alt) != 0 && button == MouseButtons.Left)
            gesture = Gesture.Orbit;
        else if (button == MouseButtons.Middle)
            gesture = Gesture.Pan;
        else if (button == MouseButtons.Left)
        {
            int face = !Clean ? ViewAt(point) : -1;
            if (face >= 0) { Align(face == 6 ? -1 : face % 3, face >= 3); return; }
            if (Clean || Tool == ModelingTool.Pan) gesture = Clean ? Gesture.Orbit : Gesture.Pan;
            else
            {
                axis = HandleAt(point);
                int hit = Depth.Pick(State.Mode, point, Through);
                if (Tool == ModelingTool.Paint && hit >= 0)
                {
                    painted.Clear(); Document.Begin(); gesture = Gesture.Paint; PaintAt(hit);
                }
                else if (axis < 0 && hit < 0) gesture = Gesture.Box;
                else if (clicks > 1 && hit >= 0 && State.Mode == ModelingMode.Face)
                {
                    Document.Select(State.Connected(hit, (keys & Keys.Shift) == 0, (keys & Keys.Control) != 0));
                    RefreshView();
                    return;
                }
                else if (axis < 0 && additive)
                {
                    Document.Select(State.Pick(hit, true));
                    gesture = Gesture.Pick;
                }
                else
                {
                    if (axis < 0 && !State.Selected.Contains(hit)) Document.Select(State.Pick(hit, false));
                    if (axis < 0) axis = Tool == ModelingTool.Extrude ? 4 : 3;
                    var center = State.Bounds().Pivot;
                    pixel = Camera.UnitsPerPixel(center);
                    pivot = XY(Camera.Screen(center));
                    direction = axis switch
                    {
                        >= 0 and < 3 => Camera.Pixels(Axes[axis]),
                        4 => Camera.Pixels(State.Normal()),
                        _ => V(point) - pivot
                    };
                    if (direction.LengthSquared() < .01f) direction = new(0, -1);
                    if (Tool is ModelingTool.Extrude or ModelingTool.Inset or ModelingTool.Scale) direction = Vector2.Normalize(direction);
                    gesture = Gesture.Drag;
                    Document.Begin();
                }
            }
        }
        if (!InGesture) return;
        hoverId = hoverAxis = hoverView = -1;
        Capture = true;
        Changed?.Invoke(); Redraw();
    }

    void PaintAt(int id)
    {
        if (id < 0 || !painted.Add(id)) return;
        Document.Preview(s => s.Paint(painted, Tint) with { Selected = new(painted) });
        value = $"{painted.Count} face(s)   ·   #{Tint:X6}";
    }

    internal void Motion(Point point, Keys keys)
    {
        if (Width < 2 || Height < 2) return;
        if (!InGesture)
        {
            if (Clean) return;
            Prepare();
            int navigation = ViewAt(point);
            int handle = navigation < 0 ? HandleAt(point) : -1;
            int hit = navigation < 0 && handle < 0 ? Depth.Pick(State.Mode, point, Through) : -1;
            if (navigation == hoverView && handle == hoverAxis && hit == hoverId) return;
            hoverView = navigation; hoverAxis = handle; hoverId = hit;
            Cursor = navigation >= 0 || handle >= 0 ? Cursors.Hand : Tool == ModelingTool.Pan ? Cursors.SizeAll : Cursors.Default;
            Redraw();
            return;
        }
        var delta = V(point) - V(origin);
        last = point;
        switch (gesture)
        {
            case Gesture.Orbit:
                Camera.Yaw = yaw - delta.X * .009f;
                Camera.Pitch = Math.Clamp(pitch + delta.Y * .009f, -MathF.PI / 2, MathF.PI / 2);
                break;
            case Gesture.Pan:
                Camera.Target = focus + Camera.Pan(delta);
                break;
            case Gesture.Drag:
                Transform(delta, keys);
                break;
            case Gesture.Paint:
                PaintAt(Depth.FaceAt(point));
                break;
            case Gesture.Box: break;
            default: return;
        }
        if (Document.Dragging) Changed?.Invoke();
        Redraw();
    }

    void Transform(Vector2 delta, Keys keys)
    {
        if (delta.LengthSquared() < 9)
        {
            Document.Preview(s => s);
            value = "";
            return;
        }
        bool snap = Snap || (keys & Keys.Control) != 0;
        float precision = (keys & Keys.Shift) != 0 ? .2f : 1;
        float RoundTo(float x, float step) => snap ? MathF.Round(x / step) * step : x;
        float amount = Vector2.Dot(delta, direction) * precision / Math.Max(.035f, direction.LengthSquared());
        switch (Tool)
        {
            case ModelingTool.Extrude:
                {
                    float d = RoundTo(amount * pixel, Step);
                    value = $"Extrusão    {d:0.###}";
                    Document.Preview(s => s.Extrude(d));
                    break;
                }
            case ModelingTool.Inset:
                {
                    float ratio = Math.Clamp(RoundTo(delta.Length() * precision / 180, .05f), 0, .95f);
                    value = $"Recuo    {ratio * 100:0.#}%";
                    Document.Preview(s => s.Inset(ratio));
                    break;
                }
            case ModelingTool.Rotate:
                {
                    var arm = V(origin) - pivot;
                    var end = V(last) - pivot;
                    var normal = axis == 3 ? Camera.Facing : Axes[axis];
                    float facing = Dot(Camera.Facing, normal);
                    float angle = arm.LengthSquared() < 50 || Math.Abs(facing) < .12f
                        ? delta.X - delta.Y
                        : MathF.Atan2(arm.Y * end.X - arm.X * end.Y, Vector2.Dot(arm, end)) * MathF.Sign(facing) * 180 / MathF.PI;
                    angle = RoundTo(angle * precision, 15);
                    value = $"Rotação    {angle:0.#}°";
                    Document.Preview(s => s.Rotate(normal, angle));
                    break;
                }
            case ModelingTool.Scale:
                {
                    float k = axis == 3 ? (delta.X - delta.Y) * precision : amount;
                    float factor = Math.Clamp(RoundTo(1 + k / 110, .1f), .01f, 100);
                    var scale = axis == 3 ? new Vector3(factor) : One + Axes[axis] * (factor - 1);
                    value = $"Escala    {factor * 100:0.#}%";
                    Document.Preview(s => s.Scale(scale));
                    break;
                }
            default:
                {
                    var move = axis == 3 ? (Camera.Right * delta.X - Camera.Up * delta.Y) * (pixel * precision)
                        : Axes[axis] * (amount * pixel);
                    move = new(RoundTo(move.X, Step), RoundTo(move.Y, Step), RoundTo(move.Z, Step));
                    value = $"Deslocamento    {move.X:0.###}    {move.Y:0.###}    {move.Z:0.###}";
                    Document.Preview(s => s.Move(move));
                    break;
                }
        }
    }

    internal void Finish(Point point, Keys keys, bool cancel = false)
    {
        if (!InGesture) return;
        if (!cancel && point != last) Motion(point, keys);
        if (gesture == Gesture.Box && !cancel)
        {
            var region = SelectionBox(origin, point);
            var ids = region.Width < 4 && region.Height < 4 ? new HashSet<int>() : Depth.Box(State.Mode, region, Through);
            if (additive) ids.UnionWith(State.Selected);
            Document.Select(State with { Selected = ids });
        }
        if (cancel && gesture is Gesture.Orbit or Gesture.Pan)
        {
            Camera.Target = focus; Camera.Yaw = yaw; Camera.Pitch = pitch;
        }
        Document.End(cancel);
        gesture = Gesture.None;
        painted.Clear();
        Capture = false;
        RefreshView();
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
        Prepare(); Camera.Zoom(e.Location, e.Delta); RefreshView();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (InGesture) return;
        hoverId = hoverAxis = hoverView = -1; Redraw();
    }
}
