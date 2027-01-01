// SPDX-License-Identifier: MIT
namespace Somnium.Windows;

// O HUD usa o cursor visível. No modo FPS, a mira usa o centro da imagem
// e os movimentos vêm da mesma captura relativa que a câmera da Cena.
internal sealed class GamePointer(IFlightCursor cursor)
{
    Rectangle originalClip, applied;
    Point origin;
    public bool Active { get; private set; }
    public Point Position => cursor.Position;
    public FlightPointer? Relative { get; private set; }

    public bool LockCenter(Rectangle bounds, nint window)
    {
        if (Relative != null)
        {
            if (!Relative.OwnsClip) { Release(false); return false; }
            if (bounds == applied) return true;
            Release(true);
        }
        var area = Rectangle.Intersect(cursor.Clip, bounds);
        if (area.Width < 2 || area.Height < 2) return false;
        applied = bounds;
        Relative = new FlightPointer(cursor, window, cursor.Position, area, centerLock: true);
        Active = true;
        if (!Relative.OwnsClip) { Release(false); return false; }
        return true;
    }

    public bool Confine(Rectangle bounds)
    {
        if (Active && cursor.Clip != applied)
        {
            // Outra janela mudou o limite. Não tome a captura de volta.
            Active = false;
            return false;
        }
        if (!Active) { originalClip = cursor.Clip; origin = cursor.Position; }
        var target = Rectangle.Intersect(originalClip, bounds);
        if (target.Width < 2 || target.Height < 2) { Release(false); return false; }
        if (Active && target == applied) return true;
        bool center = !target.Contains(cursor.Position);
        cursor.Clip = target;
        applied = target;
        Active = cursor.Clip == target;
        if (Active && center) cursor.Position = new Point(target.Left + target.Width / 2, target.Top + target.Height / 2);
        return Active;
    }

    public void Release(bool restorePosition)
    {
        if (!Active) return;
        Active = false;
        if (Relative is { } pointer)
        {
            Relative = null;
            pointer.Release(restorePosition);
            return;
        }
        if (cursor.Clip != applied) return;
        cursor.Clip = originalClip;
        if (restorePosition && cursor.Clip == originalClip && originalClip.Contains(origin)) cursor.Position = origin;
    }
}

internal sealed partial class Studio
{
    GamePointer? gamePointer;
    bool confineOnPlay = true;
    bool MouseConfined => gamePointer?.Active == true;
    bool FpsMouse => project.B("fpsMouse");
    JsonObject? pointerRequest;
    GameCursor? gameCursor;
    int? requestedLock;
    bool pointerEngaged;
    int ProjectLock => (player ? FpsMouse : confineOnPlay) ? (FpsMouse ? 1 : 2) : 0;
    int DesiredLock => requestedLock ?? ProjectLock;
    bool EscReleasesPointer => MouseConfined || gameCursor != null && !pointerRequest.B("visible", true);

    void ToggleFpsMouse()
    {
        if (game != null) { Log("Pare o teste com F5 para alterar o modo FPS do projeto."); return; }
        Change(() =>
        {
            if (FpsMouse) project.Remove("fpsMouse");
            else { project["fpsMouse"] = true; confineOnPlay = true; }
        });
        gamebar.Invalidate();
    }

    void ClearGameCursor()
    {
        if (gameCursor == null) return;
        if (!Automated && !view.IsDisposed) view.Cursor = Cursors.Default;
        if (gpu != null) gpu.SoftwarePointer = null;
        gameCursor.Dispose();
        gameCursor = null;
        needsFrame = true;
    }

    void ReleaseGamePointer(bool restorePosition = false)
    {
        if (gamePointer == null) return;
        input.CursorLock = 0;
        if (!pointerEngaged && !MouseConfined && gameCursor == null) return;
        pointerEngaged = false;
        ClearGameCursor();
        if (MouseConfined) { gamePointer.Release(restorePosition); input.Clear(); }
        if (!gamebar.IsDisposed) gamebar.Invalidate();
    }

