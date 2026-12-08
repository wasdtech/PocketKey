using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

internal sealed class PairingStore
{
    private readonly string directory;

    internal PairingStore(string directory) { this.directory = directory; }
    internal bool HasPhone { get { return File.Exists(Path.Combine(directory, "phone.dat")); } }

    internal IPAddress ReadAddress()
    {
        byte[] value = Read("address.dat");
        IPAddress address;
        return value != null && IPAddress.TryParse(Encoding.ASCII.GetString(value), out address) ? address : null;
    }

    internal void SaveAddress(IPAddress address) { Write("address.dat", Encoding.ASCII.GetBytes(address.ToString())); }

    internal X509Certificate2 OpenIdentity()
    {
        const string name = "identity.dat";
        byte[] saved;
        // Uma identidade que o DPAPI não abre mais (senha redefinida por um administrador, perfil migrado,
        // arquivo corrompido) é tratada como ausente: uma nova é criada e o celular precisa parear de novo.
        try { saved = Read(name); }
        catch (CryptographicException) { saved = null; }
        if (saved != null)
        {
            X509Certificate2 certificate = null;
            try { certificate = Import(saved); }
            catch (CryptographicException) { }
            finally { Array.Clear(saved, 0, saved.Length); }
            if (certificate != null)
            {
                if (certificate.NotAfter > DateTime.Now && certificate.HasPrivateKey) return certificate;
                certificate.Dispose();
            }
        }

        using (var rsa = RSA.Create(2048))
        {
            var request = new CertificateRequest("CN=Teclado Wi-Fi", rsa,
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using (var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(3)))
            {
                byte[] bundle = certificate.Export(X509ContentType.Pkcs12, "");
                try
                {
                    Revoke();
                    Write(name, bundle);
                    return Import(bundle);
                }
                finally { Array.Clear(bundle, 0, bundle.Length); }
            }
        }
    }

    private static X509Certificate2 Import(byte[] bundle)
    {
        // Schannel opens the key through the current Windows user's key store.
        return new X509Certificate2(bundle, "", X509KeyStorageFlags.UserKeySet);
    }

    internal void Remember(byte[] credential) { Write("phone.dat", Digest(credential)); }

    internal bool Accepts(byte[] credential)
    {
        byte[] expected = Read("phone.dat");
        return expected != null && Matches(expected, Digest(credential));
    }

    internal void Revoke()
    {
        try { File.Delete(Path.Combine(directory, "phone.dat")); }
        catch (DirectoryNotFoundException) { }
    }

    internal static byte[] Digest(byte[] data)
    {
        using (var sha = SHA256.Create()) return sha.ComputeHash(data);
    }

    internal static bool Matches(byte[] first, byte[] second)
    {
        if (first.Length != second.Length) return false;
        int difference = 0;
        for (int i = 0; i < first.Length; i++) difference |= first[i] ^ second[i];
        return difference == 0;
    }

    private byte[] Read(string name)
    {
        try
        {
            return ProtectedData.Unprotect(File.ReadAllBytes(Path.Combine(directory, name)),
                Encoding.UTF8.GetBytes("TecladoWiFi/" + name), DataProtectionScope.CurrentUser);
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private void Write(string name, byte[] value)
    {
        Directory.CreateDirectory(directory);
        string destination = Path.Combine(directory, name);
        string staging = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(staging, ProtectedData.Protect(value,
                Encoding.UTF8.GetBytes("TecladoWiFi/" + name), DataProtectionScope.CurrentUser));
            if (File.Exists(destination)) File.Replace(staging, destination, null);
            else File.Move(staging, destination);
        }
        finally { File.Delete(staging); }
    }
}
