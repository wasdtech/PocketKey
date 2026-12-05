using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class OfflineUpdate
{
    private const int MaximumPackage = 40 * 1024 * 1024;
    private const int MaximumInstaller = 32 * 1024 * 1024;
    internal Version Version { get; private set; }
    internal string Installer { get; private set; }

    internal static OfflineUpdate Verify(string package, string directory, byte[] publicCertificate, Version installed)
    {
        using (var input = File.OpenRead(package))
        {
            if (input.Length > MaximumPackage) throw Invalid("O arquivo de atualização excede o limite.");
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
            {
                if (zip.Entries.Count != 3 || zip.Entries[0].FullName != "manifest.txt" ||
                    zip.Entries[1].FullName != "manifest.sig") throw Invalid("Formato de atualização inválido.");
                byte[] manifest = ReadSmall(zip.Entries[0], 2048);
                byte[] signature = ReadSmall(zip.Entries[1], 384);
                using (var certificate = new X509Certificate2(publicCertificate))
                using (var rsa = certificate.GetRSAPublicKey())
                {
                    if (rsa == null || rsa.KeySize != 3072 || signature.Length != 384 ||
                        !rsa.VerifyData(manifest, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                        throw Invalid("A assinatura do pacote não é válida.");
                }

                var fields = Regex.Match(Encoding.ASCII.GetString(manifest),
                    @"\Aformat=1\nproduct=tecladowifi\nplatform=(windows|android)\nversion=([0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,5})\ncode=([1-9][0-9]{0,8})\nsize=([1-9][0-9]{0,7})\nsha256=([0-9a-f]{64})\n\z");
                if (!fields.Success || fields.Groups[1].Value != "windows") throw Invalid("Este pacote não é para Windows.");
                var version = new Version(fields.Groups[2].Value);
                if (version <= new Version(installed.Major, installed.Minor, Math.Max(0, installed.Build)))
                    throw Invalid("O pacote precisa ser mais novo que a versão instalada.");
                int size = int.Parse(fields.Groups[4].Value, CultureInfo.InvariantCulture);
                var payload = zip.Entries[2];
                if (payload.FullName != "installer.msi" || payload.Length != size || size > MaximumInstaller)
                    throw Invalid("O tamanho ou o tipo do instalador não confere.");

                Directory.CreateDirectory(directory);
                string output = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".msi");
                try
                {
                    using (var source = payload.Open())
                    using (var target = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        CopyBounded(source, target, size);
                    using (var file = File.OpenRead(output))
                    using (var sha = SHA256.Create())
                    {
                        string actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
                        if (file.Length != size || actual != fields.Groups[5].Value)
                            throw Invalid("O instalador foi alterado ou está incompleto.");
                    }
                    return new OfflineUpdate { Version = version, Installer = output };
                }
                catch { File.Delete(output); throw; }
            }
        }
    }

    private static byte[] ReadSmall(ZipArchiveEntry entry, int maximum)
    {
        if (entry.Length <= 0 || entry.Length > maximum) throw Invalid("Metadados de atualização inválidos.");
        using (var source = entry.Open())
        using (var result = new MemoryStream())
        {
            CopyBounded(source, result, maximum);
            return result.ToArray();
        }
    }

    private static void CopyBounded(Stream input, Stream output, int maximum)
    {
        var buffer = new byte[8192];
        int total = 0;
        for (int count; (count = input.Read(buffer, 0, buffer.Length)) > 0;)
        {
            total += count;
            if (total > maximum) throw Invalid("O conteúdo excede o tamanho permitido.");
            output.Write(buffer, 0, count);
        }
    }

    private static InvalidDataException Invalid(string message) { return new InvalidDataException(message); }
}
