// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Somnium.Windows;

internal sealed partial class MatchRoom
{
    private readonly Channel<byte[]> inbox = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(90)
    { SingleReader = true, SingleWriter = true });
    private PlayerLabel[] guestRoster = [];
    private long sequence, pendingBytes, lastPacket, echo;
    private bool synchronized, lastPaused;
    private string failure = "O anfitrião encerrou a sala.";
    internal long Sequence => sequence;

    private byte[] Snapshot(NativeSession session, PlayerLabel[] roster, long number)
    {
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            seq = number,
            stamp = Environment.TickCount64,
            paused = Paused,
            roster,
            frame = new
            {
                state = session.State,
                scene = session.Scene,
                hud = session.Hud,
                motion = session.BodyMotion,
                added = Array.Empty<object>(),
                removed = Array.Empty<object>(),
                changes = Array.Empty<object>(),
                events = Array.Empty<object>()
            }
        });
    }

    // O instantâneo inicial reflete o estado já aplicado. A partir dele os mesmos
    // deltas ordenados chegam a todas as máquinas antes de Apply consumir a mensagem.
    internal void Publish(NativeSession session, JsonObject? change = null)
    {
        if (Role != MatchRole.Host || !Connected) return;
        long now = Environment.TickCount64;
        lock (sync)
        {
            if (peers.Count == 0) return;
            if (change == null && now - lastPacket < 500 && lastPaused == Paused && !peers.Values.Any(p => p.NeedsState)) return;
            if (session.Scene["entities"] == null && change?["scene"] == null) return;
            var roster = Roster;
            byte[]? full = null;
            foreach (var peer in peers.Values)
                if (peer.NeedsState)
                {
                    if (change?["scene"] == null) peer.Wire.Send(full ??= Snapshot(session, roster, sequence));
                    peer.NeedsState = false;
                }
            object? payload = null;
            if (change != null)
            {
                // Não compartilhar preferências, salvamentos e registros do Console.
                var sound = change["events"]!.AsArray().OfType<JsonObject>()
                    .Where(e => e["kind"]?.ToString() is "sound" or "stop").ToArray();
                payload = new
                {
                    state = change["state"],
                    scene = change["scene"],
                    hud = change["hud"],
                    motion = change["motion"],
                    changes = change["changes"],
                    removed = change["removed"],
                    added = change["added"],
                    events = sound
                };
            }
            byte[] data = JsonSerializer.SerializeToUtf8Bytes(new { seq = ++sequence, stamp = now, paused = Paused, roster, frame = payload });
            foreach (var peer in peers.Values) peer.Wire.Send(data);
            lastPacket = now;
            lastPaused = Paused;
        }
    }

    private async Task Receive()
    {
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            while (!stop.IsCancellationRequested)
            {
                deadline.CancelAfter(TimeSpan.FromSeconds(15));
                var packet = await server!.Read(MatchWire.MaxFrame, deadline.Token).ConfigureAwait(false);
                if (Interlocked.Add(ref pendingBytes, packet.Length) > 2L * MatchWire.MaxFrame || !inbox.Writer.TryWrite(packet))
                {
                    failure = "O computador ficou para trás na partida. Entre de novo para recuperar o estado atual.";
                    break;
                }
            }
        }
        catch (Exception e) when (MatchWire.NetworkFailure(e))
        {
            if (e is OperationCanceledException && !stop.IsCancellationRequested) failure = "Tempo de resposta do anfitrião esgotado.";
        }
        finally
        {
            server?.Dispose();
            inbox.Writer.TryComplete();
        }
    }

    internal void SendControls(GameInput input)
    {
        if (Role != MatchRole.Guest) return;
        if (!Connected) throw new IOException(failure);
        var sample = ControlSample.Capture(input) with { Echo = echo };
        server!.Send(JsonSerializer.SerializeToUtf8Bytes(sample));
        input.Consume();
    }

    internal async Task Initial(NativeSession session, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        if (!await inbox.Reader.WaitToReadAsync(deadline.Token)) throw new IOException(failure);
        Pump(session);
        if (!synchronized) throw new InvalidDataException("O anfitrião não enviou a cena inicial.");
    }

    internal bool Pump(NativeSession session)
    {
        bool changed = false;
        while (inbox.Reader.TryRead(out var packet))
        {
            Interlocked.Add(ref pendingBytes, -packet.Length);
            var root = JsonNode.Parse(packet)?.AsObject() ?? throw new InvalidDataException("Quadro inválido.");
            var next = root["seq"]!.GetValue<long>();
            if (synchronized && next != sequence + 1) throw new InvalidDataException("Sequência interrompida. Entre de novo na sala.");
            sequence = next;
            echo = root["stamp"]?.GetValue<long>() ?? 0;
            bool pause = root["paused"]!.GetValue<bool>();
            if (pause != Paused)
            {
                Paused = pause;
                session.PauseAudio(pause);
                // A retomada pode chegar sem quadro de física. Descarte o
                // intervalo anterior antes de receber uma nova pose do anfitrião.
                if (!pause) session.ResetMotion();
            }
            guestRoster = root["roster"]!.Deserialize<PlayerLabel[]>() ?? [];
            if (guestRoster.Length is < 1 or > 4 || !guestRoster.Any(p => p.Slot == Slot))
                throw new InvalidDataException("Lista de jogadores inválida.");
            if (root["frame"] is JsonObject data)
            {
                if (!synchronized && data["scene"]?["entities"] == null)
                    throw new InvalidDataException("Estado inicial ausente.");
                session.ApplyReplica(data);
                synchronized = true;
            }
            changed = true;
        }
        if (!Connected && !changed) throw new IOException(failure);
        return changed;
    }
}
