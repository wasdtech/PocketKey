using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using QRCoder;

internal static class SmokeServer
{
    [STAThread]
    private static void Main(string[] args)
    {
        string run = args[0];
        var store = new PairingStore(Path.Combine(run, "profile"));
        using (var receiver = new Receiver(IPAddress.Loopback, store))
        {
            WriteQr(run, "cancelled", receiver.IssueInvitation());
            receiver.CancelInvitation();
            WriteQr(run, "declined", receiver.IssueInvitation());
            var server = Start(receiver, code =>
            {
                string confirmation = Path.Combine(run, "confirm.txt");
                return File.Exists(confirmation) && File.ReadAllText(confirmation) == code;
            });
            if (WaitFor(run, "new-invite"))
            {
                WriteQr(run, "pair", receiver.IssueInvitation());
                WaitFor(run, "restart");
            }
            Stop(receiver, server);
        }
        if (!File.Exists(Path.Combine(run, "stop.txt"))) TestLegacyFallback(run, store);
        using (var second = new Receiver(IPAddress.Loopback, new PairingStore(Path.Combine(run, "profile")), TimeSpan.FromMilliseconds(50)))
        {
            string expired = second.IssueInvitation();
            Thread.Sleep(100);
            var server = Start(second, code => true);
            WriteQr(run, "expired", expired);
            WaitFor(run, "revoke");
            Stop(second, server);
        }
        store.Revoke();
        using (var third = new Receiver(IPAddress.Loopback, store))
        {
            var server = Start(third, code => false);
            File.WriteAllText(Path.Combine(run, "revoked"), "");
            WaitFor(run, "stop.txt");
            Stop(third, server);
        }
        Console.WriteLine("RESTART OK");
    }

    private static void TestLegacyFallback(string run, PairingStore store)
    {
        var listener = new TcpListener(IPAddress.Loopback, Receiver.Port);
        using (var certificate = store.OpenIdentity())
        {
            listener.Start();
            File.WriteAllText(Path.Combine(run, "legacy"), "");
            try
            {
                // A minimal 0.3 peer sends 0 for mode 0, and accepts the old mode 2 on a new TLS channel.
                for (int i = 0; i < 2; i++)
                {
                    for (int wait = 0; !listener.Pending(); wait++)
                    {
                        if (wait >= 140 || File.Exists(Path.Combine(run, "stop.txt"))) throw new Exception("Missing legacy test connection");
                        Thread.Sleep(50);
                    }
                    using (var client = listener.AcceptTcpClient())
                    {
                        client.ReceiveTimeout = 4000;
                        using (var stream = new SslStream(client.GetStream()))
                        {
                            stream.AuthenticateAsServer(certificate, false, SslProtocols.Tls12, false);
                            int mode = stream.ReadByte();
                            if (i == 0)
                            {
                                if (mode != 0) throw new Exception("Capability probe missing");
                                stream.WriteByte(0);
                            }
                            else
                            {
                                if (mode != 2) throw new Exception("Expected original reconnect mode");
                                var credential = new byte[32];
                                for (int offset = 0; offset < credential.Length;)
                                {
                                    int count = stream.Read(credential, offset, credential.Length - offset);
                                    if (count == 0) throw new EndOfStreamException();
                                    offset += count;
                                }
                                if (!store.Accepts(credential)) throw new Exception("Reconnect credential changed");
                                stream.WriteByte(1);
                                if (stream.ReadByte() != 3 || stream.ReadByte() != 0 || stream.ReadByte() != 0)
                                    throw new Exception("Expected legacy heartbeat");
                                stream.WriteByte(1);
                            }
                        }
                    }
                }
            }
            finally { listener.Stop(); }
        }
        Console.WriteLine("LEGACY FALLBACK OK");
    }

    private static void WriteQr(string run, string name, string text)
    {
        string path = Path.Combine(run, name + ".png");
        using (var generator = new QRCodeGenerator())
        using (var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M))
        using (var qr = new QRCode(data))
        using (var bitmap = qr.GetGraphic(8)) bitmap.Save(path + ".tmp", System.Drawing.Imaging.ImageFormat.Png);
        File.Move(path + ".tmp", path);
    }

    private static Thread Start(Receiver receiver, Func<string, bool> approve)
    {
        var thread = new Thread(() => receiver.Run(Console.WriteLine, (action, text) =>
        {
            Console.WriteLine(action + ":" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text)));
            return text == "RECUSE" ? Keyboard.Refused : text == "ADMIN" ? Keyboard.BlockedByElevatedWindow : text == "BLOQUEADO" ? Keyboard.WindowsLocked : Keyboard.Delivered;
        }, approve)) { IsBackground = true };
        thread.Start();
        return thread;
    }

    private static void Stop(Receiver receiver, Thread thread)
    {
        receiver.Dispose();
        if (!thread.Join(5000)) throw new Exception("shutdown timed out");
    }

    private static bool WaitFor(string run, string signal)
    {
        for (int attempt = 0; attempt < 1200; attempt++)
        {
            if (File.Exists(Path.Combine(run, signal))) return true;
            if (File.Exists(Path.Combine(run, "stop.txt"))) return false;
            Thread.Sleep(50);
        }
        throw new Exception("Waiting for " + signal);
    }
}
