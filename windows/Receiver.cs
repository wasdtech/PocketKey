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
    // Prazo para o TLS e a autenticação. Cada conexão negocia na própria thread, então um par que abre o socket
    // e não fala não segura mais o celular legítimo; o prazo só limita quanto tempo ele ocupa uma das vagas.
    private const int PairingTimeoutMs = 3000;
    private const int FrameTimeoutMs = 8000;
    private const int MaximumPayloadBytes = 16384;
    // Conexões ainda negociando ao mesmo tempo. Além disso o socket é fechado na hora, sem ler nada.
    private const int MaximumHandshakes = 4;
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
    // Sessão autenticada atual. Uma nova autenticação substitui a anterior: só um celular tem a credencial, então
    // a conexão nova é ele de volta (outra rede, app reaberto) e a antiga é um socket morto que ainda não expirou.
    private TcpClient active;
    private readonly System.Collections.Generic.HashSet<TcpClient> open = new System.Collections.Generic.HashSet<TcpClient>();
    private int handshakes;
    private bool approving;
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
        var ranked = new System.Collections.Generic.List<Tuple<int, int>>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
                (adapter.NetworkInterfaceType != NetworkInterfaceType.Wireless80211 &&
                 adapter.NetworkInterfaceType != NetworkInterfaceType.Ethernet)) continue;
            var properties = adapter.GetIPProperties();
            foreach (var item in properties.UnicastAddresses)
            {
                if (item.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                int rank = Rank(item.Address.GetAddressBytes(), properties.GatewayAddresses.Count > 0);
                if (rank < 0) continue;
                ranked.Add(Tuple.Create(rank, addresses.Count));
                addresses.Add(item.Address);
            }
        }
        ranked.Sort();
        return ranked.ConvertAll(entry => addresses[entry.Item2]).ToArray();
    }

    /// <summary>
    /// O Android só aceita endereços de rede local (10/8, 172.16/12, 192.168/16) e de VPN pessoal (100.64/10).
    /// VPNs como a Radmin se apresentam como placa Ethernet com gateway e endereço público (26.x), e antes ficavam em
    /// primeiro lugar: o PC escutava num endereço que o celular recusa. Menor número vem primeiro; -1 fica de fora.
    /// </summary>
    internal static int Rank(byte[] bytes, bool hasGateway)
    {
        bool local = bytes[0] == 10 || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
            (bytes[0] == 192 && bytes[1] == 168);
        if (local) return hasGateway ? 0 : 1;
        if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) return 2;
        return -1;
    }

    /// <param name="status">Recebe a chave da mensagem nas tabelas de Strings; a interface mostra no idioma escolhido.</param>
    /// <param name="type">Digita o quadro e devolve <see cref="Keyboard.Delivered"/>, <see cref="Keyboard.Refused"/>, <see cref="Keyboard.BlockedByElevatedWindow"/> ou <see cref="Keyboard.WindowsLocked"/>.</param>
    /// <param name="failed">Chamado se o laço parar sem Dispose, para a UI não continuar dizendo que espera conexão.</param>
    internal void Run(Action<string> status, Func<byte, string, byte> type, Func<string, bool> approve, Action failed = null)
    {
        try
        {
            while (true)
            {
                var client = listener.AcceptTcpClient();
                lock (gate)
                {
                    if (disposed) { client.Close(); return; }
                    if (handshakes >= MaximumHandshakes) { client.Close(); continue; }
                    handshakes++;
                    open.Add(client);
                }
                var worker = new Thread(() => Serve(client, status, type, approve)) { IsBackground = true, Name = "PocketKey connection" };
                worker.Start();
            }
        }
        catch (Exception error) { Debug.WriteLine(error); }
        finally
        {
            if (!disposed && failed != null) failed();
        }
    }

    private void Serve(TcpClient client, Action<string> status, Func<byte, string, byte> type, Func<string, bool> approve)
    {
        var utf8 = new UTF8Encoding(false, true);
        bool negotiating = true, paired = false;
        try
        {
            client.NoDelay = true;
            client.SendTimeout = PairingTimeoutMs;
            using (var stream = new SslStream(client.GetStream()))
            {
                var request = BeforeDeadline(client, PairingTimeoutMs, () => ReadAuthentication(stream));
                if (!Authorize(client, request, approve)) { stream.WriteByte(0); return; }
                TcpClient replaced;
                lock (gate)
                {
                    if (disposed) return;
                    replaced = active;
                    active = client;
                    handshakes--;
                    negotiating = false;
                }
                if (replaced != null) replaced.Close();
                stream.WriteByte(1);
                paired = true;
                status("ReceiverConnected");
                while (true)
                {
                    var frame = BeforeDeadline(client, FrameTimeoutMs, () => ReadFrame(stream, request.SupportsShortcuts));
                    if (frame == null) break;
                    string content = utf8.GetString(frame.Item2);
                    if (frame.Item1 == ShortcutAction && !Keyboard.IsShortcut(content)) break;
                    byte reply;
                    lock (inputLock)
                    {
                        // Uma sessão substituída não digita mais, mesmo que um quadro já estivesse a caminho.
                        lock (gate) if (disposed || active != client) return;
                        reply = frame.Item1 == 3 ? Keyboard.Delivered : type(frame.Item1, content);
                    }
                    stream.WriteByte(reply);
                }
            }
        }
        catch (IOException) { }
        catch (AuthenticationException) { }
        catch (SocketException) { }
        catch (DecoderFallbackException) { }
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
        catch (UnauthorizedAccessException) { status("ReceiverPairingUnavailable"); }
        catch (CryptographicException) { status("ReceiverPairingUnavailable"); }
        catch (System.ComponentModel.Win32Exception)
        {
            status("ReceiverSecureSessionFailed");
        }
        catch (Exception error)
        {
            // Um erro inesperado numa conexão não pode derrubar o processo nem parar o receptor.
            Debug.WriteLine(error);
        }
        finally
        {
            bool current;
            lock (gate)
            {
                if (negotiating) handshakes--;
                open.Remove(client);
                current = active == client;
                if (current) active = null;
            }
            client.Close();
            // Substituída por uma conexão nova do mesmo celular: avisar "desconectado" desmentiria a nova sessão.
            if (paired && current && !disposed) status("ReceiverDisconnected");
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
                // Uma confirmação por vez: o convite autoriza um único celular, e a janela mostra um código só.
                if (approving || !ValidInvitation(request.Invitation)) return false;
                approving = true;
            }
            bool accepted;
            try
            {
                byte[] digest = PairingStore.Digest(request.Credential);
                string code = ((((int)digest[0] << 8) | digest[1]) % 10000).ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
                accepted = approve(code);
            }
            finally { lock (gate) approving = false; }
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
            foreach (var client in open) client.Close();
            open.Clear();
            active = null;
        }
        // As conexões acabaram de ser fechadas; uma negociação que ainda use o certificado falha e é descartada.
        certificate.Dispose();
    }
}
