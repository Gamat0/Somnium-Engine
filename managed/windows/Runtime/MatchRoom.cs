// SPDX-License-Identifier: MIT
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

namespace Somnium.Windows;

internal enum MatchRole { Local, Host, Guest }

// Rede de sala fechada. O anfitrião controla todas as vagas, atribui os números e
// executa o jogo. O convidado não carrega scripts nem o projeto de outra máquina.
internal sealed partial class MatchRoom : IDisposable
{
    private sealed record Hello(int Protocol, string Ticket, string Game, string Name);
    private sealed record Welcome(int Slot, bool Shared, string Error, int Capacity = 4);
    private sealed class Peer(int serial, string name, MatchWire wire)
    {
        internal readonly int Serial = serial;
        internal readonly string Name = name;
        internal readonly MatchWire Wire = wire;
        internal readonly GameInput Input = new();
        internal bool NeedsState = true;
        internal long Updated = Environment.TickCount64;
        internal long Returned = -1;
        internal int Delay = -1;
    }

    private readonly object sync = new();
    private readonly Dictionary<int, Peer> peers = [];
    private readonly CancellationTokenSource stop = new();
    private readonly string owner;
    private int capacity;
    private readonly GameInput[] pads = [new(), new(), new()];
    private TcpListener? listener;
    private X509Certificate2? certificate;
    private int disposed, accepted, serial;
    private string signature = "";
    private bool locked;
    internal bool Locked { get { lock (sync) return locked; } }
    internal int Capacity => capacity;
    internal int Delay(int index)
    {
        lock (sync) return peers.TryGetValue(index, out var peer) ? peer.Delay : -1;
    }
    internal void LockRoom(bool value)
    {
        if (Role != MatchRole.Host) throw new InvalidOperationException("Apenas o anfitrião pode fechar as vagas.");
        lock (sync) locked = value;
    }

