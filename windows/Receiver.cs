using System;
using System.IO;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

internal sealed class Receiver : IDisposable
{
    internal const int Port = 39483;
    // Prazo para o TLS e a autenticação. Curto porque o laço atende uma conexão por vez: um par que abre o
    // socket e não fala segura a vaga do celular legítimo por esse tempo.
    private const int PairingTimeoutMs = 3000;
    private const int FrameTimeoutMs = 8000;
    private const int MaximumPayloadBytes = 16384;
    private const byte ShortcutAction = 4;
    private readonly object gate = new object();
    // SendInput pode levar tempo com payloads grandes; roda fora de gate para não travar a UI, que consulta o convite.
    private readonly object inputLock = new object();
    private readonly TcpListener listener;
    private readonly X509Certificate2 certificate;
    private readonly PairingStore store;
    private readonly long invitationLifetime;
    private byte[] invitation;
    private long invitationDeadline;
    private TcpClient active;
    private volatile bool disposed;

    internal Receiver(IPAddress address, PairingStore store, TimeSpan? invitationLifetime = null)
    {
        this.store = store;
        this.invitationLifetime = (long)((invitationLifetime ?? TimeSpan.FromMinutes(5)).TotalSeconds * Stopwatch.Frequency);
        certificate = store.OpenIdentity();
        listener = new TcpListener(address, Port);
        listener.Server.ExclusiveAddressUse = true;
        try { listener.Start(4); }
        catch { certificate.Dispose(); throw; }
    }

    internal bool HasInvitation
    {
        get { lock (gate) return invitation != null && Stopwatch.GetTimestamp() < invitationDeadline; }
    }

    /// <summary>Time left on the current invitation, or zero when there is none.</summary>
    internal TimeSpan InvitationRemaining
    {
        get
        {
            lock (gate)
            {
                if (invitation == null) return TimeSpan.Zero;
                long ticks = invitationDeadline - Stopwatch.GetTimestamp();
                return ticks <= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds((double)ticks / Stopwatch.Frequency);
            }
        }
    }

    internal void CancelInvitation()
    {
        lock (gate) invitation = null;
    }

    internal string IssueInvitation()
    {
        lock (gate)
        {
            if (disposed) throw new ObjectDisposedException("Receiver");
            invitation = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(invitation);
            invitationDeadline = Stopwatch.GetTimestamp() + invitationLifetime;
            return "twifi2|" + ((IPEndPoint)listener.LocalEndpoint).Address + "|" + Port + "|" +
                Convert.ToBase64String(invitation) + "|" + Convert.ToBase64String(PairingStore.Digest(certificate.RawData));
        }
    }

