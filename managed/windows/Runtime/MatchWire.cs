// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading.Channels;

namespace Somnium.Windows;

// Um convite autoriza a entrada em uma sala. Não é persistido nem registrado nos logs.
internal sealed record MatchInvite(IPAddress Address, int Port, string Pin, string Ticket)
{
    public override string ToString() => $"somnium://{Address}:{Port}/{Pin}/{Ticket}";

    internal static bool IsLocal(IPAddress ip)
    {
        if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] is 10 or 127 || (b[0] == 192 && b[1] == 168) ||
            (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 169 && b[1] == 254);
    }

    internal static IPAddress[] Addresses()
    {
        var addresses = new List<IPAddress> { IPAddress.Loopback };
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up) continue;
            foreach (var item in adapter.GetIPProperties().UnicastAddresses)
                if (IsLocal(item.Address) && !addresses.Contains(item.Address)) addresses.Add(item.Address);
        }
        return addresses.ToArray();
    }

    internal static MatchInvite Parse(string text)
    {
        text = text.Trim();
        if (text.Length <= 180 && text.StartsWith("somnium://", StringComparison.OrdinalIgnoreCase) &&
            text[10..].Split('/') is [string endpoint, string pin, string ticket] &&
            IPEndPoint.TryParse(endpoint, out var host) && host.Port is >= 1024 and <= 65535 && IsLocal(host.Address) &&
            pin.Length == 64 && ticket.Length == 32 && pin.All(Uri.IsHexDigit) && ticket.All(Uri.IsHexDigit))
            return new(host.Address, host.Port, pin.ToUpperInvariant(), ticket.ToUpperInvariant());
        throw new FormatException("Use o convite completo de uma sala da sua rede local.");
    }
}

internal sealed class MatchWire(TcpClient socket, SslStream stream) : IDisposable
{
    internal const int Protocol = 1;
    internal const int MaxFrame = 8 * 1024 * 1024;
    private readonly Channel<byte[]> queue = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(60)
    { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    private long pending, sent, received;
    private int closed;
    internal long Sent => Interlocked.Read(ref sent);
    internal long Received => Interlocked.Read(ref received);
    internal bool Closed => Volatile.Read(ref closed) != 0;

    internal static X509Certificate2 Certificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Somnium", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(2));
        // O Schannel precisa de uma chave associada ao certificado. Nenhum arquivo ou
        // certificado é adicionado às autoridades confiáveis do usuário.
        var pfx = certificate.Export(X509ContentType.Pfx);
        try { return X509CertificateLoader.LoadPkcs12(pfx, null); }
        finally { CryptographicOperations.ZeroMemory(pfx); }
    }

    internal static async Task<MatchWire> Accept(TcpClient socket, X509Certificate2 cert, CancellationToken token)
    {
        socket.NoDelay = true;
        var stream = new SslStream(socket.GetStream(), false);
        try
        {
            await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = cert,
                AllowRenegotiation = false
            }, token).ConfigureAwait(false);
            return new(socket, stream);
        }
        catch { stream.Dispose(); throw; }
    }

    internal static async Task<MatchWire> Connect(MatchInvite invite, CancellationToken token)
    {
        var socket = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(invite.Address, invite.Port, token).ConfigureAwait(false);
            var stream = new SslStream(socket.GetStream(), false);
            try
            {
                await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
                {
                    TargetHost = "Somnium",
                    AllowRenegotiation = false,
                    RemoteCertificateValidationCallback = (_, cert, _, _) =>
                        cert != null && cert.GetCertHashString(HashAlgorithmName.SHA256) == invite.Pin
                }, token).ConfigureAwait(false);
                return new(socket, stream);
            }
            catch { stream.Dispose(); throw; }
        }
        catch { socket.Dispose(); throw; }
    }

    internal async Task Write(byte[] payload, CancellationToken token)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, payload.Length);
        await stream.WriteAsync(header, token).ConfigureAwait(false);
        await stream.WriteAsync(payload, token).ConfigureAwait(false);
        Interlocked.Add(ref sent, payload.Length + 4);
    }

    internal async Task<byte[]> Read(int limit, CancellationToken token)
    {
        var header = new byte[4];
        await stream.ReadExactlyAsync(header, token).ConfigureAwait(false);
        int n = BinaryPrimitives.ReadInt32BigEndian(header);
        if (n < 2 || n > limit) throw new InvalidDataException("Pacote de rede fora dos limites da sala.");
        var bytes = new byte[n];
        await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
        Interlocked.Add(ref received, n + 4);
        return bytes;
    }

    // A simulação nunca espera o envio. Um cliente lento precisa reconectar
    // em vez de receber uma sequência de deltas incompleta.
    internal void Send(byte[] bytes)
    {
        if (Closed) return;
        if (bytes.Length > MaxFrame || Interlocked.Add(ref pending, bytes.Length) > MaxFrame * 2 ||
            !queue.Writer.TryWrite(bytes)) Dispose();
    }

    internal async Task Drain(CancellationToken token)
    {
        try
        {
            await foreach (var payload in queue.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(TimeSpan.FromSeconds(8));
                await Write(payload, deadline.Token).ConfigureAwait(false);
                Interlocked.Add(ref pending, -payload.Length);
            }
        }
        catch (Exception ex) when (NetworkFailure(ex)) { }
        finally { Dispose(); }
    }

    internal static bool NetworkFailure(Exception ex) => ex is OperationCanceledException or IOException or SocketException
        or ObjectDisposedException or System.Security.Authentication.AuthenticationException or JsonException
        or InvalidDataException or InvalidOperationException or ArgumentException or CryptographicException;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref closed, 1) != 0) return;
        queue.Writer.TryComplete();
        socket.Dispose();
        stream.Dispose();
    }
}
