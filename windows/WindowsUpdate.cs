using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

// As mensagens de InvalidDataException são chaves das tabelas de Strings, traduzidas pela interface.
internal static class WindowsUpdate
{
    private const string ReleaseRoot = "https://github.com/wasdtech/PocketKey/releases/";

    private static void Download(string url, Stream target, int limit)
    {
        // Built without TargetFrameworkAttribute, the runtime may keep legacy TLS defaults; GitHub requires TLS 1.2.
        System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
        var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
        request.UserAgent = "PocketKey";
        request.Timeout = request.ReadWriteTimeout = 15000;
        using (var response = request.GetResponse())
        using (var stream = response.GetResponseStream())
        {
            if (response.ResponseUri.Scheme != "https") throw new InvalidDataException("UpdateInsecureDownload");
            byte[] buffer = new byte[8192];
            int count;
            while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                limit -= count;
                if (limit < 0) throw new InvalidDataException("UpdateDownloadTooLarge");
                target.Write(buffer, 0, count);
            }
        }
    }

    internal static Version Latest()
    {
        using (var data = new MemoryStream())
        {
            Download(ReleaseRoot + "latest/download/version.txt", data, 64);
            string value = Encoding.ASCII.GetString(data.ToArray()).Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(value, @"^[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,5}$"))
                throw new InvalidDataException("UpdateInvalidPublishedVersion");
            return new Version(value);
        }
    }

    internal static OfflineUpdate DownloadVerified(Version version)
    {
        string temp = Path.GetTempFileName();
        try
        {
            using (var output = File.Create(temp))
                Download(ReleaseRoot + "download/v" + version + "/PocketKey-Windows-" + version + ".twupdate", output, 40 * 1024 * 1024);
            var update = Verify(temp);
            if (update.Version == version) return update;
            File.Delete(update.Installer);
            throw new InvalidDataException("UpdateVersionMismatch");
        }
        finally { File.Delete(temp); }
    }
    private const string ProductUpgradeCode = "{60F8B419-D03B-4A1C-A458-82D8335C06D3}";

    internal static Version InstalledVersion
    {
        get { return new Version(FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location).FileVersion); }
    }

    private static string UpdatesDirectory
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TecladoWiFi", "Updates"); }
    }

    // Installers handed to msiexec stay behind; Windows Installer keeps its own cached copy.
    internal static void RemoveStaleInstallers()
    {
        string[] files;
        try { files = Directory.GetFiles(UpdatesDirectory, "*.msi"); }
        catch (IOException) { return; }
        catch (UnauthorizedAccessException) { return; }
        foreach (string file in files)
        {
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal static OfflineUpdate Verify(string path)
    {
        var assembly = Assembly.GetExecutingAssembly();
        string directory = UpdatesDirectory;
        byte[] certificate;
        using (var resource = assembly.GetManifestResourceStream("TecladoWiFi.UpdatePublic.cer"))
        using (var buffer = new MemoryStream())
        {
            resource.CopyTo(buffer);
            certificate = buffer.ToArray();
        }
        var update = OfflineUpdate.Verify(path, directory, certificate, InstalledVersion);
        try { ValidateInstaller(update); return update; }
        catch { File.Delete(update.Installer); throw; }
    }

    internal static void Launch(string installer)
    {
        string executable = Path.Combine(Environment.SystemDirectory, "msiexec.exe");
        Process.Start(new ProcessStartInfo(executable, "/i \"" + installer + "\" /norestart POCKETKEY_RELAUNCH=1") { UseShellExecute = false });
    }

    internal static void ValidateInstaller(OfflineUpdate update)
    {
        uint database;
        Ensure(MsiOpenDatabase(update.Installer, IntPtr.Zero, out database));
        try
        {
            if (ReadProperty(database, "UpgradeCode") != ProductUpgradeCode ||
                ReadProperty(database, "ProductVersion") != update.Version.ToString(3))
                throw new InvalidDataException("UpdateMsiMismatch");
        }
        finally { MsiCloseHandle(database); }
    }

    private static string ReadProperty(uint database, string property)
    {
        uint view;
        Ensure(MsiDatabaseOpenView(database, "SELECT `Value` FROM `Property` WHERE `Property` = '" + property + "'", out view));
        try
        {
            Ensure(MsiViewExecute(view, 0));
            uint record;
            Ensure(MsiViewFetch(view, out record));
            try
            {
                uint capacity = 80;
                var value = new StringBuilder((int)capacity);
                Ensure(MsiRecordGetString(record, 1, value, ref capacity));
                return value.ToString();
            }
            finally { MsiCloseHandle(record); }
        }
        finally { MsiCloseHandle(view); }
    }

    private static void Ensure(uint result)
    {
        if (result != 0) throw new InvalidDataException("UpdateInvalidMsi");
    }

    [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiOpenDatabase(string path, IntPtr persist, out uint database);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiDatabaseOpenView(uint database, string query, out uint view);
    [DllImport("msi.dll")] private static extern uint MsiViewExecute(uint view, uint record);
    [DllImport("msi.dll")] private static extern uint MsiViewFetch(uint view, out uint record);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiRecordGetString(uint record, uint field, StringBuilder value, ref uint size);
    [DllImport("msi.dll")] private static extern uint MsiCloseHandle(uint handle);
}
