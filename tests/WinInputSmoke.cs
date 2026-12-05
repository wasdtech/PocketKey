using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class WinInputSmoke
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr handle);

    [STAThread]
    private static int Main(string[] args)
    {
        var installer = Assembly.LoadFile(args[0]);
        using (var stream = installer.GetManifestResourceStream("PocketKey-Windows.msi"))
            if (stream == null || stream.Length == 0) throw new Exception("Missing MSI payload");

        var result = 1;
        using (var form = new Form { Text = "Teste temporário do Teclado Wi-Fi", TopMost = true,
            StartPosition = FormStartPosition.CenterScreen, ClientSize = new Size(425, 128) })
        using (var box = new TextBox { Multiline = true, Dock = DockStyle.Fill })
        using (var timer = new Timer { Interval = 600 })
        {
            form.Controls.Add(box);
            form.Shown += (sender, arguments) =>
            {
                form.Activate();
                SetForegroundWindow(form.Handle);
                box.Focus();
                timer.Start();
            };
            int step = 0;
            int focusChecks = 0;
            timer.Tick += (sender, arguments) =>
            {
                if (GetForegroundWindow() != form.Handle || !box.Focused)
                {
                    if (step == 0 && ++focusChecks < 10) return;
                    Console.WriteLine("Test window did not have focus. No keys sent to any other window.");
                    form.Close();
                    return;
                }
                if (step++ == 0)
                {
                    if (Keyboard.Type(0, "ação ç 🙂") && Keyboard.Type(1, "") &&
                        Keyboard.Type(0, "ab") && Keyboard.Type(2, "") &&
                        Keyboard.Type(4, "LEFT") && Keyboard.Type(0, "x")) return;
                    Console.WriteLine("SendInput failed.");
                }
                else if (box.Text == "ação ç 🙂\r\nxa")
                {
                    Console.WriteLine("Installer payload and actual Windows Unicode, Enter, Backspace and Left Arrow OK.");
                    result = 0;
                }
                else Console.WriteLine("TextBox content differed from expected.");
                form.Close();
            };
            Application.Run(form);
        }
        return result;
    }
}
