// SPDX-License-Identifier: MIT
using System.Numerics;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    const float MinSpeed = .05f, MaxSpeed = 500;
    const float MinSensitivity = .01f, MaxSensitivity = 1;
    sealed record FlightSettings(float Speed = 8, float Sensitivity = .2f, bool InvertY = false,
        bool Smooth = false, int Boost = 3)
    {
        public FlightSettings Validated() => this with
        {
            Speed = float.IsFinite(Speed) ? Math.Clamp(Speed, MinSpeed, MaxSpeed) : 8,
            Sensitivity = float.IsFinite(Sensitivity) ? Math.Clamp(Sensitivity, MinSensitivity, MaxSensitivity) : .2f,
            Boost = Math.Clamp(Boost, 1, 8)
        };
    }
    FlightSettings flight = new();
    string? flightFile;
    IFlightCursor? flightCursor;
    FlightPointer? flightPointer;
    bool speedChanged;
    Vector3 flightVelocity;
    bool RelativeNavigation => viewportDrag == DragKind.Look ||
        (viewportDrag == DragKind.Orbit && dragButton == MouseButtons.Right);
    bool Flying => RelativeNavigation &&
        (flightKeys.Count > 0 || flightVelocity != Vector3.Zero || flightPointer?.HasMotion == true);
    float FlightSpeed => flight.Speed * (ModifierKeys.HasFlag(Keys.Shift) ? flight.Boost : 1);

    void InitializeFlight(IFlightCursor cursor, string preferences)
    {
        flight = new();
        flightVelocity = Vector3.Zero;
        flightCursor = cursor;
        flightFile = Path.Combine(preferences, "Navegacao.json");
        try
        {
            if (File.Exists(flightFile) && new FileInfo(flightFile).Length <= 4096)
                flight = JsonSerializer.Deserialize<FlightSettings>(File.ReadAllText(flightFile))?.Validated() ?? new();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Log("As preferências de navegação não puderam ser lidas. O editor usará os valores padrão.");
        }
    }

    void UpdateFlight(FlightSettings settings, bool persist = true)
    {
        flight = settings.Validated();
        if (!flight.Smooth) flightVelocity = Vector3.Zero;
        needsFrame = true;
        if (!persist || flightFile == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(flightFile)!);
            string temp = flightFile + "." + Environment.ProcessId + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(flight));
            File.Move(temp, flightFile, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log("As preferências de navegação valem só para esta sessão. " + error.Message);
        }
    }

    void BeginFlight(Point location)
    {
        flightVelocity = Vector3.Zero;
        viewportMenu = ViewMenu.None;
        hoverName = "";
        Tips.SetToolTip(view, "");
        if (flightCursor == null) return; // Verificações sem entrada de ponteiro.
        var start = view.PointToScreen(location);
        var bounds = view.RectangleToScreen(view.ClientRectangle);
        if (flightCursor is WindowsFlightCursor)
        {
            if (!view.Focused || !view.Capture) { CancelFlight(); return; }
            bounds = Rectangle.Intersect(bounds, Screen.FromPoint(start).Bounds);
        }
        if (!Rectangle.Intersect(bounds, flightCursor.Clip).Contains(start)) { CancelFlight(); return; }
        try { flightPointer = new FlightPointer(flightCursor, Handle, start, bounds); }
        catch (Exception error) when (error is ArgumentException or System.ComponentModel.Win32Exception)
        {
            CancelFlight();
            Log("A captura do mouse não pôde ser iniciada. " + error.Message);
        }
    }

    void CancelFlight()
    {
        if (RelativeNavigation) EndEditDrag(true);
    }

    void EndFlight(bool cancel, DragKind kind)
    {
        flightVelocity = Vector3.Zero;
        var pointer = flightPointer;
        flightPointer = null;
        pointer?.Dispose();
        if (!cancel && EditingView && pointer?.HasMotion == true) LookAround(pointer.TakeMotion(), kind);
        if (speedChanged) { speedChanged = false; UpdateFlight(flight); }
    }

    void LookAround(Vector2 motion, DragKind kind)
    {
        if (motion == Vector2.Zero) return;
        if (kind == DragKind.Look) ReleaseFollow();
        var camera = EditingCamera();
        var angles = SceneData.Vec(camera["rotation"]);
        float limit = kind == DragKind.Orbit ? 90 : 89.9f;
        angles.X = Math.Clamp(angles.X + motion.Y * (flight.InvertY ? 1 : -1) * flight.Sensitivity, -limit, limit);
        angles.Y = (angles.Y - motion.X * flight.Sensitivity) % 360;
        if (kind == DragKind.Orbit) Reorient(angles, orbitPivot);
        else camera["rotation"] = Coordinates(angles);
        needsFrame = true;
    }

    Vector3 FlightDisplacement(Vector3 target, float dt)
    {
        if (!flight.Smooth) return target * dt;
        // Integre a curva de velocidade exponencial no intervalo. Multiplicar só a
        // velocidade final por dt faria a câmera viajar mais longe em quadros longos.
        bool braking = target == Vector3.Zero;
        float rate = braking ? 16 : 12;
        float blend = 1 - MathF.Exp(-rate * dt);
        var difference = flightVelocity - target;
        var displacement = target * dt + difference * (blend / rate);
        flightVelocity -= difference * blend;
        if (braking && flightVelocity.LengthSquared() < 1e-6f)
        {
            // Inclua a cauda residual e deixe a vista voltar à cadência de repouso.
            displacement += flightVelocity / rate;
            flightVelocity = Vector3.Zero;
        }
        return displacement;
    }

    void FlightStep(float dt)
    {
        if (!RelativeNavigation) return;
        if (!EditingView || !view.Capture) { CancelFlight(); return; }
        if (flightPointer?.HasMotion == true) LookAround(flightPointer.TakeMotion(), viewportDrag);
        if (viewportDrag != DragKind.Look) return;
        if ((flightKeys.Count == 0 && flightVelocity == Vector3.Zero) || !float.IsFinite(dt) || dt <= 0) return;
        float Axis(Keys add, Keys subtract) => (flightKeys.Contains(add) ? 1 : 0) - (flightKeys.Contains(subtract) ? 1 : 0);
        var pose = EyePose();
        var movement = Vector3.TransformNormal(new Vector3(Axis(Keys.D, Keys.A), 0, Axis(Keys.S, Keys.W)), pose);
        movement.Y += Axis(Keys.E, Keys.Q); // O eixo vertical permanece fixo ao inclinar a vista.
        if (movement.LengthSquared() > 1) movement = Vector3.Normalize(movement);
        var displacement = FlightDisplacement(movement * FlightSpeed, Math.Min(dt, .1f));
        if (displacement == Vector3.Zero) return;
        ReleaseFollow();
        EditingCamera()["position"] = Coordinates(pose.Translation + displacement);
        needsFrame = true;
    }

    void DrawFlightMenu(Graphics g)
    {
        const int rows = 7;
        int width = Math.Min(250, view.Width - 12);
        int h = Math.Clamp((OptionsTop - 11) / rows, 9, 29);
        int left = (int)(viewButtons.LastOrDefault(b => b.Key == "Camera")?.Area.Left ?? ViewInset);
        int x = Math.Clamp(left, 5, view.Width - width - 5), y = MenuY(rows * h);
        int button = Math.Min(Math.Min(27, width / 8), h), textHeight = Math.Clamp(h - 2, 8, width < 190 ? 10 : 12);
        var area = new RectangleF(x - 3, y - 3, width + 6, rows * h + 6);
        Round(g, Color.FromArgb(253, 42, 43, 45), area, 4);
        viewButtons.Add(new("menu", area, "", () => viewportMenu = ViewMenu.None));
        void Button(string id, string label, string tip, RectangleF box, Action run, bool active = false)
        {
            if (hoverName == id || active) Round(g, hoverName == id ? ViewHot : ViewActive, box, 3);
            ViewText(g, label, box, Color.White, textHeight);
            viewButtons.Add(new(id, box, tip, run));
        }
        Button("flight-back", "‹    Navegação livre", "Voltar à câmera", new(x, y, width, h - 1), () => viewportMenu = ViewMenu.Camera);
        void Value(string id, string label, string value, Action<int> adjust)
        {
            y += h;
            int left = x + width - 2 * button - Math.Min(78, width * 2 / 5);
            ViewText(g, label, new(x + 5, y, left - x - 6, h), ViewInk, textHeight, true);
            ViewText(g, value, new(left + button, y, x + width - left - 2 * button, h), Color.White, textHeight);
            Button(id + "-", "−", "Diminuir " + label.ToLowerInvariant(), new(left, y, button, h - 1), () => adjust(-1));
            Button(id + "+", "+", "Aumentar " + label.ToLowerInvariant(), new(x + width - button, y, button, h - 1), () => adjust(1));
        }
        Value("flight-speed", "Velocidade", $"{flight.Speed:0.##} u/s",
            step => UpdateFlight(flight with { Speed = flight.Speed * MathF.Pow(1.2f, step) }));
        Value("flight-boost", "Impulso Shift", $"× {flight.Boost}",
            step => UpdateFlight(flight with { Boost = flight.Boost + step }));
        Value("flight-sensitivity", width < 190 ? "Olhar" : "Sensibilidade", $"{flight.Sensitivity:0.###}°",
            step => UpdateFlight(flight with { Sensitivity = flight.Sensitivity * MathF.Pow(1.2f, step) }));
        Button("flight-smooth", (flight.Smooth ? "✓   " : "") + "Suavizar deslocamento", "Acelerar e frear gradualmente", new(x, y + h, width, h - 1),
            () => UpdateFlight(flight with { Smooth = !flight.Smooth }), flight.Smooth);
        Button("flight-invert", (flight.InvertY ? "✓   " : "") + "Inverter eixo Y", "Inverter a direção vertical do mouse", new(x, y + 2 * h, width, h - 1),
            () => UpdateFlight(flight with { InvertY = !flight.InvertY }), flight.InvertY);
        Button("flight-reset", "Restaurar padrões", "Restaurar a navegação livre", new(x, y + 3 * h, width, h - 1), () => UpdateFlight(new()));
    }
}
