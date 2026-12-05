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
    private readonly ComboBox network = new ComboBox();
    private readonly Panel qrCard = new Panel();
    private readonly Label approvalHeading = new Label();
    private readonly Panel deviceMark = new Panel();
    private readonly Panel footerLine = new Panel();
    private readonly Panel columnLine = new Panel();
    private readonly Label brand = new Label();
    private bool showingApproval;
    private readonly Label qrTitle = new Label();
    private readonly Label qrEmpty = new Label();
    private readonly Label heading = new Label();
    private readonly Label networkLabel = new Label();
    private readonly PictureBox qr = new PictureBox();
    private readonly Label status = new Label();
    private readonly Button stop = new Button();
    private readonly Button start = new Button();
    private readonly Button remove = new Button();
    private readonly Button copyInvitation = new Button();
    private readonly Button cancelInvitation = new Button();
    private readonly Label approvalText = new Label();
    private readonly Label approvalCode = new Label();
    private readonly Panel pairingPulse = new Panel();
    private readonly Button approve = new Button();
    private readonly Button decline = new Button();
    private readonly Button updates = new Button();
    private readonly ContextMenuStrip phoneMenu = new ContextMenuStrip();
    private readonly ContextMenuStrip updatesMenu = new ContextMenuStrip();
    private readonly NotifyIcon tray = new NotifyIcon();
    private readonly Icon pocketIcon = CreatePocketIcon();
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
    private int pulseStep;

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using (var instance = new Mutex(true, @"Local\TecladoWiFi.Receiver", out first))
        {
            if (first)
            {
                using (var app = new App())
                {
                    Application.Run(app);
                    if (app.approvedInstaller != null)
                    {
                        try { WindowsUpdate.Launch(app.approvedInstaller); }
                        catch (Exception)
                        {
                            MessageBox.Show("Não foi possível abrir o Windows Installer. Abra o PocketKey e importe novamente.",
                                AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            }
            else MessageBox.Show("O PocketKey já está aberto. Procure o ícone perto do relógio.", AppName);
        }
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
        StartPosition = FormStartPosition.CenterScreen;
        bool contrast = SystemInformation.HighContrast;
        BackColor = contrast ? SystemColors.Window : Ink;
        ForeColor = contrast ? SystemColors.WindowText : TextColor;
        Font = new Font("Segoe UI", 10);
        heading.Text = "Conexão do PC";
        heading.Font = new Font("Segoe UI", 21, FontStyle.Bold);
        approvalHeading.Text = "Confirme o pareamento";
        approvalHeading.Font = heading.Font;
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
            args.Graphics.DrawImage(brand.Image, 0, Pixel(6), Pixel(32), Pixel(32));
            TextRenderer.DrawText(args.Graphics, brand.Text, brand.Font, new Rectangle(Pixel(39),0,brand.Width-Pixel(39),brand.Height),
                brand.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        };
        network.Font = new Font("Segoe UI", 13);
        network.ItemHeight = Pixel(32);
        heading.TextAlign = ContentAlignment.MiddleCenter;
        networkLabel.Text = "Rede local";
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
        network.AccessibleName = "Endereço do PC na rede";
        network.SelectionChangeCommitted += (sender, args) => Pause("Rede selecionada. Clique em Retomar para ativar.");
        Configure(start, "Gerar QR code", ShowInvitation, true);
        start.Enabled = false;
        qrCard.BackColor = SystemColors.Window;
        qrTitle.Text = "Parear celular";
        qrTitle.ForeColor = SystemColors.WindowText;
        qrTitle.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        qrTitle.TextAlign = ContentAlignment.MiddleCenter;
        qrEmpty.Text = "Nenhum convite ativo";
        qrEmpty.ForeColor = SystemColors.GrayText;
        qrEmpty.TextAlign = ContentAlignment.MiddleCenter;
        qrCard.Controls.AddRange(new Control[] { qrTitle, qr, qrEmpty });
        qr.Visible = false;
        qr.SizeMode = PictureBoxSizeMode.CenterImage;
        qr.AccessibleName = "QR code de pareamento";
        qr.SizeChanged += (sender, args) => RenderInvitation();
        Configure(copyInvitation, "Copiar código", CopyInvitation);
        Configure(cancelInvitation, "Cancelar QR", CancelInvitation);
        copyInvitation.Enabled = cancelInvitation.Enabled = false;
        Configure(stop, "Pausar", TogglePause);
        Configure(remove, "Celular", () => phoneMenu.Show(remove, new Point(0, remove.Height)));
        Configure(updates, "Atualizações", () => updatesMenu.Show(updates, new Point(0, updates.Height)));
        approvalText.TextAlign = ContentAlignment.MiddleCenter;
        approvalText.Font = new Font("Segoe UI", 11);
        approvalCode.Font = new Font("Segoe UI", 40, FontStyle.Bold);
        approvalCode.TextAlign = ContentAlignment.MiddleCenter;
        approvalCode.BackColor = contrast ? SystemColors.Control : Surface;
        pairingPulse.Paint += (sender, args) => PaintPairingPulse(args.Graphics);
        Configure(approve, "Confirmar código", () => ResolveApproval(true), true);
        Configure(decline, "Recusar", () => ResolveApproval(false));
        Controls.AddRange(new Control[] { heading, status, networkLabel, network, start, copyInvitation, cancelInvitation,
            qrCard, brand, columnLine, approvalHeading, deviceMark, footerLine, approvalText, pairingPulse, approvalCode, approve, decline, stop, remove, updates });
        foreach (Control control in Controls)
            if (!contrast && (control is Button || control == approvalCode || control == qrCard))
                control.SizeChanged += RoundCorners;
        ClientSizeChanged += (sender, args) => ArrangeControls();
        ArrangeControls();
        ShowApproval(false);
        var menuInvite = phoneMenu.Items.Add("Gerar QR code", null, (sender, args) => ShowInvitation());
        var menuCancel = phoneMenu.Items.Add("Cancelar QR", null, (sender, args) => CancelInvitation());
        var menuForget = phoneMenu.Items.Add("Remover celular", null, (sender, args) => RemovePhone());
        phoneMenu.Opening += (sender, args) =>
        {
            menuInvite.Enabled = start.Enabled && approval == null;
            menuForget.Enabled = store.HasPhone;
            menuCancel.Enabled = invitationCode != null && approval == null;
        };
        var menuImport = updatesMenu.Items.Add("Importar arquivo", null, (sender, args) => ImportUpdate());
        var menuCheck = updatesMenu.Items.Add("Verificar atualizações", null, (sender, args) => CheckUpdates());
        updatesMenu.Opening += (sender, args) => menuCheck.Enabled = menuImport.Enabled = !checkingUpdate && approval == null;
        updatesMenu.Items.Add("Versão " + WindowsUpdate.InstalledVersion.ToString(3)).Enabled = false;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir", null, (sender, args) => OpenWindow());
        menu.Items.Add("Pausar", null, (sender, args) => Pause("Teclado pausado. Clique em Retomar para conectar."));
        menu.Items.Add("Remover celular", null, (sender, args) => RemovePhone());
        menu.Items.Add("Importar atualização", null, (sender, args) => ImportUpdate());
        menu.Items.Add("Sair", null, (sender, args) => { exiting = true; Close(); });
        tray.Icon = pocketIcon;
        tray.Text = AppName;
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (sender, args) => OpenWindow();
        tray.Visible = true;
        timer.Tick += (sender, args) =>
        {
            if (approval != null && SystemInformation.IsMenuAnimationEnabled)
            {
                pulseStep = (pulseStep + 1) % 3;
                pairingPulse.Invalidate();
            }
            if (receiver == null || receiver.HasInvitation) return;
            if (approval != null) ResolveApproval(false);
            if (qr.Image == null) return;
            SetQr(null);
            status.Text = "O QR code expirou. Gere um novo para parear.";
        };
        KeyPreview = true;
        KeyDown += (sender, args) =>
        {
            if (args.KeyCode != Keys.Escape || invitationCode == null) return;
            CancelInvitation();
            args.Handled = args.SuppressKeyPress = true;
        };
        timer.Start();
        Shown += (sender, args) => StartReceiver();
        FormClosing += (sender, args) =>
        {
            if (!exiting && args.CloseReason == CloseReason.UserClosing) { args.Cancel = true; Hide(); }
        };
        FormClosed += (sender, args) =>
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
            Pause("");
            timer.Dispose();
            tray.Dispose();
            pocketIcon.Dispose();
            menu.Dispose();
            phoneMenu.Dispose();
            updatesMenu.Dispose();
        };
        SystemEvents.SessionSwitch += OnSessionSwitch;
        NetworkChange.NetworkAddressChanged += OnNetworkChanged;
    }

    private static void Configure(Button button, string text, Action action, bool primary = false)
    {
        button.Text = text;
        if (SystemInformation.HighContrast) button.UseVisualStyleBackColor = true;
        else
        {
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = primary ? Mint : Raised;
            button.ForeColor = primary ? Ink : TextColor;
            button.FlatAppearance.BorderColor = Color.FromArgb(82, 105, 118);
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.Font = new Font("Segoe UI", primary ? 14 : 12, primary ? FontStyle.Bold : FontStyle.Regular);
            switch (text)
            {
                case "Copiar código": button.Tag = "\uE8C8"; break;
                case "Pausar": button.Tag = "\uE769"; break;
                case "Celular": button.Tag = "\uE8EA"; break;
                case "Atualizações": button.Tag = "\uE713"; break;
            }
            button.Paint += PaintButton;
        }
        button.Click += (sender, args) => action();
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
        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(primary ? fill : Muted))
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
        string symbol = button.Tag as string;
        if (symbol != null)
        {
            if (button.Text == "Retomar") symbol = "\uE768";
            using (var iconFont = new Font("Segoe MDL2 Assets", button.Font.Size + 1))
            {
                int size = TextRenderer.MeasureText(args.Graphics, symbol, iconFont).Width;
                int textWidth = TextRenderer.MeasureText(args.Graphics, button.Text, button.Font).Width;
                int margin = (label.Width - textWidth - size) / 2;
                if (margin >= 3)
                {
                    TextRenderer.DrawText(args.Graphics, symbol, iconFont, new Rectangle(margin, 0, size, height), button.Enabled ? button.ForeColor : Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                    label = new Rectangle(margin + size, 0, textWidth, height);
                }
            }
        }
        TextRenderer.DrawText(args.Graphics, button.Text, button.Font, label,
            button.Enabled ? button.ForeColor : primary ? Raised : Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (button.Focused) ControlPaint.DrawFocusRectangle(args.Graphics, Rectangle.Inflate(button.ClientRectangle, -5, -5), button.ForeColor, fill);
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
            for (int i = 0; i < 3; i++) g.FillEllipse(dots, 43 + 14*i, 17, 5, 5);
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
        bool selected = (args.State & DrawItemState.Selected) != 0;
        using (var fill = new SolidBrush(selected ? Raised : Surface)) args.Graphics.FillRectangle(fill, args.Bounds);
        var item = args.Index >= 0 ? network.Items[args.Index] : network.SelectedItem;
        if (item != null) TextRenderer.DrawText(args.Graphics, item.ToString(), network.Font, args.Bounds, TextColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        args.DrawFocusRectangle();
    }

    private static Icon CreatePocketIcon()
    {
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
            int footerY = cardY + qrSize + 72;
            if (wide) footerY = Math.Max(footerY, ClientSize.Height * 96 / DeviceDpi - 62);
            int bodyTop = wide ? 56 : 0;
            Place(deviceMark, 24, showingApproval ? 22 : 10, showingApproval ? full : column, 46);
            deviceMark.Visible = wide || showingApproval;
            Place(heading, 24, 8 + bodyTop, column, 44);
            Place(status, 24, 53 + bodyTop, column, 42);
            Place(networkLabel, 24, 150, column, 24);
            Place(network, 24, 176, column, 34);
            Place(start, 24, 222, column, 44);
            int small = (column - 10) / 2;
            Place(copyInvitation, 24, 276, column, 42);
            Place(cancelInvitation, 34 + small, 276, column - small - 10, 42);
            if (!wide) { cardY += 22; footerY += 22; }
            if (wide) cardY = 40;
            Place(columnLine, cardX - 14, 16, 1, qrSize + 100);
            columnLine.Visible = wide && !showingApproval;
            Place(qrCard, cardX, cardY, cardWidth, qrSize + 60);
            Place(qrTitle, 10, 10, cardWidth - 20, 36);
            Place(qr, (cardWidth - qrSize) / 2, 48, qrSize, qrSize);
            Place(qrEmpty, 12, 48, cardWidth - 24, qrSize);
            int decisionWidth = Math.Min(430, full), decisionX = 24 + (full - decisionWidth) / 2;
            Place(approvalHeading, 24, 76, full, 65);
            Place(pairingPulse, decisionX, 146, decisionWidth, 26);
            Place(approvalCode, decisionX + 12, 185, decisionWidth - 24, 82);
            Place(approvalText, decisionX, 271, decisionWidth, 53);
            Place(approve, decisionX, 334, decisionWidth, 46);
            Place(decline, decisionX, 391, decisionWidth, 46);
            if (showingApproval) footerY = Math.Max(468, ClientSize.Height * 96 / DeviceDpi - 62);
            else if (wide) footerY = Math.Max(footerY, cardY + qrSize + 84);
            int headerHeight = 54;
            Place(brand, 24, 0, full, 44);
            foreach (Control item in new Control[] {deviceMark, heading, status, networkLabel, network, start, copyInvitation,
                     qrCard, columnLine, approvalHeading, pairingPulse, approvalCode, approvalText, approve, decline})
                item.Top += Pixel(headerHeight);
            footerY = Math.Max(footerY, (showingApproval ? 460 : cardY + qrSize + 76) + headerHeight);
            Place(footerLine, 0, footerY - 14, width + 18, 1);
            if (wide)
            {
                int third = (full - 20) / 3;
                Place(stop, 24, footerY, third, 44);
                Place(remove, 34 + third, footerY, third, 44);
                Place(updates, 44 + 2 * third, footerY, full - 20 - 2 * third, 44);
            }
            else
            {
                Place(stop, 24, footerY, small, 44);
                Place(remove, 34 + small, footerY, full - small - 10, 44);
                Place(updates, 24, footerY + 52, full, 44);
            }
            AutoScrollMinSize = new Size(Pixel(324), Pixel(footerY + (wide ? 62 : 114)));
        }
        finally { ResumeLayout(); arranging = false; }
    }

    private void PaintPairingPulse(Graphics graphics)
    {
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int diameter = Pixel(8);
        int gap = Pixel(17);
        bool staticPulse = !SystemInformation.IsMenuAnimationEnabled || SystemInformation.HighContrast;
        for (int dot = 0; dot < 3; dot++)
        {
            Color color = SystemInformation.HighContrast ? SystemColors.WindowText
                : staticPulse || dot == pulseStep ? Mint : Color.FromArgb(86, 130, 124);
            using (var brush = new SolidBrush(color))
                graphics.FillEllipse(brush, pairingPulse.Width / 2 - diameter / 2 + (dot - 1) * gap,
                    (pairingPulse.Height - diameter) / 2, diameter, diameter);
        }
    }

    private void OpenWindow() { Show(); WindowState = FormWindowState.Normal; Activate(); }

    private async void CheckUpdates()
    {
        if (checkingUpdate || approval != null) return;
        checkingUpdate = true;
        Version version = null;
        try
        {
            version = await Task.Run(() => WindowsUpdate.Latest());
            if (IsDisposed || exiting || approval != null) return;
            if (version <= WindowsUpdate.InstalledVersion)
            {
                MessageBox.Show(this, "Você já usa a versão mais recente.", Text);
                return;
            }
            if (MessageBox.Show(this, "Baixar a versão " + version + " do PocketKey?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        }
        catch (Exception)
        {
            if (!IsDisposed && !exiting) MessageBox.Show(this, "Não foi possível consultar a versão no GitHub.", Text);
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
            if (MessageBox.Show(this, "Pausar o teclado remoto para importar uma atualização?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Pause("Teclado pausado. Use Retomar se decidir atualizar depois.");
        }
        using (var picker = new OpenFileDialog { Filter = "Atualização do PocketKey (*.twupdate)|*.twupdate", RestoreDirectory = true,
            Title = "Importar atualização - versão instalada " + WindowsUpdate.InstalledVersion.ToString(3) })
        {
            if (online == null && picker.ShowDialog(this) != DialogResult.OK) return;
            checkingUpdate = true;
            stop.Enabled = false;
            status.Text = online == null ? "Verificando o arquivo de atualização…" : "Baixando e verificando a atualização…";
            OfflineUpdate update = null;
            try
            {
                string filename = picker.FileName;
                update = await Task.Run(() => online == null ? WindowsUpdate.Verify(filename) : WindowsUpdate.DownloadVerified(online));
                if (IsDisposed || exiting) return;
                if (MessageBox.Show(this, "Versão " + update.Version + " verificada. Abrir o instalador do Windows?", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    approvedInstaller = update.Installer;
                    exiting = true;
                    Close();
                }
                else status.Text = "Atualização cancelada. A versão atual continua disponível.";
            }
            catch (Exception error)
            {
                if (!IsDisposed) status.Text = error is InvalidDataException ? error.Message : "Não foi possível verificar o arquivo de atualização.";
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
            status.Text = "Conecte o PC à rede local e clique em Retomar.";
            stop.Text = "Retomar";
            return;
        }
        network.SelectedIndex = Math.Max(0, network.Items.IndexOf(selected ?? IPAddress.None));
        listeningAddress = (IPAddress)network.SelectedItem;
        try { receiver = new Receiver(listeningAddress, store); }
        catch (Exception error)
        {
            status.Text = "Não foi possível iniciar o receptor seguro. Confira o endereço e tente Retomar.";
            stop.Text = "Retomar";
            System.Diagnostics.Debug.WriteLine(error);
            return;
        }
        var running = receiver;
        heading.Text = "Aguardando conexão";
        stop.Text = "Pausar";
        start.Enabled = true;
        status.Text = store.HasPhone ? "Disponível. Toque em Conectar ao meu PC no Android."
            : "Disponível. Gere um QR code para autorizar o Android.";
        new Thread(() => running.Run(message => Post(() =>
        {
            if (receiver != running) return;
            status.Text = message;
            if (message.StartsWith("Celular conectado", StringComparison.Ordinal)) heading.Text = "Celular conectado";
            if (message.StartsWith("Celular desconectado", StringComparison.Ordinal)) heading.Text = "Aguardando conexão";
        }), (action, text) => !sessionLocked && Keyboard.Type(action, text), code => RequestApproval(running, code)))
        { IsBackground = true }.Start();
        try { store.SaveAddress(listeningAddress); }
        catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
    }

    private void ShowInvitation()
    {
        if (receiver == null || sessionLocked) return;
        ResolveApproval(false);
        invitationCode = receiver.IssueInvitation();
        RenderInvitation();
        status.Text = "Escaneie o QR no Android ou copie o código. O convite vence em cinco minutos.";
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
            status.Text = "Copiado. Transfira o código somente para o celular que vai parear.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            status.Text = "A área de transferência está ocupada. Tente copiar de novo.";
        }
    }

    private void CancelInvitation()
    {
        ResolveApproval(false);
        if (receiver != null) receiver.CancelInvitation();
        SetQr(null);
        status.Text = "Convite cancelado. Gere outro QR quando quiser parear.";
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
            approvalText.Text = store.HasPhone ? "Compare com o código no celular. Confirmar substitui o celular autorizado."
                : "Confirme o pareamento comparando o código no celular.";
            approvalCode.Text = code;
            approvalCode.AccessibleName = "Código de confirmação " + string.Join(" ", code.ToCharArray());
            ShowApproval(true);
            OpenWindow();
        });
        if (pending.Task.Wait(TimeSpan.FromSeconds(25))) return pending.Task.Result;
        pending.TrySetResult(false);
        Post(() => { if (approval == pending) ResolveApproval(false); });
        return false;
    }

    private void ShowApproval(bool visible)
    {
        showingApproval = visible;
        approvalHeading.Visible = visible;
        heading.Visible = status.Visible = networkLabel.Visible = network.Visible = start.Visible =
            copyInvitation.Visible = !visible;
        cancelInvitation.Visible = false;
        deviceMark.Invalidate();
        approvalText.Visible = approvalCode.Visible = pairingPulse.Visible = approve.Visible = decline.Visible = visible;
        qrCard.Visible = !visible;
        copyInvitation.Enabled = !visible && invitationCode != null;
        ArrangeControls();
    }

    private void ResolveApproval(bool accepted)
    {
        var pending = approval;
        approval = null;
        ShowApproval(false);
        if (pending == null) return;
        SetQr(null);
        if (!accepted && receiver != null) receiver.CancelInvitation();
        status.Text = accepted ? "Confirmando o pareamento…" : "Solicitação recusada ou expirada. Gere outro QR code.";
        pending.TrySetResult(accepted);
    }

    private void TogglePause()
    {
        if (receiver == null) StartReceiver();
        else Pause("Teclado pausado. Clique em Retomar para conectar.");
    }

    private void Pause(string message)
    {
        var running = receiver;
        receiver = null;
        listeningAddress = null;
        if (running != null) running.Dispose();
        ResolveApproval(false);
        SetQr(null);
        start.Enabled = false;
        stop.Text = "Retomar";
        heading.Text = "Conexão pausada";
        status.Text = message;
    }

    private void RemovePhone()
    {
        if (!store.HasPhone || MessageBox.Show(this, "Remover o acesso do celular autorizado?", Text,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Pause("Teclado pausado.");
        try
        {
            store.Revoke();
            status.Text = "Celular removido. Retome o receptor para gerar outro QR code.";
        }
        catch (IOException) { status.Text = "Não foi possível remover o celular. O receptor continua pausado."; }
        catch (UnauthorizedAccessException) { status.Text = "Não foi possível remover o celular. O receptor continua pausado."; }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs args)
    {
        if (args.Reason == SessionSwitchReason.SessionLock || args.Reason == SessionSwitchReason.SessionLogoff)
        {
            sessionLocked = true;
            Post(() => Pause("Windows bloqueado. Desbloqueie e clique em Retomar."));
        }
        else if (args.Reason == SessionSwitchReason.SessionUnlock) sessionLocked = false;
    }

    private void OnNetworkChanged(object sender, EventArgs args)
    {
        Post(() =>
        {
            if (listeningAddress != null && Array.IndexOf(Receiver.LocalAddresses(), listeningAddress) < 0)
                Pause("Rede alterada. Clique em Retomar para conectar de novo.");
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
        if (image == null) invitationCode = null;
        copyInvitation.Enabled = image != null && approval == null;
        cancelInvitation.Enabled = image != null;
        if (oldImage != null) oldImage.Dispose();
    }
}
