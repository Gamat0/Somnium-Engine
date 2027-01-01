// SPDX-License-Identifier: MIT
using System.Net;

namespace Somnium.Windows;

internal sealed partial class Studio
{
    MatchWindow? roomPanel;
    long nextPacket;
    int lastMembers = -1;
    bool OverNetwork => game?.Room?.Role is MatchRole.Guest or MatchRole.Host;

    bool individualPlayerControls;
    static bool UsesSeats(JsonObject model) => model.Objects("scripts").Any(s =>
        System.Text.RegularExpressions.Regex.IsMatch(s.S("code"), @"\bMultiplayer\s*\.\s*GetPlayer\s*\("));
    MatchWindow BuildMatchWindow() => new(project.S("name"), game?.Room,
        !(player ? individualPlayerControls : UsesSeats(project)), BeginMatch, LeaveMatch);

    void ShowMatchWindow()
    {
        if (busy || roomPanel != null || !space.Visible) return;
        if (!player && game == null) { view.Focus(); if (!CanEdit) return; }
        bool resume = !paused && !OverNetwork && game != null;
        var original = game;
        if (resume) Pause(true);
        input.Clear();
        try
        {
            using var dialog = BuildMatchWindow();
            roomPanel = dialog;
            dialog.ShowDialog(this);
        }
        catch (Exception e) { Failure(e); }
        finally
        {
            roomPanel = null;
            if (resume && original == game && !OverNetwork) Pause(false);
            input.Clear();
            if (!IsDisposed) view.Focus();
        }
    }

    async Task<MatchRoom> BeginMatch(MatchRequest options, CancellationToken token)
    {
        if (busy || game?.Room != null) throw new InvalidOperationException("Saia da sala atual antes de iniciar outra.");
        busy = true;
        MatchRoom? room = null;
        NativeSession? fresh = null;
        try
        {
            while (ticking) await Task.Delay(8, token);
            var scripts = player ? Read(GameFile)["scripts"]!.AsObject() : null;
            string id = scene.S("id");
            string hash = options.Role == MatchRole.Local ? "" : MatchRoom.Signature(project, id, scripts);
            room = options.Role switch
            {
                MatchRole.Local => MatchRoom.Local(options.Name, options.Shared, options.Count),
                MatchRole.Host => MatchRoom.Listen(options.Address, options.Port, hash, options.Name, options.Shared, options.Count),
                MatchRole.Guest => await MatchRoom.Join(MatchInvite.Parse(options.Invitation), hash, options.Name, token),
                _ => throw new ArgumentException("Escolha um modo de jogo.")
            };
            if (options.Role == MatchRole.Guest)
                fresh = await NativeSession.Mirror(room, project, muted || Automated, token);
            else
            {
                fresh = NewSession();
                fresh.Room = room;
                await fresh.StartAsync(project, id, PreviewLocale, scripts);
            }
            token.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(IsDisposed || Disposing, this);
            var previous = game;
            game = fresh; previous?.Dispose();
            hud.Reset(); input.Clear(); delta = 0; nextPacket = 0;
            paused = room.Paused; pendingRestart = false;
            last = clock.Elapsed.TotalSeconds;
            if (!player)
            {
                SetMode(true);
                Log("Multiplayer iniciado. Use F6 para consultar as vagas.");
            }
            lastMembers = -1;
            Fit(); RefreshRoomTitle(room); DrawFrame();
            return room;
        }
        catch
        {
            bool entered = game == fresh && fresh != null;
            if (entered) game = null;
            fresh?.Dispose(); room?.Dispose();
            if (entered && !player && !IsDisposed && !Disposing) SetMode(false);
            throw;
        }
        finally { busy = false; }
    }

    NativeSession NewSession()
    {
        var session = new NativeSession { Muted = muted || Automated };
        if (!Automated && !templatePreview) session.SaveDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Somnium", player ? "Partidas" : "Previas");
        session.ConsoleLog += LogRuntime;
        return session;
    }

    void RefreshRoomTitle(MatchRoom room)
    {
        var members = room.Roster.Length;
        if (members == lastMembers) return;
        lastMembers = members;
        var role = room.Role switch { MatchRole.Local => "Local", MatchRole.Host => "Anfitrião", _ => "Convidado" };
        Text = $"{project.S("name")}    ·    {role}  J{room.Slot + 1}    ·    {members} {(members == 1 ? "jogador" : "jogadores")}    ·    F6 Multiplayer";
        if (!player) gamebar.Invalidate();
    }

    async Task LeaveMatch()
    {
        if (busy || game?.Room == null) return;
        busy = true;
        try
        {
            while (ticking) await Task.Delay(8);
            if (game == null) return;
            if (!player) Stop();
            else
            {
                // O convidado abandona a réplica. Voltar ao jogo solo cria uma
                // sessão somente com os arquivos instalados nesta máquina.
                game.Dispose(); game = null;
                input.Clear(); paused = pendingRestart = false; hud.Reset();
                await OpenGame();
            }
        }
        finally { busy = false; }
    }

    void ReplicaFrame(NativeSession session)
    {
        var room = session.Room!;
        long now = clock.ElapsedMilliseconds;
        if (now >= nextPacket)
        {
            if (roomPanel == null && ContainsFocus && !Automated && !room.Paused) input.PollGamepad();
            else if (roomPanel != null || !ContainsFocus || room.Paused) input.Clear();
            room.SendControls(input);
            nextPacket = now + 15;
        }
        bool changed = room.Pump(session);
        bool interpolating = !room.Paused && session.BodyMotion is { Count: > 0 } && delta < 1.0 / 60;
        double seconds = clock.Elapsed.TotalSeconds;
        delta = changed ? 0 : Math.Min(1.0 / 60, delta + Math.Max(0, seconds - last));
        last = seconds;
        if (room.Paused != paused) { paused = room.Paused; input.Clear(); needsFrame = true; }
        if (changed) RefreshRoomTitle(room);
        if (needsFrame || changed || interpolating) DrawFrame();
    }
}
