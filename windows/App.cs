using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using QRCoder;

internal sealed class App : Form
{
    private const string AppName = "PocketKey";
    private static readonly Color Ink = Color.FromArgb(17, 26, 34);
    private static readonly Color Surface = Color.FromArgb(24, 39, 49);
    private static readonly Color Raised = Color.FromArgb(34, 52, 63);
    private static readonly Color Mint = Color.FromArgb(145, 241, 205);
    private static readonly Color TextColor = Color.FromArgb(238, 246, 244);
    private static readonly Color Muted = Color.FromArgb(179, 199, 206);
    private static readonly Color Border = Color.FromArgb(88, 112, 125);
    private readonly DarkComboBox network = new DarkComboBox();
    private readonly Panel qrCard = new Panel();
    private readonly Label approvalHeading = new Label();
    private readonly Panel deviceMark = new Panel();
    private readonly Panel footerLine = new Panel();
    private readonly Panel columnLine = new Panel();
    private readonly Label brand = new Label();
    private bool showingApproval;
    private readonly Label qrTitle = new Label();
    private readonly Label qrEmpty = new Label();
    private readonly Label qrExpiry = new Label();
    private int shownSeconds = -1;
    private readonly Label heading = new Label();
    private readonly Label networkLabel = new Label();
    private readonly PictureBox qr = new PictureBox();
    private readonly Label status = new Label();
    private readonly PocketButton stop = new PocketButton();
    private readonly PocketButton start = new PocketButton();
    private readonly PocketButton remove = new PocketButton();
    private readonly PocketButton copyInvitation = new PocketButton();
    private readonly PocketButton cancelInvitation = new PocketButton();
    private readonly Label approvalText = new Label();
    private readonly Label approvalCode = new Label();
    private readonly PocketButton approve = new PocketButton();
    private readonly PocketButton decline = new PocketButton();
    private readonly PocketButton updates = new PocketButton();
    private readonly ContextMenuStrip phoneMenu = new ContextMenuStrip();
    private readonly ContextMenuStrip updatesMenu = new ContextMenuStrip();
    private ContextMenuStrip trayMenu;
    private readonly NotifyIcon tray = new NotifyIcon();
    private readonly Icon pocketIcon = CreatePocketIcon();
    private readonly Icon trayIcon;
    private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 170 };
    private readonly PairingStore store = new PairingStore(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TecladoWiFi"));
    private Receiver receiver;
    private string invitationCode;
    private TaskCompletionSource<bool> approval;
    private IPAddress listeningAddress;
    private volatile bool sessionLocked;
    private bool exiting;
    private bool checkingUpdate;
    private string approvedInstaller;
    private bool arranging;
    private bool trayHintShown;
    private int pulseStep;
    // Momento em que o pedido de pareamento expira sozinho (Environment.TickCount), para a contagem no Recusar.
    private int approvalDeadline;
    private int shownApprovalSeconds = -1;
    // Janela em que a pessoa estava antes do pedido de pareamento: o foco volta para ela ao decidir.
    private IntPtr approvalReturnWindow;
    private uint approvalReturnProcess;
    private bool approvalWindowWasVisible;
    // Textos guardados como chaves: a troca de idioma redesenha a tela inteira sem perder o estado.
    private readonly System.Collections.Generic.Dictionary<object, string> labels = new System.Collections.Generic.Dictionary<object, string>();
    private readonly System.Collections.Generic.List<ToolStripMenuItem> languageMenus = new System.Collections.Generic.List<ToolStripMenuItem>();
    private readonly System.Collections.Generic.List<Tuple<string, object[]>> statusParts = new System.Collections.Generic.List<Tuple<string, object[]>>();
    private string headingKey = "HeadingPc";
    private bool stopPaused;
    private ToolStripItem trayPause;
    private ToolStripItem versionItem;
    private string approvalCodeValue;
    private bool approvalReplaces;

    [STAThread]
    private static void Main()
    {
        Strings.Load();
        // Um erro inesperado vira uma mensagem curta em vez do diálogo de stack trace ou de um fechamento mudo.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (sender, args) => ReportFatal(args.Exception, false);
        AppDomain.CurrentDomain.UnhandledException += (sender, args) => ReportFatal(args.ExceptionObject as Exception, true);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using (var instance = new Mutex(true, @"Local\TecladoWiFi.Receiver", out first))
        {
            if (first)
            {
                WindowsUpdate.RemoveStaleInstallers();
                using (var app = new App())
                {
                    Application.Run(app);
                    if (app.approvedInstaller != null)
                    {
                        try { WindowsUpdate.Launch(app.approvedInstaller); }
                        catch (Exception)
                        {
                            MessageBox.Show(Strings.T("InstallerLaunchFailed"), AppName, MessageBoxButtons.OK, MessageBoxIcon.Error,
                                MessageBoxDefaultButton.Button1, Strings.RightToLeft ? RtlBox : 0);
                        }
                    }
                }
            }
            else MessageBox.Show(Strings.T("AppAlreadyOpen"), AppName, MessageBoxButtons.OK, MessageBoxIcon.None,
                MessageBoxDefaultButton.Button1, Strings.RightToLeft ? RtlBox : 0);
        }
    }

    private const MessageBoxOptions RtlBox = MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign;

    /// <summary>Diálogo de confirmação ou aviso no idioma atual, espelhado no árabe.</summary>
    private DialogResult Ask(string text, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None)
    {
        return MessageBox.Show(this, text, Text, buttons, icon, MessageBoxDefaultButton.Button1, Strings.RightToLeft ? RtlBox : 0);
    }

    private static void ReportFatal(Exception error, bool terminating)
    {
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TecladoWiFi");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "erros.log"), DateTime.Now.ToString("s") + " " + error + Environment.NewLine);
        }
        catch (Exception) { }
        MessageBox.Show(Strings.T(terminating ? "FatalClosing" : "FatalContinue"), AppName, MessageBoxButtons.OK, MessageBoxIcon.Error,
            MessageBoxDefaultButton.Button1, Strings.RightToLeft ? RtlBox : 0);
    }

    private App()
    {
        Text = AppName;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(750, 556);
        MinimumSize = new Size(360, 390);
        AutoScroll = true;
        MaximizeBox = false;
        Icon = pocketIcon;
        trayIcon = new Icon(pocketIcon, SystemInformation.SmallIconSize);
        StartPosition = FormStartPosition.CenterScreen;
        bool contrast = SystemInformation.HighContrast;
        BackColor = contrast ? SystemColors.Window : Ink;
        ForeColor = contrast ? SystemColors.WindowText : TextColor;
        Font = new Font("Segoe UI", 10);
        heading.Font = new Font("Segoe UI", 21, FontStyle.Bold);
        approvalHeading.Font = heading.Font;
        labels[approvalHeading] = "HeadingApproval";
        approvalHeading.TextAlign = ContentAlignment.MiddleCenter;
        deviceMark.Paint += (sender, args) => DrawDevices(args.Graphics);
        footerLine.BackColor = contrast ? SystemColors.WindowText : Raised;
        columnLine.BackColor = footerLine.BackColor;
        brand.Text = "PocketKey";
        brand.Font = new Font("Segoe UI", 17, FontStyle.Bold);
        brand.TextAlign = ContentAlignment.MiddleLeft;
        brand.Image = pocketIcon.ToBitmap();
        brand.ImageAlign = ContentAlignment.MiddleLeft;
        brand.Padding = new Padding(0);
        brand.Paint += (sender, args) => {
            args.Graphics.Clear(brand.BackColor);
            // No árabe a marca abre a linha pela direita, como o resto da tela espelhada.
            bool rtl = Strings.RightToLeft;
            float markX = rtl ? brand.Width - Pixel(35) : Pixel(1);
            DrawKeyboardMark(args.Graphics, new RectangleF(markX, (brand.Height - Pixel(24)) / 2f, Pixel(34), Pixel(24)), brand.ForeColor);
            var wordmark = rtl ? new Rectangle(0, 0, brand.Width - Pixel(46), brand.Height)
                : new Rectangle(Pixel(46), 0, brand.Width - Pixel(46), brand.Height);
            TextRenderer.DrawText(args.Graphics, brand.Text, brand.Font, wordmark,
                brand.ForeColor, TextFormatFlags.VerticalCenter | (rtl ? TextFormatFlags.Right : TextFormatFlags.Left));
        };
        network.Font = new Font("Segoe UI", 13);
        network.ItemHeight = Pixel(32);
        heading.TextAlign = ContentAlignment.MiddleCenter;
        labels[networkLabel] = "NetworkLabel";
        // Endereços IP são lidos da esquerda para a direita, e a seta pintada à mão fica sempre à direita.
        network.RightToLeft = RightToLeft.No;
        if (!contrast)
        {
            status.ForeColor = Muted;
            networkLabel.ForeColor = Muted;
            network.BackColor = Surface;
            network.ForeColor = TextColor;
            network.FlatStyle = FlatStyle.Flat;
            network.DrawMode = DrawMode.OwnerDrawFixed;
            network.DrawItem += DrawNetworkItem;
        }
        network.DropDownStyle = ComboBoxStyle.DropDownList;
        // Picking another address restarts the receiver there right away instead of leaving it paused.
        network.SelectionChangeCommitted += (sender, args) =>
        {
            var chosen = network.SelectedItem;
            Pause(null);
            network.SelectedItem = chosen;
            StartReceiver();
        };
        Configure(start, "GenerateQr", ShowInvitation, true);
        start.Enabled = false;
        qrCard.BackColor = SystemColors.Window;
        labels[qrTitle] = "PairPhone";
        qrTitle.ForeColor = SystemColors.WindowText;
        qrTitle.Font = new Font("Segoe UI", 15, FontStyle.Bold);
        qrTitle.TextAlign = ContentAlignment.MiddleCenter;
        labels[qrEmpty] = "NoInvitation";
        qrEmpty.ForeColor = SystemColors.GrayText;
        qrEmpty.TextAlign = ContentAlignment.MiddleCenter;
        // Countdown under the QR, so nobody scans an invitation that is about to expire.
        qrExpiry.ForeColor = Color.FromArgb(70, 84, 92);
        qrExpiry.Font = new Font("Segoe UI", 10);
        qrExpiry.TextAlign = ContentAlignment.MiddleCenter;
        qrCard.Controls.AddRange(new Control[] { qrTitle, qr, qrEmpty, qrExpiry });
        qr.Visible = false;
        qr.SizeMode = PictureBoxSizeMode.CenterImage;
        qr.SizeChanged += (sender, args) => RenderInvitation();
        Configure(copyInvitation, "CopyCode", CopyInvitation, false, "\uE77F");
        Configure(cancelInvitation, "CancelInvitation", CancelInvitation);
        if (!contrast) cancelInvitation.Font = new Font("Segoe UI", 11);
        copyInvitation.Enabled = cancelInvitation.Enabled = false;
        Configure(stop, "Pause", TogglePause, false, "\uE769");
        Configure(remove, "Phone", () => ShowMenu(phoneMenu, remove), false, "\uE8EA");
        Configure(updates, "Updates", () => ShowMenu(updatesMenu, updates), false, "\uE713");
        approvalText.TextAlign = ContentAlignment.MiddleCenter;
        approvalText.Font = new Font("Segoe UI", 11);
        approvalCode.Font = new Font("Segoe UI", 44, FontStyle.Bold);
        approvalCode.TextAlign = ContentAlignment.MiddleCenter;
        approvalCode.BackColor = contrast ? SystemColors.Control : Surface;
        if (!contrast) approvalCode.Paint += (sender, args) => PaintApprovalCode(args.Graphics);
        Configure(approve, "ConfirmCode", () => ResolveApproval(true, true), true);
        Configure(decline, "Decline", () => ResolveApproval(false, true));
        Controls.AddRange(new Control[] { heading, status, networkLabel, network, start, copyInvitation, cancelInvitation,
            qrCard, brand, columnLine, approvalHeading, deviceMark, footerLine, approvalText, approvalCode, approve, decline, stop, remove, updates });
        foreach (Control control in Controls)
            if (!contrast && (control is Button || control == qrCard))
                control.SizeChanged += RoundCorners;
        ClientSizeChanged += (sender, args) => ArrangeControls();
        var menuInvite = AddMenuItem(phoneMenu, "GenerateQr", ShowInvitation);
        var menuCancel = AddMenuItem(phoneMenu, "CancelInvitation", CancelInvitation);
        var menuForget = AddMenuItem(phoneMenu, "RemovePhone", RemovePhone);
        phoneMenu.Opening += (sender, args) =>
        {
            menuInvite.Enabled = start.Enabled && approval == null;
            menuForget.Enabled = store.HasPhone;
            menuCancel.Enabled = invitationCode != null && approval == null;
        };
        var menuImport = AddMenuItem(updatesMenu, "ImportFile", () => ImportUpdate());
        var menuCheck = AddMenuItem(updatesMenu, "CheckUpdates", CheckUpdates);
        updatesMenu.Opening += (sender, args) => menuCheck.Enabled = menuImport.Enabled = !checkingUpdate && approval == null;
        // O botão Atualizações tem o ícone de engrenagem: o idioma fica junto, além do menu da bandeja.
        updatesMenu.Items.Add(LanguageMenu());
        AddMenuItem(updatesMenu, "AboutLicenses", ShowAbout);
        versionItem = updatesMenu.Items.Add("");
        versionItem.Enabled = false;

        var menu = new ContextMenuStrip();
        AddMenuItem(menu, "Open", OpenWindow);
        trayPause = AddMenuItem(menu, "Pause", TogglePause);
        var trayRemove = AddMenuItem(menu, "RemovePhone", RemovePhone);
        AddMenuItem(menu, "ImportUpdateFile", () => ImportUpdate());
        menu.Items.Add(LanguageMenu());
        AddMenuItem(menu, "AboutLicenses", ShowAbout);
        menu.Items.Add(new ToolStripSeparator());
        AddMenuItem(menu, "Exit", () => { exiting = true; Close(); });
        menu.Opening += (sender, args) =>
        {
            labels[trayPause] = receiver == null ? "Resume" : "Pause";
            trayPause.Text = Strings.T(labels[trayPause]);
            trayRemove.Enabled = store.HasPhone;
        };
        trayMenu = menu;
        if (!contrast)
        {
            menu.Renderer = phoneMenu.Renderer = updatesMenu.Renderer = new DarkMenuRenderer();
            foreach (var item in languageMenus) item.DropDown.Renderer = menu.Renderer;
        }
        ApplyLanguage();
        ShowApproval(false);
        // The tray asks for the small size explicitly so it never shrinks the 32 px image.
        tray.Icon = trayIcon;
        tray.Text = AppName;
        // The tray tooltip mirrors the heading, so the state is visible without opening the window.
        heading.TextChanged += (sender, args) =>
        {
            string label = AppName + " · " + heading.Text;
            tray.Text = label.Length > 63 ? label.Substring(0, 63) : label;
        };
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (sender, args) => OpenWindow();
        tray.MouseClick += (sender, args) => { if (args.Button == MouseButtons.Left) OpenWindow(); };
        tray.Visible = true;
        timer.Tick += (sender, args) =>
        {
            UpdateExpiry();
            UpdateApprovalCountdown();
            if (approval != null && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast)
            {
                // Os pontos entre o celular e o PC pulsam enquanto o pedido espera: uma única animação, como no Android.
                pulseStep = (pulseStep + 1) % 3;
                deviceMark.Invalidate();
            }
            if (receiver == null || receiver.HasInvitation) return;
            if (approval != null) ResolveApproval(false);
            if (qr.Image == null) return;
            SetQr(null);
            SetStatus("QrExpired");
        };
        KeyPreview = true;
        KeyDown += (sender, args) =>
        {
            if (args.KeyCode != Keys.Escape || invitationCode == null) return;
            CancelInvitation();
            args.Handled = args.SuppressKeyPress = true;
        };
        timer.Start();
        Shown += (sender, args) => { StartReceiver(); ActiveControl = start.Enabled ? (Control)start : stop; };
        FormClosing += (sender, args) =>
        {
            if (!exiting && args.CloseReason == CloseReason.UserClosing)
            {
                args.Cancel = true;
                Hide();
                // The first close explains where the app went, so it does not look like it quit or vanished.
                if (!trayHintShown)
                {
                    trayHintShown = true;
                    tray.ShowBalloonTip(5000, AppName, Strings.T("TrayHint"), ToolTipIcon.Info);
                }
            }
        };
        FormClosed += (sender, args) =>
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
            Pause(null);
            timer.Dispose();
            tray.Dispose();
            trayIcon.Dispose();
            pocketIcon.Dispose();
            menu.Dispose();
            phoneMenu.Dispose();
            updatesMenu.Dispose();
        };
        SystemEvents.SessionSwitch += OnSessionSwitch;
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
    }

    private void Configure(PocketButton button, string key, Action action, bool primary = false, string symbol = null)
    {
        labels[button] = key;
        button.Symbol = symbol;
        if (SystemInformation.HighContrast) button.UseVisualStyleBackColor = true;
        else
        {
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            // Secondary actions are outlined on the window color, as in the concept, so the mint action leads.
            button.BackColor = primary ? Mint : Ink;
            button.ForeColor = primary ? Ink : TextColor;
            button.FlatAppearance.BorderColor = Border;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.Font = new Font("Segoe UI", primary ? 14 : 12, primary ? FontStyle.Bold : FontStyle.Regular);
            button.Paint += PaintButton;
        }
        button.Click += (sender, args) => action();
    }

    private ToolStripItem AddMenuItem(ContextMenuStrip menu, string key, Action action)
    {
        var item = menu.Items.Add(Strings.T(key), null, (sender, args) => action());
        labels[item] = key;
        return item;
    }

    /// <summary>Submenu com os idiomas, cada um escrito na própria língua, para achar o seu mesmo sem entender o atual.</summary>
    private ToolStripMenuItem LanguageMenu()
    {
        var parent = new ToolStripMenuItem();
        foreach (var language in Strings.All)
        {
            var choice = new ToolStripMenuItem(language.NativeName) { Tag = language.Code };
            choice.Click += (sender, args) => ChangeLanguage((string)((ToolStripItem)sender).Tag);
            parent.DropDownItems.Add(choice);
        }
        languageMenus.Add(parent);
        return parent;
    }

    private void ChangeLanguage(string code)
    {
        if (code == Strings.Code) return;
        bool saved = Strings.Save(code);
        ApplyLanguage();
        if (!saved) AppendStatus("LanguageSaveFailed");
    }

    private void ShowMenu(ContextMenuStrip menu, Control anchor)
    {
        // Espelhado, o menu abre alinhado à borda direita do botão e cresce para a esquerda.
        if (Strings.RightToLeft) menu.Show(anchor, new Point(anchor.Width, anchor.Height), ToolStripDropDownDirection.BelowLeft);
        else menu.Show(anchor, new Point(0, anchor.Height));
    }

    /// <summary>Aplica o idioma atual a todos os textos e espelha a janela e os menus quando o idioma é da direita para a esquerda.</summary>
    private void ApplyLanguage()
    {
        bool rtl = Strings.RightToLeft;
        var direction = rtl ? RightToLeft.Yes : RightToLeft.No;
        if (RightToLeft != direction) RightToLeft = direction;
        if (RightToLeftLayout != rtl) RightToLeftLayout = rtl;
        foreach (var strip in new ToolStrip[] { phoneMenu, updatesMenu, trayMenu })
            if (strip != null) strip.RightToLeft = direction;
        foreach (var pair in labels)
        {
            var control = pair.Key as Control;
            if (control != null) control.Text = Strings.T(pair.Value);
            var item = pair.Key as ToolStripItem;
            if (item != null) item.Text = Strings.T(pair.Value);
        }
        SetStopPaused(stopPaused);
        string languageLabel = Strings.T("Language");
        // Quem caiu num idioma que não lê ainda encontra o menu pelo nome em inglês.
        if (Strings.Code != "en") languageLabel += " (Language)";
        foreach (var parent in languageMenus)
        {
            parent.Text = languageLabel;
            foreach (ToolStripMenuItem choice in parent.DropDownItems) choice.Checked = (string)choice.Tag == Strings.Code;
        }
        if (versionItem != null) versionItem.Text = Strings.T("VersionNumber", WindowsUpdate.InstalledVersion.ToString(3));
        network.AccessibleName = Strings.T("NetworkAccessible");
        qr.AccessibleName = Strings.T("QrAccessible");
        heading.Text = Strings.T(headingKey);
        RenderStatus();
        RenderApprovalText();
        shownSeconds = -1;
        UpdateExpiry();
        brand.Invalidate();
        ArrangeControls();
    }

    private void SetHeading(string key)
    {
        headingKey = key;
        heading.Text = Strings.T(key);
    }

    /// <summary>Mostra uma mensagem pela chave; null limpa a linha.</summary>
    private void SetStatus(string key, params object[] values)
    {
        statusParts.Clear();
        if (key != null) statusParts.Add(Tuple.Create(key, values));
        RenderStatus();
    }

    private void AppendStatus(string key)
    {
        statusParts.Add(Tuple.Create(key, new object[0]));
        RenderStatus();
    }

    private void RestoreStatus(Tuple<string, object[]>[] parts)
    {
        statusParts.Clear();
        statusParts.AddRange(parts);
        RenderStatus();
    }

    private void RenderStatus()
    {
        var text = new System.Text.StringBuilder();
        foreach (var part in statusParts)
        {
            if (text.Length > 0) text.Append(' ');
            text.Append(part.Item2.Length == 0 ? Strings.T(part.Item1) : Strings.T(part.Item1, part.Item2));
        }
        status.Text = text.ToString();
        FitStatus();
    }

    private Font statusFont;

    /// <summary>Avisos longos (Firewall, rede Pública) em alemão ou russo passam de três linhas: a letra diminui em vez de cortar.</summary>
    private void FitStatus()
    {
        if (statusFont == null) statusFont = status.Font;
        if (status.Width <= 0 || status.Height <= 0) return;
        float size = statusFont.Size;
        var flags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
        while (size > 8)
        {
            using (var probe = new Font(statusFont.FontFamily, size, statusFont.Style))
                if (TextRenderer.MeasureText(status.Text, probe, new Size(status.Width, int.MaxValue), flags).Height <= status.Height) break;
            size -= 0.5f;
        }
        if (Math.Abs(status.Font.Size - size) > 0.1f)
            status.Font = Math.Abs(size - statusFont.Size) < 0.1f ? statusFont : new Font(statusFont.FontFamily, size, statusFont.Style);
    }

    private void SetStopPaused(bool paused)
    {
        stopPaused = paused;
        labels[stop] = paused ? "Resume" : "Pause";
        stop.Text = Strings.T(labels[stop]);
        stop.Symbol = paused ? "\uE768" : "\uE769";
        stop.Invalidate();
    }

    private void RenderApprovalText()
    {
        if (approvalCodeValue == null) return;
        approvalText.Text = Strings.T(approvalReplaces ? "ApprovalReplace" : "ApprovalFirst");
        string spoken = Strings.T("ConfirmationSpoken", string.Join(" ", approvalCodeValue.ToCharArray()));
        approvalCode.AccessibleName = spoken;
        // O foco vai para Recusar; a descrição faz o Narrador ler o código junto com o botão.
        approve.AccessibleDescription = decline.AccessibleDescription = Strings.T("ConfirmationDescription", spoken);
    }

    /// <summary>Reduz a fonte de um título até ele caber numa linha, para os idiomas de palavras longas.</summary>
    private static void FitHeading(Label label, float size)
    {
        if (label.Width <= 0 || string.IsNullOrEmpty(label.Text)) return;
        float fitted = size;
        while (fitted > 12)
        {
            using (var probe = new Font(label.Font.FontFamily, fitted, label.Font.Style))
                if (TextRenderer.MeasureText(label.Text, probe).Width <= label.Width) break;
            fitted -= 1;
        }
        if (Math.Abs(label.Font.Size - fitted) > 0.1f) label.Font = new Font(label.Font.FontFamily, fitted, label.Font.Style);
    }

    private int Pixel(int logical) { return (int)Math.Round(logical * DeviceDpi / 96.0); }

    private static void PaintButton(object sender, PaintEventArgs args)
    {
        var button = (Button)sender;
        int width = button.Width - 1, height = button.Height - 1;
        int d = Math.Min((int)(16 * args.Graphics.DpiX / 96), Math.Min(width, height));
        if (d < 1 || SystemInformation.HighContrast) return;
        bool primary = button.BackColor == Mint;
        bool hover = button.Enabled && button.ClientRectangle.Contains(button.PointToClient(Cursor.Position));
        var fill = hover ? ControlPaint.Light(button.BackColor, 0.13f) : button.BackColor;
        if (hover && Control.MouseButtons == MouseButtons.Left) fill = ControlPaint.Dark(fill, 0.1f);
        // Desativado precisa parecer desativado: o primário perde o menta e o secundário perde a borda clara.
        if (!button.Enabled) fill = primary ? Surface : button.BackColor;
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(!button.Enabled ? Raised : primary ? fill : hover ? Muted : Border))
        {
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(width-d, 0, d, d, 270, 90);
            path.AddArc(width-d, height-d, d, d, 0, 90);
            path.AddArc(0, height-d, d, d, 90, 90);
            path.CloseFigure();
            args.Graphics.Clear(button.Parent.BackColor);
            args.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            args.Graphics.FillPath(brush, path);
            args.Graphics.DrawPath(pen, path);
        }
        Rectangle label = button.ClientRectangle;
        var pocket = button as PocketButton;
        string symbol = pocket != null ? pocket.Symbol : null;
        bool rtl = button.RightToLeft == RightToLeft.Yes;
        var direction = rtl ? TextFormatFlags.RightToLeft : TextFormatFlags.Default;
        // R\u00F3tulos longos (alem\u00E3o, franc\u00EAs, russo) encolhem a fonte at\u00E9 caber, em vez de virar retic\u00EAncias.
        Font font = button.Font;
        int room = label.Width - (int)(16 * args.Graphics.DpiX / 96);
        while (font.Size > button.Font.Size * 0.72f && TextRenderer.MeasureText(args.Graphics, button.Text, font).Width > room)
        {
            var smaller = new Font(font.FontFamily, font.Size - 0.5f, font.Style);
            if (font != button.Font) font.Dispose();
            font = smaller;
        }
        try
        {
            if (symbol != null)
            {
                using (var iconFont = new Font("Segoe MDL2 Assets", button.Font.Size + 1))
                {
                    int size = TextRenderer.MeasureText(args.Graphics, symbol, iconFont).Width;
                    int textWidth = TextRenderer.MeasureText(args.Graphics, button.Text, font).Width;
                    int margin = (label.Width - textWidth - size) / 2;
                    if (margin >= 3)
                    {
                        // O \u00EDcone acompanha o in\u00EDcio da leitura: \u00E0 esquerda, ou \u00E0 direita no \u00E1rabe.
                        int iconX = rtl ? margin + textWidth : margin;
                        TextRenderer.DrawText(args.Graphics, symbol, iconFont, new Rectangle(iconX, 0, size, height), button.Enabled ? button.ForeColor : Muted,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                        label = new Rectangle(rtl ? margin : margin + size, 0, textWidth, height);
                    }
                }
            }
            TextRenderer.DrawText(args.Graphics, button.Text, font, label,
                button.Enabled ? button.ForeColor : Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | direction);
        }
        finally { if (font != button.Font) font.Dispose(); }
        if (pocket != null && pocket.KeyboardCues)
        {
            // Keyboard focus gets a visible 2 px ring instead of the classic dotted rectangle, and only for keyboard users.
            int inset = (int)Math.Ceiling(args.Graphics.DpiX / 96);
            using (var ring = new Pen(primary ? Ink : Mint, 2 * args.Graphics.DpiX / 96))
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                int w = width - 2 * inset, h = height - 2 * inset, r = Math.Max(1, d - 2 * inset);
                path.AddArc(inset, inset, r, r, 180, 90);
                path.AddArc(inset + w - r, inset, r, r, 270, 90);
                path.AddArc(inset + w - r, inset + h - r, r, r, 0, 90);
                path.AddArc(inset, inset + h - r, r, r, 90, 90);
                path.CloseFigure();
                args.Graphics.DrawPath(ring, path);
            }
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        if (SystemInformation.HighContrast) return;
        int dark = 1, caption = ColorTranslator.ToWin32(Surface), text = ColorTranslator.ToWin32(TextColor);
        DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        DwmSetWindowAttribute(Handle, 35, ref caption, 4);
        DwmSetWindowAttribute(Handle, 36, ref text, 4);
    }

    private void RoundCorners(object sender, EventArgs args)
    {
        var control = (Control)sender;
        int w = control.Width, h = control.Height, d = Math.Min(Pixel(16), Math.Min(w,h));
        if (d < 1) return;
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        {
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(w-d, 0, d, d, 270, 90);
            path.AddArc(w-d, h-d, d, d, 0, 90);
            path.AddArc(0, h-d, d, d, 90, 90);
            path.CloseFigure();
            var old = control.Region;
            control.Region = new Region(path);
            if (old != null) old.Dispose();
        }
    }

    /// <summary>Outline keyboard emblem shared with the Android wordmark.</summary>
    private static void DrawKeyboardMark(Graphics g, RectangleF area, Color color)
    {
        var state = g.Save();
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TranslateTransform(area.X, area.Y);
        g.ScaleTransform(area.Width / 34f, area.Height / 24f);
        using (var pen = new Pen(color, 2f))
        using (var fill = new SolidBrush(color))
        using (var outline = new System.Drawing.Drawing2D.GraphicsPath())
        {
            outline.AddArc(2, 3, 8, 8, 180, 90);
            outline.AddArc(24, 3, 8, 8, 270, 90);
            outline.AddArc(24, 13, 8, 8, 0, 90);
            outline.AddArc(2, 13, 8, 8, 90, 90);
            outline.CloseFigure();
            g.DrawPath(pen, outline);
            for (int x = 8; x <= 26; x += 6) g.FillEllipse(fill, x - 1.3f, 7.7f, 2.6f, 2.6f);
            g.FillRectangle(fill, 9, 14, 16, 3);
        }
        g.Restore(state);
    }

    private void DrawDevices(Graphics g)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float scale = DeviceDpi / 96f;
        g.TranslateTransform((deviceMark.Width - 140 * scale) / 2, 3 * scale);
        g.ScaleTransform(scale, scale);
        using (var pen = new Pen(ForeColor, 2.5f))
        using (var dots = new SolidBrush(SystemInformation.HighContrast ? ForeColor : Mint))
        {
            if (showingApproval) {
                g.DrawRectangle(pen, 4, 3, 21, 34);
                g.DrawLine(pen, 12, 32, 17, 32);
            } else {
                g.DrawRectangle(pen, 0, 4, 34, 25);
                g.DrawLine(pen, 17, 29, 17, 35);
                g.DrawLine(pen, 9, 36, 25, 36);
            }
            bool pulsing = showingApproval && SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast;
            using (var dim = new SolidBrush(Color.FromArgb(86, 130, 124)))
                for (int i = 0; i < 3; i++) g.FillEllipse(!pulsing || i == pulseStep ? dots : dim, 43 + 14*i, 17, 5, 5);
            g.DrawRectangle(pen, 94, 4, 40, 26);
            if (showingApproval) {
                g.DrawLine(pen, 114, 30, 114, 37);
                g.DrawLine(pen, 104, 38, 124, 38);
            } else {
                for (int i = 0; i < 4; i++) g.DrawLine(pen, 100 + 8*i, 13, 103 + 8*i, 13);
                g.DrawLine(pen, 104, 22, 124, 22);
            }
        }
    }

    private void DrawNetworkItem(object sender, DrawItemEventArgs args)
    {
        // The closed box shows the address plainly; the frame color marks focus, so no dotted rectangle there.
        bool closedBox = (args.State & DrawItemState.ComboBoxEdit) != 0;
        bool selected = !closedBox && (args.State & DrawItemState.Selected) != 0;
        var area = args.Bounds;
        // Focus changes redraw the closed box outside WM_PAINT; stay clear of the chevron the combo paints.
        if (closedBox) area.Width = Math.Min(area.Width, network.Width - Pixel(36) - area.X);
        using (var fill = new SolidBrush(selected ? Raised : Surface)) args.Graphics.FillRectangle(fill, area);
        var item = args.Index >= 0 ? network.Items[args.Index] : network.SelectedItem;
        var text = new Rectangle(area.X + Pixel(closedBox ? 8 : 10), area.Y, area.Width - Pixel(12), area.Height);
        if (item != null) TextRenderer.DrawText(args.Graphics, item.ToString(), network.Font, text, TextColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    private static Icon CreatePocketIcon()
    {
        // The same multi-size icon is embedded as the Win32 icon of the exe (taskbar, Start menu, Alt+Tab)
        // and as a managed resource, so the window and tray use crisp 16-48 px images instead of a scaled 32 px one.
        using (var stream = typeof(App).Assembly.GetManifestResourceStream("TecladoWiFi.Icon.ico"))
        {
            if (stream != null) return new Icon(stream);
        }
        using (var bitmap = new Bitmap(32, 32))
        using (var graphics = Graphics.FromImage(bitmap))
        using (var pen = new Pen(Mint, 2))
        using (var fill = new SolidBrush(Mint))
        using (var background = new SolidBrush(Ink))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.FillEllipse(background, 0, 0, 32, 32);
            graphics.DrawRectangle(pen, 6, 10, 20, 13);
            for (int x = 9; x <= 21; x += 4) graphics.FillEllipse(fill, x, 13, 2, 2);
            graphics.FillRectangle(fill, 11, 18, 10, 2);
            IntPtr handle = bitmap.GetHicon();
            try { return (Icon)Icon.FromHandle(handle).Clone(); }
            finally { DestroyIcon(handle); }
        }
    }

    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);

    private void Place(Control control, int x, int y, int width, int height)
    {
        control.Bounds = new Rectangle(Pixel(x), Pixel(y), Pixel(width), Pixel(height));
    }

    private void ArrangeControls()
    {
        if (arranging) return;
        arranging = true;
        SuspendLayout();
        try
        {
            AutoScrollPosition = Point.Empty;
            int width = Math.Max(324, ClientSize.Width * 96 / DeviceDpi - 18);
            bool wide = width >= 650;
            int full = width - 48;
            int column = wide ? full - 302 : full;
            int cardWidth = wide ? 276 : full;
            int cardX = wide ? 50 + column : 24;
            int cardY = wide ? 24 : 310;
            int qrSize = Math.Min(232, cardWidth - 28);
            int footerY = cardY + qrSize + 72 + 26;
            if (wide) footerY = Math.Max(footerY, ClientSize.Height * 96 / DeviceDpi - 62);
            int bodyTop = wide ? 56 : 0;
            Place(deviceMark, 24, showingApproval ? 22 : 10, showingApproval ? full : column, 46);
            deviceMark.Visible = wide || showingApproval;
            Place(heading, 24, 8 + bodyTop, column, 44);
            // Três linhas de status: as traduções mais longas (alemão, francês, russo) não podem ser cortadas.
            int shift = wide ? 20 : 0;
            Place(status, 24, 53 + bodyTop, column, 60);
            Place(networkLabel, 24, 150 + shift, column, 24);
            Place(network, 24, 176 + shift, column, 34);
            Place(start, 24, 222 + shift, column, 44);
            int small = (column - 10) / 2;
            Place(copyInvitation, 24, 276 + shift, small, 42);
            Place(cancelInvitation, 34 + small, 276 + shift, column - small - 10, 42);
            if (!wide) { cardY += 22; footerY += 22; }
            if (wide) cardY = 40;
            Place(columnLine, cardX - 14, 16, 1, qrSize + 126);
            columnLine.Visible = wide && !showingApproval;
            Place(qrCard, cardX, cardY, cardWidth, qrSize + 86);
            Place(qrExpiry, 10, 50 + qrSize, cardWidth - 20, 26);
            Place(qrTitle, 10, 10, cardWidth - 20, 36);
            Place(qr, (cardWidth - qrSize) / 2, 48, qrSize, qrSize);
            Place(qrEmpty, 12, 48, cardWidth - 24, qrSize);
            int decisionWidth = Math.Min(430, full), decisionX = 24 + (full - decisionWidth) / 2;
            // Compact enough that the default 556 px window shows the footer without a scroll bar.
            Place(approvalHeading, 24, 66, full, 60);
            Place(approvalCode, decisionX + 12, 136, decisionWidth - 24, 88);
            Place(approvalText, decisionX, 228, decisionWidth, 52);
            Place(approve, decisionX, 288, decisionWidth, 46);
            Place(decline, decisionX, 342, decisionWidth, 46);
            if (showingApproval) footerY = Math.Max(420, ClientSize.Height * 96 / DeviceDpi - 62);
            else if (wide) footerY = Math.Max(footerY, cardY + qrSize + 110);
            int headerHeight = 54;
            Place(brand, 24, 0, full, 44);
            foreach (Control item in new Control[] {deviceMark, heading, status, networkLabel, network, start, copyInvitation,
                     cancelInvitation, qrCard, columnLine, approvalHeading, approvalCode, approvalText, approve, decline})
                item.Top += Pixel(headerHeight);
            footerY = Math.Max(footerY, (showingApproval ? 420 : cardY + qrSize + 102) + headerHeight);
            Place(footerLine, 0, footerY - 14, width + 18, 1);
            if (wide)
            {
                // Session controls on the left, app maintenance on the right, as in the concept footer.
                int session = Math.Min(190, (full - 20) / 3);
                Place(stop, 24, footerY, session, 44);
                Place(remove, 34 + session, footerY, session, 44);
                Place(updates, 24 + full - session, footerY, session, 44);
            }
            else
            {
                Place(stop, 24, footerY, small, 44);
                Place(remove, 34 + small, footerY, full - small - 10, 44);
                Place(updates, 24, footerY + 52, full, 44);
            }
            AutoScrollMinSize = new Size(Pixel(324), Pixel(footerY + (wide ? 62 : 114)));
            FitHeading(heading, 21);
            FitHeading(approvalHeading, 21);
            FitStatus();
        }
        finally { ResumeLayout(); arranging = false; }
    }

    /// <summary>Code card with a rounded border and spaced digits, so the four numbers read apart at a glance.</summary>
    private void PaintApprovalCode(Graphics g)
    {
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int w = approvalCode.Width - 1, h = approvalCode.Height - 1, d = Math.Min(Pixel(18), h);
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        using (var fill = new SolidBrush(Surface))
        using (var pen = new Pen(Border, Math.Max(1, Pixel(1))))
        {
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(w - d, 0, d, d, 270, 90);
            path.AddArc(w - d, h - d, d, d, 0, 90);
            path.AddArc(0, h - d, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
        string code = approvalCode.Text ?? "";
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
        int gap = Pixel(14), total = 0;
        var widths = new int[code.Length];
        for (int i = 0; i < code.Length; i++)
            total += widths[i] = TextRenderer.MeasureText(g, code[i].ToString(), approvalCode.Font, Size.Empty, flags).Width;
        int x = (w - total - gap * Math.Max(0, code.Length - 1)) / 2;
        for (int i = 0; i < code.Length; i++)
        {
            TextRenderer.DrawText(g, code[i].ToString(), approvalCode.Font, new Rectangle(x, 0, widths[i], h), TextColor, Surface, flags);
            x += widths[i] + gap;
        }
    }

    /// <summary>
    /// Sem resposta em 25 s o pedido é recusado sozinho. A contagem fica no próprio Recusar, que é o que acontece
    /// quando ela chega a zero, e não ocupa espaço novo na tela de confirmação.
    /// </summary>
    private void UpdateApprovalCountdown()
    {
        if (approval == null)
        {
            if (shownApprovalSeconds < 0) return;
            shownApprovalSeconds = -1;
            decline.Text = Strings.T(labels[decline]);
            decline.Invalidate();
            return;
        }
        int seconds = Math.Max(0, (int)Math.Ceiling((approvalDeadline - Environment.TickCount) / 1000.0));
        if (seconds == shownApprovalSeconds) return;
        shownApprovalSeconds = seconds;
        decline.Text = Strings.T("DeclineIn", seconds);
        decline.Invalidate();
    }
    private void UpdateExpiry()
    {
        var running = receiver;
        int seconds = running == null || qr.Image == null ? 0 : (int)Math.Ceiling(running.InvitationRemaining.TotalSeconds);
        if (seconds == shownSeconds) return;
        shownSeconds = seconds;
        qrExpiry.Visible = seconds > 0;
        qrExpiry.Text = seconds > 0 ? Strings.T("ExpiresIn", seconds / 60, seconds % 60) : "";
        // The last half minute turns a darker amber (5.9:1 on white) as a cue to generate a new code.
        qrExpiry.ForeColor = seconds <= 30 ? Color.FromArgb(150, 72, 0) : Color.FromArgb(70, 84, 92);
        qrExpiry.AccessibleName = seconds > 0 ? Strings.T("ExpiresInSpoken", seconds / 60, seconds % 60) : "";
    }

    private void OpenWindow() { Show(); WindowState = FormWindowState.Normal; Activate(); }

    private async void CheckUpdates()
    {
        if (checkingUpdate || approval != null) return;
        checkingUpdate = true;
        Version version = null;
        var previousStatus = statusParts.ToArray();
        SetStatus("CheckingGitHub");
        try
        {
            version = await Task.Run(() => WindowsUpdate.Latest());
            if (IsDisposed || exiting) return;
            if (statusParts.Count == 1 && statusParts[0].Item1 == "CheckingGitHub") RestoreStatus(previousStatus);
            if (approval != null) return;
            if (version <= WindowsUpdate.InstalledVersion)
            {
                Ask(Strings.T("UpToDate"));
                return;
            }
            if (Ask(Strings.T("DownloadVersion", version), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        }
        catch (Exception)
        {
            if (IsDisposed || exiting) return;
            if (statusParts.Count == 1 && statusParts[0].Item1 == "CheckingGitHub") RestoreStatus(previousStatus);
            Ask(Strings.T("CheckFailed"));
            return;
        }
        finally { checkingUpdate = false; }
        ImportUpdate(version);
    }

    private async void ImportUpdate(Version online = null)
    {
        if (checkingUpdate) return;
        if (receiver != null)
        {
            if (Ask(Strings.T("PauseToInstall"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Pause("PausedUpdateLater");
        }
        using (var picker = new OpenFileDialog { Filter = Strings.T("UpdateFileType") + " (*.twupdate)|*.twupdate", RestoreDirectory = true,
            Title = Strings.T("ImportTitle", WindowsUpdate.InstalledVersion.ToString(3)) })
        {
            if (online == null && picker.ShowDialog(this) != DialogResult.OK) return;
            checkingUpdate = true;
            stop.Enabled = false;
            SetStatus(online == null ? "VerifyingFile" : "DownloadingUpdate");
            OfflineUpdate update = null;
            try
            {
                string filename = picker.FileName;
                update = await Task.Run(() => online == null ? WindowsUpdate.Verify(filename) : WindowsUpdate.DownloadVerified(online));
                if (IsDisposed || exiting) return;
                if (Ask(Strings.T("OpenInstaller", update.Version), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    approvedInstaller = update.Installer;
                    exiting = true;
                    Close();
                }
                else SetStatus("UpdateCancelled");
            }
            catch (Exception error)
            {
                if (!IsDisposed) SetStatus(error is InvalidDataException && Strings.Has(error.Message) ? error.Message : "UpdateVerifyFailed");
            }
            finally
            {
                if (update != null && approvedInstaller != update.Installer)
                {
                    try { File.Delete(update.Installer); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                checkingUpdate = false;
                if (!IsDisposed) stop.Enabled = true;
            }
        }
    }

    private void StartReceiver()
    {
        if (sessionLocked || receiver != null) return;
        var selected = network.SelectedItem as IPAddress;
        if (selected == null)
        {
            try { selected = store.ReadAddress(); }
            catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
        }
        network.Items.Clear();
        network.Items.AddRange(Receiver.LocalAddresses());
        if (network.Items.Count == 0)
        {
            SetStatus("ConnectNetwork");
            SetStopPaused(true);
            return;
        }
        network.SelectedIndex = Math.Max(0, network.Items.IndexOf(selected ?? IPAddress.None));
        listeningAddress = (IPAddress)network.SelectedItem;
        try { receiver = new Receiver(listeningAddress, store); }
        catch (Exception error)
        {
            SetStatus("ReceiverStartFailed");
            SetStopPaused(true);
            System.Diagnostics.Debug.WriteLine(error);
            return;
        }
        var running = receiver;
        SetHeading("HeadingWaiting");
        SetStopPaused(false);
        start.Enabled = true;
        SetStatus(store.HasPhone ? "AvailablePaired" : "AvailableNew");
        new Thread(() => running.Run(message => Post(() =>
        {
            if (receiver != running) return;
            SetStatus(message);
            if (message == "ReceiverConnected") SetHeading("HeadingConnected");
            if (message == "ReceiverDisconnected") SetHeading("HeadingWaiting");
        }), (action, text) =>
        {
            if (sessionLocked) return Keyboard.WindowsLocked;
            byte reply = Keyboard.Deliver(action, text);
            if (reply == Keyboard.BlockedByElevatedWindow) Post(() => { if (receiver == running) SetStatus("ElevatedWindow"); });
            return reply;
        }, code => RequestApproval(running, code),
            () => Post(() => { if (receiver == running) Pause("ReceiverStopped"); })))
        { IsBackground = true }.Start();
        WarnAboutNetwork(running, listeningAddress);
        try { store.SaveAddress(listeningAddress); }
        catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
    }

    /// <summary>
    /// Rede Pública ou Firewall barrando o PocketKey fazem o celular dizer "PC não encontrado" sem que o PC perceba nada.
    /// A consulta roda fora da interface e o aviso entra depois da mensagem de disponível.
    /// </summary>
    private void WarnAboutNetwork(Receiver running, IPAddress address)
    {
        string application = Application.ExecutablePath;
        Task.Run(() => NetworkCheck.Inspect(address, application)).ContinueWith(check =>
        {
            if (check.IsFaulted || check.Result == NetworkCheck.Problem.None) return;
            Post(() =>
            {
                if (receiver != running || approval != null || statusParts.Count != 1) return;
                string shown = statusParts[0].Item1;
                if (shown != "AvailablePaired" && shown != "AvailableNew") return;
                // O aviso toma o lugar de "Disponível": se ele vale, o celular não vai conseguir conectar mesmo.
                SetStatus(check.Result == NetworkCheck.Problem.PublicNetwork ? "PublicNetworkWarning" : "FirewallWarning");
            });
        });
    }

    private void ShowInvitation()
    {
        if (receiver == null || sessionLocked) return;
        ResolveApproval(false);
        invitationCode = receiver.IssueInvitation();
        RenderInvitation();
        SetStatus("ScanOrCopy");
    }

    private void RenderInvitation()
    {
        if (invitationCode == null || qr.Width <= 0 || qr.Height <= 0) return;
        using (var generator = new QRCodeGenerator())
        using (var data = generator.CreateQrCode(invitationCode, QRCodeGenerator.ECCLevel.M))
        using (var code = new QRCode(data))
            SetQr(code.GetGraphic(Math.Max(1, Math.Min(qr.Width, qr.Height) / data.ModuleMatrix.Count)));
    }

    private void CopyInvitation()
    {
        if (invitationCode == null || receiver == null || !receiver.HasInvitation || approval != null) return;
        try
        {
            Clipboard.SetText(invitationCode);
            SetStatus("Copied");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            SetStatus("ClipboardBusy");
        }
    }

    private void CancelInvitation()
    {
        ResolveApproval(false);
        if (receiver != null) receiver.CancelInvitation();
        SetQr(null);
        SetStatus("InvitationCancelled");
    }

    private bool RequestApproval(Receiver running, string code)
    {
        var pending = new TaskCompletionSource<bool>();
        Post(() =>
        {
            if (receiver != running || sessionLocked || !running.HasInvitation || pending.Task.IsCompleted)
            {
                pending.TrySetResult(false);
                return;
            }
            approval = pending;
            approvalDeadline = Environment.TickCount + 25000;
            shownApprovalSeconds = -1;
            UpdateApprovalCountdown();
            approvalReplaces = store.HasPhone;
            approvalCodeValue = code;
            approvalCode.Text = code;
            RenderApprovalText();
            approvalWindowWasVisible = Visible && WindowState != FormWindowState.Minimized;
            approvalReturnWindow = GetForegroundWindow();
            approvalReturnProcess = 0;
            if (approvalReturnWindow == Handle) approvalReturnWindow = IntPtr.Zero;
            if (approvalReturnWindow != IntPtr.Zero) GetWindowThreadProcessId(approvalReturnWindow, out approvalReturnProcess);
            ShowApproval(true);
            OpenWindow();
            // Enter must never approve by accident: the safe choice holds the focus.
            ActiveControl = decline;
        });
        if (pending.Task.Wait(TimeSpan.FromSeconds(25))) return pending.Task.Result;
        pending.TrySetResult(false);
        Post(() => { if (approval == pending) ResolveApproval(false, true); });
        return false;
    }

    private void ShowApproval(bool visible)
    {
        showingApproval = visible;
        approvalHeading.Visible = visible;
        heading.Visible = status.Visible = networkLabel.Visible = network.Visible = start.Visible =
            copyInvitation.Visible = !visible;
        cancelInvitation.Visible = !visible;
        deviceMark.Invalidate();
        approvalText.Visible = approvalCode.Visible = approve.Visible = decline.Visible = visible;
        qrCard.Visible = !visible;
        copyInvitation.Enabled = cancelInvitation.Enabled = !visible && invitationCode != null;
        ArrangeControls();
    }

    private void ResolveApproval(bool accepted, bool returnFocus = false)
    {
        var pending = approval;
        approval = null;
        ShowApproval(false);
        if (pending == null) return;
        SetQr(null);
        if (!accepted && receiver != null) receiver.CancelInvitation();
        SetStatus(accepted ? "Confirming" : "DeclinedOrExpired");
        pending.TrySetResult(accepted);
        if (returnFocus) ReturnFocusAfterApproval();
    }

    /// <summary>
    /// Ao esconder os botões da confirmação o WinForms passaria o foco para Pausar, e o primeiro Enter do celular
    /// encerraria a sessão. O foco volta para a janela em que a pessoa estava; se ela fechou, o PocketKey sai da frente.
    /// </summary>
    private void ReturnFocusAfterApproval()
    {
        ActiveControl = network;
        IntPtr target = approvalReturnWindow;
        approvalReturnWindow = IntPtr.Zero;
        uint process = 0;
        bool sameWindow = target != IntPtr.Zero && IsWindow(target) &&
            GetWindowThreadProcessId(target, out process) != 0 && process == approvalReturnProcess;
        if (!approvalWindowWasVisible) Hide();
        if (sameWindow) SetForegroundWindow(target);
        else AppendStatus("ClickTargetField");
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    /// <summary>
    /// Versão, resumo de privacidade e as licenças do PocketKey (MIT) e do QRCoder (MIT). Os textos das licenças vão
    /// embutidos no executável pelo build e ficam em inglês, que é o texto que vale.
    /// </summary>
    private void ShowAbout()
    {
        var text = new System.Text.StringBuilder();
        text.Append(AppName).Append(' ').Append(WindowsUpdate.InstalledVersion.ToString(3)).Append("\r\n\r\n");
        text.Append(Strings.T("AboutPrivacy")).Append("\r\n\r\n");
        AppendLicense(text, AppName + " — MIT License", "TecladoWiFi.License.txt");
        AppendLicense(text, "QRCoder — MIT License", "TecladoWiFi.QRCoderLicense.txt");
        bool contrast = SystemInformation.HighContrast;
        using (var dialog = new Form())
        {
            dialog.Text = Strings.T("AboutLicenses");
            dialog.Icon = Icon;
            dialog.ShowInTaskbar = false;
            dialog.MinimizeBox = dialog.MaximizeBox = false;
            dialog.StartPosition = Visible ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            dialog.ClientSize = new Size(Pixel(560), Pixel(480));
            dialog.MinimumSize = new Size(Pixel(360), Pixel(300));
            dialog.Padding = new Padding(Pixel(16));
            dialog.RightToLeft = RightToLeft;
            var box = new TextBox
            {
                Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10),
                Text = text.ToString(), TabStop = false,
            };
            var close = new Button { Text = Strings.T("Close"), Dock = DockStyle.Bottom, Height = Pixel(40), DialogResult = DialogResult.OK };
            var gap = new Panel { Dock = DockStyle.Bottom, Height = Pixel(12) };
            if (!contrast)
            {
                dialog.BackColor = box.BackColor = Ink;
                box.ForeColor = TextColor;
                close.BackColor = Raised;
                close.ForeColor = TextColor;
                close.FlatStyle = FlatStyle.Flat;
                close.FlatAppearance.BorderColor = Border;
            }
            dialog.Controls.Add(box);
            dialog.Controls.Add(gap);
            dialog.Controls.Add(close);
            dialog.AcceptButton = dialog.CancelButton = close;
            dialog.Shown += (sender, args) => { close.Focus(); box.Select(0, 0); };
            dialog.ShowDialog(Visible ? this : null);
        }
    }

    private static void AppendLicense(System.Text.StringBuilder text, string title, string resource)
    {
        text.Append("──────────\r\n").Append(title).Append("\r\n\r\n");
        using (var stream = typeof(App).Assembly.GetManifestResourceStream(resource))
        {
            if (stream == null) text.Append("—");
            else using (var reader = new StreamReader(stream))
            {
                // Cada parágrafo vira uma linha só, sem os recuos: a janela pode ser redimensionada.
                string license = reader.ReadToEnd().Replace("\r\n", "\n").Trim();
                license = System.Text.RegularExpressions.Regex.Replace(license, "^[ \t]+", "", System.Text.RegularExpressions.RegexOptions.Multiline);
                license = System.Text.RegularExpressions.Regex.Replace(license, "(?<!\n)\n(?!\n)", " ");
                license = System.Text.RegularExpressions.Regex.Replace(license, "[ \t]{2,}", " ");
                text.Append(license.Replace("\n", "\r\n"));
            }
        }
        text.Append("\r\n\r\n");
    }

    private void TogglePause()
    {
        if (receiver == null) StartReceiver();
        else Pause("PausedResume");
    }

    // Pausa automática da rede que caiu, desfeita sozinha quando o mesmo endereço volta. Uma pausa pelo botão zera
    // isso: só a pessoa retoma o que ela mesma pausou.
    private IPAddress resumeOnAddress;

    /// <param name="message">Chave da mensagem de status; null deixa a linha vazia.</param>
    private void Pause(string message)
    {
        resumeOnAddress = null;
        var running = receiver;
        receiver = null;
        listeningAddress = null;
        if (running != null) running.Dispose();
        ResolveApproval(false);
        SetQr(null);
        start.Enabled = false;
        SetStopPaused(true);
        SetHeading("HeadingPaused");
        SetStatus(message);
    }

    private void RemovePhone()
    {
        if (!store.HasPhone || Ask(Strings.T("RemovePhoneQuestion"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Pause("Paused");
        try
        {
            store.Revoke();
            SetStatus("PhoneRemoved");
        }
        catch (IOException) { SetStatus("PhoneRemoveFailed"); }
        catch (UnauthorizedAccessException) { SetStatus("PhoneRemoveFailed"); }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs args)
    {
        if (args.Reason == SessionSwitchReason.SessionLogoff)
        {
            sessionLocked = true;
            Post(() => Pause("WindowsLocked"));
        }
        else if (args.Reason == SessionSwitchReason.SessionLock)
        {
            // O receptor continua aberto, mas não digita: o Windows não deixa digitar na tela de bloqueio. O celular
            // recebe a resposta "PC bloqueado" e volta a digitar sozinho quando a pessoa desbloqueia.
            sessionLocked = true;
            Post(() =>
            {
                ResolveApproval(false);
                if (receiver != null) receiver.CancelInvitation();
                SetQr(null);
            });
        }
        else if (args.Reason == SessionSwitchReason.SessionUnlock)
        {
            sessionLocked = false;
            Post(() =>
            {
                if (receiver == null && resumeOnAddress != null && Array.IndexOf(Receiver.LocalAddresses(), resumeOnAddress) >= 0)
                {
                    resumeOnAddress = null;
                    StartReceiver();
                }
            });
        }
    }

    private void OnNetworkChanged(object sender, EventArgs args)
    {
        Post(() =>
        {
            var available = Receiver.LocalAddresses();
            if (listeningAddress != null && Array.IndexOf(available, listeningAddress) < 0)
            {
                var lost = listeningAddress;
                Pause("NetworkChanged");
                resumeOnAddress = lost;
            }
            // O Wi-Fi caiu e voltou com o mesmo endereço: o celular continua sabendo onde achar o PC.
            else if (receiver == null && resumeOnAddress != null && !sessionLocked && Array.IndexOf(available, resumeOnAddress) >= 0)
            {
                resumeOnAddress = null;
                StartReceiver();
            }
        });
    }

    private void Post(Action action)
    {
        try { BeginInvoke(action); }
        catch (InvalidOperationException) { }
    }

    private void SetQr(Image image)
    {
        var oldImage = qr.Image;
        qr.Image = image;
        qr.Visible = image != null;
        qrEmpty.Visible = image == null;
        UpdateExpiry();
        if (image == null) invitationCode = null;
        copyInvitation.Enabled = image != null && approval == null;
        cancelInvitation.Enabled = image != null;
        if (oldImage != null) oldImage.Dispose();
    }
}

/// <summary>Button that tells the painter whether keyboard focus cues should be visible.</summary>
internal sealed class PocketButton : Button
{
    /// <summary>Glifo da Segoe MDL2 Assets desenhado antes do rótulo.</summary>
    internal string Symbol;
    internal bool KeyboardCues { get { return ShowFocusCues; } }
    protected override bool ShowFocusCues { get { return Focused && base.ShowFocusCues; } }
}

/// <summary>Owner-drawn combo box whose frame and chevron follow the dark palette instead of the light system border.</summary>
internal sealed class DarkComboBox : ComboBox
{
    internal Color Frame = Color.FromArgb(88, 112, 125);
    internal Color Accent = Color.FromArgb(145, 241, 205);
    internal Color Glyph = Color.FromArgb(238, 246, 244);

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x000F) PaintFrame();
    }

    // The closed box is also redrawn through DrawItem on focus and selection changes, outside WM_PAINT.
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        base.OnDrawItem(e);
        if ((e.State & DrawItemState.ComboBoxEdit) != 0) BeginInvoke(new Action(PaintFrame));
    }

    private void PaintFrame()
    {
        if (IsDisposed || !IsHandleCreated || DrawMode != DrawMode.OwnerDrawFixed || SystemInformation.HighContrast || Parent == null) return;
        using (var g = Graphics.FromHwnd(Handle))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float scale = DeviceDpi / 96f;
            int arrow = (int)(34 * scale), d = (int)(12 * scale);
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var fill = new SolidBrush(BackColor))
                g.FillRectangle(fill, Width - arrow - 2, 0, arrow + 2, Height);
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
                path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
                path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
                path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                using (var outside = new Region(new Rectangle(0, 0, Width, Height)))
                using (var parent = new SolidBrush(Parent.BackColor))
                {
                    outside.Exclude(path);
                    g.FillRegion(parent, outside);
                }
                using (var pen = new Pen(Focused ? Accent : Frame, Focused ? 2 * scale : scale)) g.DrawPath(pen, path);
            }
            float cx = Width - arrow / 2f - 2 * scale, cy = Height / 2f;
            using (var pen = new Pen(Glyph, 1.7f * scale))
            {
                pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
                g.DrawLines(pen, new[] { new PointF(cx - 6 * scale, cy - 3 * scale), new PointF(cx, cy + 3 * scale),
                    new PointF(cx + 6 * scale, cy - 3 * scale) });
            }
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}

/// <summary>Dark menus for the Celular, Atualizações and tray menus, so they no longer flash the light system theme.</summary>
internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    private static readonly Color Text = Color.FromArgb(238, 246, 244);
    private static readonly Color Disabled = Color.FromArgb(132, 153, 161);

    internal DarkMenuRenderer() : base(new Palette()) { RoundedEdges = false; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Text : Disabled;
        base.OnRenderItemText(e);
    }

    private sealed class Palette : ProfessionalColorTable
    {
        private static readonly Color Menu = Color.FromArgb(24, 39, 49);
        private static readonly Color Hover = Color.FromArgb(40, 62, 74);
        private static readonly Color Edge = Color.FromArgb(88, 112, 125);
        public override Color ToolStripDropDownBackground { get { return Menu; } }
        public override Color ImageMarginGradientBegin { get { return Menu; } }
        public override Color ImageMarginGradientMiddle { get { return Menu; } }
        public override Color ImageMarginGradientEnd { get { return Menu; } }
        public override Color MenuBorder { get { return Edge; } }
        public override Color MenuItemBorder { get { return Hover; } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
        public override Color SeparatorDark { get { return Edge; } }
        public override Color SeparatorLight { get { return Menu; } }
    }
}
