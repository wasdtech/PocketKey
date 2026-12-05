using System;
using System.IO;
using System.Linq;

internal static class UpdatePackageSmoke
{
    private static void Main(string[] args)
    {
        if (args.Length == 5)
        {
            var published = OfflineUpdate.Verify(args[0], args[1], File.ReadAllBytes(args[2]), new Version(0, 6, 1));
            try
            {
                WindowsUpdate.ValidateInstaller(published);
                if (published.Version != new Version(args[4]) ||
                    !File.ReadAllBytes(published.Installer).SequenceEqual(File.ReadAllBytes(args[3])))
                    throw new Exception("Published MSI does not match the release");
            }
            finally { File.Delete(published.Installer); }
            Console.WriteLine("Windows 0.6.1 to " + args[4] + " package and MSI identity verified.");
            return;
        }
        string root = args[0];
        string work = Path.Combine(root, "windows");
        Directory.CreateDirectory(work);
        byte[] certificate = File.ReadAllBytes(Path.Combine(root, "public.cer"));
        foreach (string name in Directory.GetFiles(root, "*.twupdate"))
        {
            bool valid = Path.GetFileName(name) == "valid-windows.twupdate";
            try
            {
                var update = OfflineUpdate.Verify(name, work, certificate, new Version(0, 6, 0));
                if (!valid || update.Version != new Version(0, 7, 0) || File.ReadAllText(update.Installer) != "test-data")
                    throw new Exception("Unexpected acceptance or payload: " + name);
                File.Delete(update.Installer);
            }
            catch (InvalidDataException) { if (valid) throw; }
            if (Directory.GetFiles(work).Length != 0) throw new Exception("Unverified installer was left in staging");
        }
        Console.WriteLine("Windows offline package acceptance and rejection cases OK.");
    }
}
