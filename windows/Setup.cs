using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class Setup
{
    [STAThread]
    private static int Main()
    {
        string directory = Path.Combine(Path.GetTempPath(), "TecladoWiFi-" + Guid.NewGuid().ToString("N"));
        string package = Path.Combine(directory, "PocketKey-Windows.msi");
        try
        {
            Directory.CreateDirectory(directory);
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("PocketKey-Windows.msi"))
            using (var output = new FileStream(package, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                source.CopyTo(output);

            string installer = Path.Combine(Environment.SystemDirectory, "msiexec.exe");
            using (var process = Process.Start(new ProcessStartInfo(installer, "/i \"" + package + "\" /norestart")
                { UseShellExecute = false }))
            {
                process.WaitForExit();
                return process.ExitCode;
            }
        }
        catch (Exception error)
        {
            Strings.Load();
            MessageBox.Show(Strings.T("SetupFailed") + "\n\n" + error.Message, "PocketKey",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        finally
        {
            try
            {
                if (Directory.Exists(directory)) { File.Delete(package); Directory.Delete(directory); }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
