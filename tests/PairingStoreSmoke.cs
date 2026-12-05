using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;

internal static class PairingStoreSmoke
{
    private static void Main(string[] args)
    {
        string directory = args[0];
        var store = new PairingStore(directory);
        byte[] fingerprint;
        using (var certificate = store.OpenIdentity()) fingerprint = certificate.GetCertHash();
        store.SaveAddress(IPAddress.Loopback);
        byte[] token = Enumerable.Repeat((byte)107, 32).ToArray();
        byte[] wrong = new byte[32];
        if (store.Accepts(token)) throw new Exception("Unpaired device accepted");
        store.Remember(token);
        var restarted = new PairingStore(directory);
        if (!IPAddress.Loopback.Equals(restarted.ReadAddress())) throw new Exception("Binding did not persist");
        using (var reopened = restarted.OpenIdentity())
            if (!fingerprint.SequenceEqual(reopened.GetCertHash()) || !reopened.HasPrivateKey)
                throw new Exception("Identity did not persist");
        if (!restarted.Accepts(token) || restarted.Accepts(wrong)) throw new Exception("Incorrect credential check");
        if (File.ReadAllBytes(Path.Combine(directory, "phone.dat")).SequenceEqual(token))
            throw new Exception("Raw credential stored");
        restarted.Revoke();
        if (new PairingStore(directory).Accepts(token)) throw new Exception("Revoked device accepted");
        Console.WriteLine("Identidade persistente, credencial protegida e revogação OK.");
    }
}