    internal static IPAddress[] LocalAddresses()
    {
        var addresses = new System.Collections.Generic.List<IPAddress>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
                (adapter.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 &&
                 adapter.NetworkInterfaceType != NetworkInterfaceType.Ethernet)) continue;
            var properties = adapter.GetIPProperties();
            foreach (var item in properties.UnicastAddresses)
            {
                if (item.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                byte[] bytes = item.Address.GetAddressBytes();
                if (bytes[0] == 169 && bytes[1] == 254) continue;
                if (properties.GatewayAddresses.Count > 0) addresses.Insert(0, item.Address);
                else addresses.Add(item.Address);
            }
        }
        return addresses.ToArray();
    }

    /// <param name="failed">Chamado se o laço parar sem Dispose, para a UI não continuar dizendo que espera conexão.</param>
    internal void Run(Action<string> status, Func<byte, string, bool> type, Func<string, bool> approve, Action failed = null)
    {
        var utf8 = new UTF8Encoding(false, true);
        try
        {
            while (true)
            {
                using (var client = listener.AcceptTcpClient())
                {
                    lock (gate)
                    {
                        if (disposed) return;
                        active = client;
                    }
                    bool paired = false;
                    try
                    {
                        client.NoDelay = true;
                        client.SendTimeout = PairingTimeoutMs;
                        using (var stream = new SslStream(client.GetStream()))
                        {
                            var request = BeforeDeadline(client, PairingTimeoutMs, () => ReadAuthentication(stream));
                            if (!Authorize(client, request, approve)) { stream.WriteByte(0); continue; }
                            stream.WriteByte(1);
                            paired = true;
                            status("Celular conectado. Abra um campo de texto no PC.");
                            while (true)
                            {
                                var frame = BeforeDeadline(client, FrameTimeoutMs, () => ReadFrame(stream, request.SupportsShortcuts));
                                if (frame == null) break;
                                string content = utf8.GetString(frame.Item2);
                                if (frame.Item1 == ShortcutAction && !Keyboard.IsShortcut(content)) break;
                                bool delivered;
                                lock (inputLock)
                                {
                                    if (disposed) return;
                                    delivered = frame.Item1 == 3 || type(frame.Item1, content);
                                }
                                stream.WriteByte(delivered ? (byte)1 : (byte)0);
                            }
                        }
                    }
                    catch (IOException) { }
                    catch (AuthenticationException) { }
                    catch (SocketException) { }
                    catch (DecoderFallbackException) { }
                    catch (ObjectDisposedException) { }
                    catch (UnauthorizedAccessException) { status("Não foi possível acessar o pareamento salvo."); }
                    catch (CryptographicException) { status("Não foi possível acessar o pareamento salvo."); }
                    catch (System.ComponentModel.Win32Exception)
                    {
                        status("Falha ao abrir a sessão segura. Gere outro QR code e tente novamente.");
                    }
                    catch (Exception error)
                    {
                        // Um erro inesperado numa conexão não pode derrubar o processo nem parar o receptor.
                        Debug.WriteLine(error);
                    }
                    finally
                    {
                        lock (gate) active = null;
                        if (paired) status("Celular desconectado. Reconecte pelo Android.");
                    }
                }
            }
        }
        catch (Exception error) { Debug.WriteLine(error); }
        finally
        {
            certificate.Dispose();
            if (!disposed && failed != null) failed();
        }
    }

    private sealed class AuthenticationRequest
    {
        internal byte[] Invitation;
        internal byte[] Credential = new byte[32];
        internal bool SupportsShortcuts;
    }

    private AuthenticationRequest ReadAuthentication(SslStream stream)
    {
        stream.AuthenticateAsServer(certificate, false, SslProtocols.Tls12, false);
        int mode = stream.ReadByte();
        bool supportsShortcuts = mode == 0;
        if (supportsShortcuts)
        {
            stream.WriteByte(2);
            mode = stream.ReadByte();
            if (mode == 3)
            {
                stream.WriteByte(3);
                mode = stream.ReadByte();
            }
        }
        if (mode != 1 && mode != 2) return null;
        var request = new AuthenticationRequest { SupportsShortcuts = supportsShortcuts };
        if (mode == 1)
        {
            request.Invitation = new byte[32];
            if (!ReadAll(stream, request.Invitation)) return null;
        }
        return ReadAll(stream, request.Credential) ? request : null;
    }

    private bool Authorize(TcpClient client, AuthenticationRequest request, Func<string, bool> approve)
    {
        if (request == null) return false;
        try
        {
            lock (gate)
            {
                if (disposed) return false;
                if (request.Invitation == null) return store.Accepts(request.Credential);
                if (!ValidInvitation(request.Invitation)) return false;
            }
            byte[] digest = PairingStore.Digest(request.Credential);
            string code = ((((int)digest[0] << 8) | digest[1]) % 10000).ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
            bool accepted = approve(code);
            lock (gate)
            {
                if (disposed || !ValidInvitation(request.Invitation)) return false;
                invitation = null;
                if (!accepted) return false;
                // Enquanto espera a resposta o celular não envia nada. Se o socket ficou legível, ele desistiu
                // (cancelou, saiu da rede ou fechou o app): gravar agora revogaria o celular já autorizado.
                if (client.Client.Poll(0, SelectMode.SelectRead)) return false;
                store.Remember(request.Credential);
                return true;
            }
        }
        finally { Array.Clear(request.Credential, 0, request.Credential.Length); }
    }

    private bool ValidInvitation(byte[] supplied)
    {
        return invitation != null && Stopwatch.GetTimestamp() < invitationDeadline && PairingStore.Matches(invitation, supplied);
    }

    private static Tuple<byte, byte[]> ReadFrame(Stream stream, bool supportsShortcuts)
    {
        var header = new byte[3];
        if (!ReadAll(stream, header)) return null;
        byte action = header[0];
        int size = (header[1] << 8) | header[2];
        if (action == ShortcutAction)
        {
            if (!supportsShortcuts || size == 0 || size > 16) return null;
        }
        else if (action > 3 || size > MaximumPayloadBytes || (action != 0 && size != 0)) return null;
        var payload = new byte[size];
        return ReadAll(stream, payload) ? Tuple.Create(action, payload) : null;
    }

    private static T BeforeDeadline<T>(TcpClient client, int milliseconds, Func<T> read)
    {
        int finished = 0;
        using (var deadline = new Timer(_ =>
        {
            if (Interlocked.Exchange(ref finished, 1) == 0) client.Close();
        }, null, milliseconds, Timeout.Infinite))
        {
            try { return read(); }
            finally { Interlocked.Exchange(ref finished, 1); }
        }
    }

    private static bool ReadAll(Stream stream, byte[] data)
    {
        int offset = 0;
        while (offset < data.Length)
        {
            int count = stream.Read(data, offset, data.Length - offset);
            if (count == 0) return false;
            offset += count;
        }
        return true;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            invitation = null;
            listener.Stop();
            if (active != null) active.Close();
        }
    }
}