    void SyncGamePointer(bool acquire = false)
    {
        if (gamePointer == null) return;
        var request = game?.ScriptCursor;
        bool changed = !ReferenceEquals(pointerRequest, request);
        if (changed)
        {
            int? mode = request.N("mode", -1) switch { 0 => 0, 1 => 1, 2 => 2, _ => null };
            // Uma alteração de imagem ou visibilidade não cancela a liberação por Esc.
            acquire |= mode != requestedLock && mode != null;
            requestedLock = mode;
            pointerRequest = request;
        }
        if (!acquire && !pointerEngaged) return;
        if (covers || !ViewingGame || paused || game == null ||
            game.State.S("status") != "playing" || IsDisposed || Disposing || !Enabled ||
            WindowState == FormWindowState.Minimized || !view.Visible || !view.IsHandleCreated ||
            (!Automated && (!view.Focused || ActiveForm != this)))
        {
            ReleaseGamePointer();
            return;
        }
        int target = DesiredLock;
        bool refresh = changed || !pointerEngaged || target != input.CursorLock;
        pointerEngaged = true;
        if (MouseConfined && target != input.CursorLock)
        {
            gamePointer.Release(true);
            input.LeavePointer();
            input.MovePointer(view.PointToClient(gamePointer.Position), view.ClientSize, false);
            gamebar.Invalidate();
        }
        if (refresh) ClearGameCursor();
        if (target == 0)
        {
            input.CursorLock = 0;
            if (refresh) ApplyGameCursor(request);
            // Com um botão pressionado, o WinForms continua enviando eventos à
            // vista mesmo fora de seus limites. Não oculte o cursor no arrasto.
            if (!Automated && gameCursor != null)
            {
                bool inside = view.ClientRectangle.Contains(view.PointToClient(gamePointer.Position));
                var desired = inside ? gameCursor.Native : Cursors.Default;
                if (view.Cursor != desired) view.Cursor = desired;
            }
            return;
        }
        var area = Rectangle.Intersect(view.RectangleToScreen(view.ClientRectangle), host.RectangleToScreen(host.ClientRectangle));
        bool wasConfined = MouseConfined;
        bool captured;
        try { captured = target == 1 ? gamePointer.LockCenter(area, Handle) : gamePointer.Confine(area); }
        catch (Exception ex) when (ex is ArgumentException or System.ComponentModel.Win32Exception)
        {
            ReleaseGamePointer();
            Log("Não foi possível capturar o mouse. " + ex.Message);
            return;
        }
        if (!captured)
        {
            ReleaseGamePointer();
            if (wasConfined) { input.Clear(); gamebar.Invalidate(); }
            return;
        }
        input.CursorLock = target;
        if (refresh && target != 1) ApplyGameCursor(request);
        if (gamePointer.Relative is { } relative)
        {
            var motion = relative.TakeMotion();
            input.RelativeMotion(motion.X, motion.Y);
        }
        else if (!wasConfined)
        {
            input.LeavePointer();
            input.MovePointer(view.PointToClient(gamePointer.Position), view.ClientSize, false);
        }
        if (!wasConfined) gamebar.Invalidate();
    }

    void ApplyGameCursor(JsonObject? request)
    {
        if (request == null || request.B("visible", true) && request["shape"] == null) return;
        try
        {
            gameCursor = GameCursor.Read(request);
            if (!Automated && gameCursor != null) view.Cursor = gameCursor.Native;
        }
        catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.ExternalException)
        {
            ClearGameCursor();
            Log("Não foi possível aplicar a imagem do cursor. " + ex.Message);
        }
        gamebar.Invalidate();
        needsFrame = true;
    }

    (Bitmap Image, Point Origin)? SoftwarePointer()
    {
        if (gameCursor?.Software is not { } image || gamePointer == null) return null;
        var pt = view.PointToClient(gamePointer.Position);
        if (!view.ClientRectangle.Contains(pt)) return null;
        return (image, new Point(pt.X - gameCursor.Hotspot.X, pt.Y - gameCursor.Hotspot.Y));
    }

    void ToggleGamePointer()
    {
        confineOnPlay = !confineOnPlay;
        if (!confineOnPlay) ReleaseGamePointer(true);
        else if (ViewingGame && game != null && !paused)
        {
            view.Focus();
            SyncGamePointer(true);
        }
        gamebar.Invalidate();
    }
}