    internal void Renew()
    {
        if (Role != MatchRole.Host || Invite == null) throw new InvalidOperationException("Apenas o anfitrião pode renovar o convite.");
        lock (sync) Invite = Invite with { Ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)) };
    }
    private MatchWire? server;
    internal MatchRole Role { get; }
    internal bool Shared { get; private set; }
    internal int Slot { get; private set; }
    internal MatchInvite? Invite { get; private set; }
    internal bool Paused { get; set; }
    internal bool Connected => disposed == 0 && server?.Closed != true;
    internal long SentBytes { get { lock (sync) return server?.Sent ?? peers.Values.Sum(p => p.Wire.Sent); } }
    internal long ReceivedBytes { get { lock (sync) return server?.Received ?? peers.Values.Sum(p => p.Wire.Received); } }

    internal PlayerLabel[] Roster
    {
        get
        {
            if (Role == MatchRole.Guest) return guestRoster;
            if (Role == MatchRole.Local)
                return Enumerable.Range(0, capacity).Select(i => new PlayerLabel(i, i == 0 ? owner : "Jogador " + (i + 1))).ToArray();
            lock (sync)
                return [new(0, owner), .. peers.OrderBy(p => p.Key).Select(p => new PlayerLabel(p.Key, p.Value.Name))];
        }
    }

    private MatchRoom(MatchRole role, string name, bool shared, int count)
    {
        Role = role;
        owner = ValidName(name);
        Shared = shared;
        if (count is < 2 or > 4) throw new ArgumentOutOfRangeException(nameof(count));
        capacity = count;
    }

    private static string ValidName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 24 || name.Any(c =>
            char.IsControl(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.Format))
            throw new ArgumentException("Escolha um nome de 1 a 24 caracteres.");
        return name.Trim();
    }

    // A identidade do arquivo e o enquadramento de edição podem diferir entre
    // cópias. Conteúdo, scripts, recursos, configurações e IDs de cena precisam coincidir.
    internal static string Signature(JsonObject project, string scene, JsonObject? scripts = null)
    {
        var data = project.DeepClone().AsObject();
        foreach (string key in new[] { "id", "name", "updated", "created", "editorTools", "unityImports", "modified", "thumbnail" })
            data.Remove(key);
        if (data["scenes"] is JsonArray scenes)
            foreach (var item in scenes.OfType<JsonObject>()) item.Remove("editorView");
        using var digest = SHA256.Create();
        using (var stream = new CryptoStream(Stream.Null, digest, CryptoStreamMode.Write))
            JsonSerializer.Serialize(stream, new { data, scene, scripts });
        return Convert.ToHexString(digest.Hash!);
    }

    internal static MatchRoom Local(string name, bool shared = false, int count = 2) =>
        new(MatchRole.Local, name, shared, count);

    internal static MatchRoom Listen(IPAddress address, int port, string game, string name, bool shared, int count = 4)
    {
        if (!MatchInvite.IsLocal(address) || (port != 0 && port is < 1024 or > 65535))
            throw new ArgumentException("Escolha um endereço local e uma porta de 1024 a 65535 ou zero para automática.");
        var room = new MatchRoom(MatchRole.Host, name, shared, count) { signature = game };
        try
        {
            room.certificate = MatchWire.Certificate();
            room.listener = new TcpListener(address, port) { ExclusiveAddressUse = true };
            room.listener.Start(8);
            room.Invite = new(address, ((IPEndPoint)room.listener.LocalEndpoint).Port,
                room.certificate.GetCertHashString(HashAlgorithmName.SHA256), Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));
            _ = Task.Run(room.ListenLoop);
            return room;
        }
        catch { room.Dispose(); throw; }
    }

    private async Task ListenLoop()
    {
        while (!stop.IsCancellationRequested)
        {
            TcpClient socket;
            try { socket = await listener!.AcceptTcpClientAsync(stop.Token).ConfigureAwait(false); }
            catch (Exception e) when (MatchWire.NetworkFailure(e)) { break; }
            // Limita inclusive os pedidos que não concluíram a apresentação.
            if (socket.Client.RemoteEndPoint is not IPEndPoint endpoint || !MatchInvite.IsLocal(endpoint.Address) ||
                Volatile.Read(ref accepted) >= 8) { socket.Dispose(); continue; }
            Interlocked.Increment(ref accepted);
            _ = Serve(socket);
        }
    }

    private async Task Serve(TcpClient socket)
    {
        MatchWire? wire = null;
        int slot = -1;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            wire = await MatchWire.Accept(socket, certificate!, timeout.Token).ConfigureAwait(false);
            var hello = JsonSerializer.Deserialize<Hello>(await wire.Read(1024, timeout.Token).ConfigureAwait(false));
            if (hello?.Protocol != MatchWire.Protocol)
                throw new InvalidDataException("Convite inválido.");
            string name = ValidName(hello.Name);
            string error = "A sala está cheia.";
            lock (sync)
            {
                if (stop.IsCancellationRequested) return;
                if (hello.Ticket != Invite!.Ticket) error = "Convite inválido ou substituído. Solicite um novo ao anfitrião.";
                else if (locked) error = "O anfitrião fechou as vagas temporariamente.";
                else if (hello.Game != signature) error = "Use a mesma versão do jogo e a mesma cena do anfitrião.";
                else
                {
                    for (int i = 1; i < capacity; i++)
                        if (!peers.ContainsKey(i))
                        {
                            slot = i;
                            wire.Send(JsonSerializer.SerializeToUtf8Bytes(new Welcome(slot, Shared, "", capacity)));
                            peers.Add(slot, new Peer(++serial, name, wire));
                            break;
                        }
                }
            }
            if (slot < 0)
            {
                await wire.Write(JsonSerializer.SerializeToUtf8Bytes(new Welcome(-1, false, error)), timeout.Token).ConfigureAwait(false);
                return;
            }
            _ = wire.Drain(stop.Token);
            long period = Environment.TickCount64;
            int packets = 0;
            while (!stop.IsCancellationRequested)
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                var bytes = await wire.Read(8192, timeout.Token).ConfigureAwait(false);
                long now = Environment.TickCount64;
                if (now - period >= 1000) { period = now; packets = 0; }
                if (++packets > 180) break;
                var sample = JsonSerializer.Deserialize<ControlSample>(bytes) ?? throw new InvalidDataException();
                sample.Validate();
                lock (sync)
                {
                    if (!peers.TryGetValue(slot, out var peer) || peer.Wire != wire) return;
                    sample.Accumulate(peer.Input);
                    peer.Updated = now;
                    // Inclui o tempo até a próxima amostra no convidado. O dado
                    // serve só para o indicador da sala, nunca para mover o jogo.
                    if (sample.Echo > peer.Returned && sample.Echo > 0 && sample.Echo <= now && now - sample.Echo <= 15000)
                    {
                        peer.Returned = sample.Echo;
                        int elapsed = (int)(now - sample.Echo);
                        peer.Delay = peer.Delay < 0 ? elapsed : (3 * peer.Delay + elapsed + 2) / 4;
                    }
                }
            }
        }
        catch (Exception e) when (MatchWire.NetworkFailure(e)) { }
        finally
        {
            lock (sync)
                if (peers.TryGetValue(slot, out var peer) && peer.Wire == wire) peers.Remove(slot);
            wire?.Dispose();
            socket.Dispose();
            Interlocked.Decrement(ref accepted);
        }
    }

    internal void Disconnect(int slot)
    {
        Peer? peer;
        lock (sync) peers.Remove(slot, out peer);
        peer?.Wire.Dispose();
    }

    internal static async Task<MatchRoom> Join(MatchInvite invite, string game, string name, CancellationToken token = default)
    {
        var room = new MatchRoom(MatchRole.Guest, name, false, 4);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            var wire = room.server = await MatchWire.Connect(invite, timeout.Token).ConfigureAwait(false);
            var hello = new Hello(MatchWire.Protocol, invite.Ticket, game, room.owner);
            await wire.Write(JsonSerializer.SerializeToUtf8Bytes(hello), timeout.Token).ConfigureAwait(false);
            var welcome = JsonSerializer.Deserialize<Welcome>(await wire.Read(1024, timeout.Token).ConfigureAwait(false));
            if (welcome is null || welcome.Slot is < 1 or > 3 || welcome.Capacity is < 2 or > 4 || welcome.Slot >= welcome.Capacity)
                throw new InvalidDataException(welcome?.Error ?? "Convite recusado.");
            room.Slot = welcome.Slot;
            room.capacity = welcome.Capacity;
            room.Shared = welcome.Shared;
            _ = wire.Drain(room.stop.Token);
            _ = Task.Run(room.Receive);
            return room;
        }
        catch { room.Dispose(); throw; }
    }

    internal PartyInput Sample(GameInput source, bool consume, out GameInput effective)
    {
        var first = Role == MatchRole.Local ? MatchInput.Split(source, pads[0]) : source;
        List<SeatInput> seats = [MatchInput.Seat(first, 0, 0, owner)];
        var output = first;
        if (Shared)
        {
            output = new GameInput { Pointer = first.Pointer };
            MatchInput.Merge(output, first);
        }
        if (Role == MatchRole.Host)
        {
            lock (sync)
                foreach (var (slot, peer) in peers.OrderBy(p => p.Key))
                {
                    if (Environment.TickCount64 - peer.Updated > 750) peer.Input.Clear();
                    seats.Add(MatchInput.Seat(peer.Input, slot, peer.Serial, peer.Name));
                    if (Shared) MatchInput.Merge(output, peer.Input);
                    if (consume) peer.Input.Consume();
                    else peer.Input.Clicks.Clear();
                }
        }
        else if (Role == MatchRole.Local)
        {
            for (int i = 1; i < capacity; i++)
            {
                var pad = pads[i - 1];
                pad.PollGamepad((uint)i);
                seats.Add(MatchInput.Seat(pad, i, i, "Jogador " + (i + 1)));
                if (Shared) MatchInput.Merge(output, pad);
                if (consume) pad.Consume();
            }
        }
        effective = output;
        return new(Role == MatchRole.Local ? "local" : "lan", Shared, seats.ToArray());
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        stop.Cancel();
        listener?.Stop();
        server?.Dispose();
        lock (sync)
        {
            foreach (var peer in peers.Values) peer.Wire.Dispose();
            peers.Clear();
        }
        certificate?.Dispose();
        inbox.Writer.TryComplete();
    }
}
