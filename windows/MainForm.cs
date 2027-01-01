using System.Diagnostics;

namespace QuickBeam;

public sealed class MainForm : Form
{
    private readonly ConfigStore _store;
    private readonly DiscoveryService _discovery;
    private readonly PairingState _pairing;
    private readonly TransferServer _server;
    private readonly TransferClient _client;
    private readonly RelayClient _relay;
    private readonly NotifyIcon _tray;
    private readonly Icon _appIcon;

    private readonly Panel _devicesPage = new() { Dock = DockStyle.Fill, BackColor = Theme.Bg };
    private readonly Panel _settingsPage = new() { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
    private readonly RoundedButton _tabDevicesBtn;
    private readonly RoundedButton _tabSettingsBtn;
    private readonly RoundedButton _exitBtn;

    private readonly ListBox _discoveredList = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 9.5f),
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = 58,
        IntegralHeight = false
    };

    private readonly ListBox _pairedList = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 9.5f),
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = 58,
        IntegralHeight = false
    };

    private readonly TextBox _logBox = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        BackColor = Theme.ConsoleBg,
        ForeColor = Theme.TextMuted,
        BorderStyle = BorderStyle.None,
        Font = new Font("Consolas", 9f)
    };

    private readonly Label _subtitleLabel = new()
    {
        AutoSize = true,
        Font = new Font("Segoe UI", 9f),
        ForeColor = Theme.TextMuted,
        BackColor = Color.Transparent
    };

    private readonly Label _pinLabel = new()
    {
        Text = "PIN не активен",
        Font = new Font("Segoe UI Semibold", 10.5f),
        ForeColor = Theme.TextMuted,
        AutoSize = true,
        TextAlign = ContentAlignment.MiddleCenter
    };
    private readonly RoundedCard _pinCard = new()
    {
        CornerRadius = 8,
        FillColor = Theme.SurfaceAlt,
        BorderColor = Theme.Border,
        Padding = new Padding(12, 6, 12, 6),
        AutoSize = true,
        Height = 36
    };

    private readonly Label _ipLabel = new()
    {
        AutoSize = false,
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 9f),
        ForeColor = Theme.TextMuted,
        AutoEllipsis = true,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private readonly Label _relayStatus = new()
    {
        AutoSize = true,
        Font = new Font("Segoe UI Semibold", 9f),
        ForeColor = Theme.TextMuted,
        TextAlign = ContentAlignment.MiddleRight
    };

    private readonly TextBox _nameBox = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 10f),
        BackColor = Theme.ConsoleBg,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle
    };
    private readonly TextBox _dirBox = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        Font = new Font("Segoe UI", 10f),
        BackColor = Theme.ConsoleBg,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle
    };
    private readonly TextBox _relayBox = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 10f),
        BackColor = Theme.ConsoleBg,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle,
        PlaceholderText = "ws://ip:45680/ws (необязательно)"
    };
    private readonly CheckBox _contextMenuChk = new()
    {
        Text = "Добавить «Отправить через QuickBeam» в меню Проводника",
        AutoSize = true,
        Font = new Font("Segoe UI", 9.5f),
        ForeColor = Theme.Text
    };
    private readonly CheckBox _autostartChk = new()
    {
        Text = "Запускать вместе с Windows (свернуто в трей)",
        AutoSize = true,
        Font = new Font("Segoe UI", 9.5f),
        ForeColor = Theme.Text
    };
    private readonly Label _settingsSavedLabel = new()
    {
        AutoSize = true,
        Font = new Font("Segoe UI Semibold", 9.5f),
        ForeColor = Theme.Success,
        Text = ""
    };

    private bool _allowClose;

    public MainForm(
        ConfigStore store,
        DiscoveryService discovery,
        PairingState pairing,
        TransferServer server,
        TransferClient client,
        RelayClient relay,
        bool startInTray)
    {
        _store = store;
        _discovery = discovery;
        _pairing = pairing;
        _server = server;
        _client = client;
        _relay = relay;

        _appIcon = Theme.CreateAppIcon();
        Icon = _appIcon;
        Text = $"QuickBeam — Передача файлов ({_store.Config.DeviceName})";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Width = 900;
        Height = 660;
        MinimumSize = new Size(780, 560);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        _tabDevicesBtn = Theme.MakeButton("Устройства", primary: true, minWidth: 120);
        _tabSettingsBtn = Theme.MakeButton("Настройки", primary: false, minWidth: 115);
        _exitBtn = Theme.MakeButton("Выход", danger: true, minWidth: 88);

        // Tray icon
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Открыть QuickBeam", null, (_, _) => ShowFromTray());
        trayMenu.Items.Add("Отправить файл...", null, (_, _) => PickAndSendFile());
        trayMenu.Items.Add("Открыть папку загрузок", null, (_, _) => OpenDownloads());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Выход", null, (_, _) => ExitApp());

        _tray = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "QuickBeam — Передача файлов",
            ContextMenuStrip = trayMenu,
            Visible = true
        };
        _tray.DoubleClick += (_, _) => ShowFromTray();

        HandleCreated += (_, _) => Theme.ApplyDarkTitleBar(this);

        BuildUi();
        HookEvents();
        RefreshPeers();
        RefreshPaired();
        RefreshIps();

        if (startInTray)
        {
            WindowState = FormWindowState.Minimized;
            ShowInTaskbar = false;
            Load += (_, _) => Hide();
        }
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            RowCount = 2,
            ColumnCount = 1,
            Padding = new Padding(18, 14, 18, 16)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // --- Header ---
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 14)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var iconBox = new PictureBox
        {
            Image = _appIcon.ToBitmap(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(40, 40),
            Margin = new Padding(0, 2, 10, 0),
            BackColor = Color.Transparent
        };
        header.Controls.Add(iconBox, 0, 0);

        var titleStack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0),
            BackColor = Color.Transparent
        };
        titleStack.Controls.Add(new Label
        {
            Text = "QuickBeam — Передача файлов",
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 14.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(0, -2, 0, 0)
        });
        _subtitleLabel.Text = $"{_store.Config.DeviceName}  •  ПК ⇄ Android  •  AES-256-GCM";
        titleStack.Controls.Add(_subtitleLabel);
        header.Controls.Add(titleStack, 1, 0);

        var navPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 4, 0, 0)
        };
        _tabDevicesBtn.Margin = new Padding(0, 0, 8, 0);
        _tabDevicesBtn.Click += (_, _) => SwitchTab(true);
        _tabSettingsBtn.Margin = new Padding(0, 0, 8, 0);
        _tabSettingsBtn.Click += (_, _) => SwitchTab(false);
        _exitBtn.Click += (_, _) => ExitApp();
        navPanel.Controls.Add(_tabDevicesBtn);
        navPanel.Controls.Add(_tabSettingsBtn);
        navPanel.Controls.Add(_exitBtn);
        header.Controls.Add(navPanel, 2, 0);

        root.Controls.Add(header, 0, 0);

        var contentHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        BuildDevicesPage();
        BuildSettingsPage();
        contentHost.Controls.Add(_devicesPage);
        contentHost.Controls.Add(_settingsPage);
        root.Controls.Add(contentHost, 0, 1);

        Controls.Add(root);
    }

    private void SwitchTab(bool showDevices)
    {
        _devicesPage.Visible = showDevices;
        _settingsPage.Visible = !showDevices;

        _tabDevicesBtn.BaseColor = showDevices ? Theme.Primary : Theme.Surface;
        _tabDevicesBtn.HoverColor = showDevices ? Theme.PrimaryHover : Color.FromArgb(42, 57, 80);
        _tabDevicesBtn.BorderColor = showDevices ? Color.Transparent : Theme.Border;

        _tabSettingsBtn.BaseColor = !showDevices ? Theme.Primary : Theme.Surface;
        _tabSettingsBtn.HoverColor = !showDevices ? Theme.PrimaryHover : Color.FromArgb(42, 57, 80);
        _tabSettingsBtn.BorderColor = !showDevices ? Color.Transparent : Theme.Border;

        _tabDevicesBtn.Invalidate();
        _tabSettingsBtn.Invalidate();
    }

    private void BuildDevicesPage()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            RowCount = 4,
            ColumnCount = 2
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // Action bar
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60));    // Devices cards
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));   // Status bar
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));    // Log card

        // Action bar
        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 0, 0, 12),
            BackColor = Theme.Bg
        };
        var sendBtn = Theme.MakeButton("Отправить файл...", primary: true);
        sendBtn.Margin = new Padding(0, 0, 8, 6);
        sendBtn.Click += (_, _) => PickAndSendFile();

        var pairBtn = Theme.MakeButton("Показать PIN");
        pairBtn.Margin = new Padding(0, 0, 8, 6);
        pairBtn.Click += (_, _) => ShowNewPin();

        var connectBtn = Theme.MakeButton("Сопрячь по IP...");
        connectBtn.Margin = new Padding(0, 0, 8, 6);
        connectBtn.Click += async (_, _) => await PairManuallyAsync();

        var openDirBtn = Theme.MakeButton("Папка загрузок");
        openDirBtn.Margin = new Padding(0, 0, 8, 6);
        openDirBtn.Click += (_, _) => OpenDownloads();

        var refreshBtn = Theme.MakeButton("Обновить");
        refreshBtn.Margin = new Padding(0, 0, 12, 6);
        refreshBtn.Click += async (_, _) => await ManualRefreshAsync();

        _pinCard.Controls.Add(_pinLabel);
        _pinLabel.Dock = DockStyle.Fill;
        _pinCard.Margin = new Padding(0, 0, 0, 6);

        actions.Controls.AddRange(new Control[] { sendBtn, pairBtn, connectBtn, openDirBtn, refreshBtn, _pinCard });
        layout.Controls.Add(actions, 0, 0);
        layout.SetColumnSpan(actions, 2);

        // Left card: Discovered peers
        var discCard = new RoundedCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 8) };
        var discLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Theme.Surface };
        discLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        discLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        discLayout.Controls.Add(new Label
        {
            Text = "Найдены в сети",
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(2, 0, 0, 2)
        }, 0, 0);
        _discoveredList.DrawItem += DrawPeerItem;
        _discoveredList.DoubleClick += async (_, _) => await PairSelectedDiscoveredAsync();
        discLayout.Controls.Add(_discoveredList, 0, 1);
        discCard.Controls.Add(discLayout);
        layout.Controls.Add(discCard, 0, 1);

        // Right card: Paired peers
        var pairedCard = new RoundedCard { Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 8) };
        var pairedLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Theme.Surface };
        pairedLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pairedLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pairedLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pairedLayout.Controls.Add(new Label
        {
            Text = "Сопряжённые устройства",
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(2, 0, 0, 2)
        }, 0, 0);
        _pairedList.DrawItem += DrawPairedItem;
        pairedLayout.Controls.Add(_pairedList, 0, 1);

        var rmBtn = Theme.MakeButton("Удалить выбранное", danger: true);
        rmBtn.Anchor = AnchorStyles.Right;
        rmBtn.Margin = new Padding(0, 8, 0, 0);
        rmBtn.Click += (_, _) => RemoveSelectedPeer();
        pairedLayout.Controls.Add(rmBtn, 0, 2);
        pairedCard.Controls.Add(pairedLayout);
        layout.Controls.Add(pairedCard, 1, 1);

        // Status bar
        var statusBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(2, 2, 2, 2)
        };
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusBar.Controls.Add(_ipLabel, 0, 0);
        _relayStatus.Anchor = AnchorStyles.Right;
        _relayStatus.Margin = new Padding(12, 0, 0, 0);
        statusBar.Controls.Add(_relayStatus, 1, 0);
        layout.Controls.Add(statusBar, 0, 2);
        layout.SetColumnSpan(statusBar, 2);

        // Log card
        var logCard = new RoundedCard
        {
            Dock = DockStyle.Fill,
            FillColor = Theme.ConsoleBg,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0)
        };
        var logLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Theme.ConsoleBg };
        logLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        logLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        logLayout.Controls.Add(new Label
        {
            Text = "Журнал событий",
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9f),
            ForeColor = Theme.TextMuted,
            Margin = new Padding(0, 0, 0, 4)
        }, 0, 0);
        logLayout.Controls.Add(_logBox, 0, 1);
        logCard.Controls.Add(logLayout);
        layout.Controls.Add(logCard, 0, 3);
        layout.SetColumnSpan(logCard, 2);

        _devicesPage.Controls.Add(layout);
    }

    private void BuildSettingsPage()
    {
        var card = new RoundedCard
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(24, 20, 24, 22),
            Margin = new Padding(0)
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = Theme.Surface
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _nameBox.Text = _store.Config.DeviceName;
        _dirBox.Text = _store.Config.DownloadDir;
        _relayBox.Text = _store.Config.RelayUrl;
        _contextMenuChk.Checked = ExplorerIntegration.IsContextMenuRegistered();
        _autostartChk.Checked = ExplorerIntegration.IsAutostartEnabled();

        AddSettingRow(grid, 0, "Имя этого ПК:", _nameBox);

        var dirRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Surface,
            Margin = new Padding(0)
        };
        dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        dirRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _dirBox.Margin = new Padding(0, 4, 10, 0);
        var browseBtn = Theme.MakeButton("Обзор...", minWidth: 100);
        browseBtn.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = _dirBox.Text };
            if (dlg.ShowDialog(this) == DialogResult.OK) _dirBox.Text = dlg.SelectedPath;
        };
        dirRow.Controls.Add(_dirBox, 0, 0);
        dirRow.Controls.Add(browseBtn, 1, 0);
        AddSettingRow(grid, 1, "Папка загрузок:", dirRow);

        AddSettingRow(grid, 2, "Relay URL (WAN):", _relayBox);

        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _contextMenuChk.Margin = new Padding(0, 14, 0, 6);
        grid.Controls.Add(_contextMenuChk, 1, 3);

        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _autostartChk.Margin = new Padding(0, 4, 0, 18);
        grid.Controls.Add(_autostartChk, 1, 4);

        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var saveRow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Surface,
            Margin = new Padding(0)
        };
        var saveBtn = Theme.MakeButton("Сохранить настройки", primary: true, minWidth: 190);
        saveBtn.Click += (_, _) => SaveSettings();
        _settingsSavedLabel.Margin = new Padding(14, 9, 0, 0);
        saveRow.Controls.Add(saveBtn);
        saveRow.Controls.Add(_settingsSavedLabel);
        grid.Controls.Add(saveRow, 1, 5);

        card.Controls.Add(grid);
        _settingsPage.Controls.Add(card);
    }

    private static void AddSettingRow(TableLayoutPanel panel, int row, string label, Control control)
    {
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var lbl = new Label
        {
            Text = label,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = Theme.TextMuted,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 8, 12, 10)
        };
        control.Margin = new Padding(0, 4, 0, 10);
        panel.Controls.Add(lbl, 0, row);
        panel.Controls.Add(control, 1, row);
    }

    private void DrawPeerItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _discoveredList.Items.Count) return;
        if (_discoveredList.Items[e.Index] is not DiscoveredPeer p) return;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        DrawListRow(e.Graphics, e.Bounds, selected,
            badge: p.ViaRelay ? "RELAY" : "LAN",
            badgeColor: p.ViaRelay ? Theme.AccentCyan : Theme.Success,
            title: $"{p.Name}  ({p.Platform})",
            subtitle: p.ViaRelay ? "Доступен через интернет (двойной клик для сопряжения)" : $"{p.Address}:{p.Port}  •  двойной клик для сопряжения");
    }

    private void DrawPairedItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _pairedList.Items.Count) return;
        if (_pairedList.Items[e.Index] is not PairedPeer p) return;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        DrawListRow(e.Graphics, e.Bounds, selected,
            badge: p.Platform.ToUpperInvariant(),
            badgeColor: Theme.PrimaryHover,
            title: p.Name,
            subtitle: string.IsNullOrWhiteSpace(p.LastAddress) ? "Ожидает подключения" : $"Последний IP: {p.LastAddress}:{p.LastPort}");
    }

    private static void DrawListRow(Graphics g, Rectangle bounds, bool selected, string badge, Color badgeColor, string title, string subtitle)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Theme.Surface))
            g.FillRectangle(bg, bounds);

        var inner = new Rectangle(bounds.X + 2, bounds.Y + 3, bounds.Width - 4, bounds.Height - 6);
        if (selected)
        {
            using var path = Theme.RoundedRect(inner, 8);
            using var sel = new SolidBrush(Theme.SelectBg);
            g.FillPath(sel, path);
        }

        // Badge pill — dynamically sized to fit full text at any DPI
        using var badgeFont = new Font("Segoe UI Semibold", 7.5f);
        var badgeSize = TextRenderer.MeasureText(badge, badgeFont);
        int badgeW = Math.Max(56, badgeSize.Width + 16);
        int badgeH = Math.Max(22, badgeSize.Height + 6);
        var badgeRect = new Rectangle(inner.X + 10, inner.Y + (inner.Height - badgeH) / 2, badgeW, badgeH);
        using (var bPath = Theme.RoundedRect(badgeRect, 6))
        using (var bFill = new SolidBrush(Color.FromArgb(45, badgeColor)))
        using (var bBorder = new Pen(badgeColor, 1f))
        {
            g.FillPath(bFill, bPath);
            g.DrawPath(bBorder, bPath);
        }
        TextRenderer.DrawText(g, badge, badgeFont, badgeRect, badgeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

        var textX = badgeRect.Right + 12;
        using var titleFont = new Font("Segoe UI Semibold", 9.5f);
        using var subFont = new Font("Segoe UI", 8.2f);
        int titleH = TextRenderer.MeasureText("Ay", titleFont).Height + 2;
        int subH = TextRenderer.MeasureText("Ay", subFont).Height + 2;
        int totalTextH = titleH + subH;
        int startY = inner.Y + Math.Max(2, (inner.Height - totalTextH) / 2);

        var titleRect = new Rectangle(textX, startY, inner.Right - textX - 8, titleH);
        var subRect = new Rectangle(textX, startY + titleH, inner.Right - textX - 8, subH);
        TextRenderer.DrawText(g, title, titleFont, titleRect, Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, subtitle, subFont, subRect, Theme.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    private void HookEvents()
    {
        _discovery.PeersChanged += () => SafeUi(RefreshPeers);
        _relay.StatusChanged += () => SafeUi(() => { RefreshPeers(); RefreshIps(); });
        _relay.LogMessage += msg => SafeUi(() => AppendLog(msg));
        _relay.FileReceived += (peer, path, size) => SafeUi(() => OnFileReceived(peer, path, size));

        _server.LogMessage += msg => SafeUi(() => AppendLog(msg));
        _server.PeerPaired += peer => SafeUi(() =>
        {
            _pinLabel.Text = "PIN не активен";
            _pinLabel.ForeColor = Theme.TextMuted;
            _pinCard.BorderColor = Theme.Border;
            _pinCard.Invalidate();
            if (!string.IsNullOrWhiteSpace(peer.LastAddress))
                _discovery.MarkPeerSeen(peer.Id, peer.Name, peer.Platform, peer.LastAddress, peer.LastPort);
            RefreshPeers();
            RefreshPaired();
            _tray.ShowBalloonTip(3000, "QuickBeam", $"Сопряжено устройство: {peer.Name}", ToolTipIcon.Info);
        });
        _server.FileReceived += (peer, path, size) => SafeUi(() => OnFileReceived(peer, path, size));
    }

    private void OnFileReceived(string peerName, string savedPath, long size)
    {
        _tray.ShowBalloonTip(
            4000,
            "QuickBeam — файл получен",
            $"{Path.GetFileName(savedPath)} ({TransferServer.FormatBytes(size)}) от {peerName}",
            ToolTipIcon.Info);
    }

    private void ShowNewPin()
    {
        var pin = _pairing.StartPairing(TimeSpan.FromMinutes(3));
        _pinLabel.Text = $"PIN: {pin}  •  3 мин";
        _pinLabel.ForeColor = Theme.AccentCyan;
        _pinCard.BorderColor = Theme.AccentCyan;
        _pinCard.Invalidate();
        AppendLog($"Режим сопряжения включён. PIN: {pin} (действует 3 минуты).");
    }

    private void RefreshIps()
    {
        var ips = DiscoveryService.GetLocalIpAddresses();
        var ipText = ips.Count > 0 ? string.Join("  •  ", ips.Take(4)) : "нет сети";
        _ipLabel.Text = $"IP: {ipText}  (порт {_store.Config.Port})";

        if (string.IsNullOrWhiteSpace(_store.Config.RelayUrl))
        {
            _relayStatus.Text = "● Relay: выключен";
            _relayStatus.ForeColor = Theme.TextMuted;
        }
        else if (_relay.IsConnected)
        {
            _relayStatus.Text = "● Relay: подключён";
            _relayStatus.ForeColor = Theme.Success;
        }
        else
        {
            _relayStatus.Text = "● Relay: переподключение...";
            _relayStatus.ForeColor = Theme.Warning;
        }
    }

    private void RefreshPeers()
    {
        var peers = _discovery.GetPeers().Concat(_relay.GetPeers()).ToList();
        _discoveredList.BeginUpdate();
        _discoveredList.Items.Clear();
        foreach (var p in peers)
            _discoveredList.Items.Add(p);
        _discoveredList.EndUpdate();
    }

    private void RefreshPaired()
    {
        _pairedList.BeginUpdate();
        _pairedList.Items.Clear();
        foreach (var p in _store.Config.Peers)
            _pairedList.Items.Add(p);
        _pairedList.EndUpdate();
    }

    private async Task PairSelectedDiscoveredAsync()
    {
        if (_discoveredList.SelectedItem is not DiscoveredPeer peer)
            return;
        if (peer.ViaRelay)
        {
            MessageBox.Show(this, "Для первичного сопряжения укажите IP:порт устройства (или используйте одну Wi-Fi сеть).", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        await PromptAndPairAsync(peer.Address, peer.Port);
    }

    private async Task PairManuallyAsync()
    {
        using var dlg = CreateStyledDialog("Сопряжение по IP", 400, 190);
        var box = new TextBox
        {
            Left = 20, Top = 48, Width = 344,
            PlaceholderText = "192.168.1.15:45679",
            Font = new Font("Segoe UI", 10.5f),
            BackColor = Theme.ConsoleBg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle
        };
        var ok = Theme.MakeButton("Далее", primary: true, minWidth: 110);
        ok.Left = 254; ok.Top = 98;
        ok.DialogResult = DialogResult.OK;

        dlg.Controls.Add(new Label { Text = "Введите IP:порт целевого устройства:", Left = 20, Top = 20, AutoSize = true, ForeColor = Theme.TextMuted });
        dlg.Controls.Add(box);
        dlg.Controls.Add(ok);
        dlg.AcceptButton = ok;

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var raw = box.Text.Trim();
        if (string.IsNullOrEmpty(raw)) return;
        var parts = raw.Split(':');
        var host = parts[0].Trim();
        int port = parts.Length > 1 && int.TryParse(parts[1], out var p) ? p : Protocol.TransferPort;
        await PromptAndPairAsync(host, port);
    }

    private async Task PromptAndPairAsync(string host, int port)
    {
        using var dlg = CreateStyledDialog("Введите PIN", 360, 195);
        var pinBox = new TextBox
        {
            Left = 20, Top = 48, Width = 304, MaxLength = 6,
            Font = new Font("Segoe UI Semibold", 14f),
            BackColor = Theme.ConsoleBg,
            ForeColor = Theme.AccentCyan,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center
        };
        var ok = Theme.MakeButton("Сопрячь", primary: true, minWidth: 120);
        ok.Left = 204; ok.Top = 102;
        ok.DialogResult = DialogResult.OK;

        dlg.Controls.Add(new Label { Text = $"6-значный PIN с устройства {host}:", Left = 20, Top = 20, AutoSize = true, ForeColor = Theme.TextMuted });
        dlg.Controls.Add(pinBox);
        dlg.Controls.Add(ok);
        dlg.AcceptButton = ok;

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        var pin = pinBox.Text.Trim();
        if (pin.Length != 6)
        {
            MessageBox.Show(this, "PIN должен состоять из 6 цифр.", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            AppendLog($"Сопряжение с {host}:{port}...");
            var peer = await _client.PairAsync(host, port, pin, CancellationToken.None);
            _discovery.MarkPeerSeen(peer.Id, peer.Name, peer.Platform, host, port);
            RefreshPeers();
            RefreshPaired();
            AppendLog($"Успешно сопряжено: {peer.Name}");
            MessageBox.Show(this, $"Устройство «{peer.Name}» успешно сопряжено!", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendLog($"Ошибка сопряжения: {ex.Message}");
            MessageBox.Show(this, $"Ошибка сопряжения:\n{ex.Message}", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Form CreateStyledDialog(string title, int width, int height)
    {
        var dlg = new Form
        {
            Text = title,
            Width = width,
            Height = height,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Theme.Bg,
            ForeColor = Theme.Text,
            Font = new Font("Segoe UI", 9.5f),
            Icon = _appIcon
        };
        dlg.HandleCreated += (_, _) => Theme.ApplyDarkTitleBar(dlg);
        return dlg;
    }

    private void RemoveSelectedPeer()
    {
        if (_pairedList.SelectedItem is not PairedPeer peer)
            return;
        _store.RemovePeer(peer.Id);
        RefreshPaired();
        AppendLog($"Удалено устройство: {peer.Name}");
    }

    public void OpenSendDialog(string[] files)
    {
        var valid = files.Where(File.Exists).ToArray();
        if (valid.Length == 0) return;
        using var dlg = new SendDialog(_store, _discovery, _client, _relay, valid);
        dlg.ShowDialog(this);
    }

    private void PickAndSendFile()
    {
        using var dlg = new OpenFileDialog { Multiselect = true, Title = "Выберите файл(ы) для отправки" };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            OpenSendDialog(dlg.FileNames);
    }

    private void OpenDownloads()
    {
        Directory.CreateDirectory(_store.Config.DownloadDir);
        Process.Start(new ProcessStartInfo("explorer.exe", _store.Config.DownloadDir) { UseShellExecute = true });
    }

    private void SaveSettings()
    {
        _store.Config.DeviceName = string.IsNullOrWhiteSpace(_nameBox.Text) ? Environment.MachineName : _nameBox.Text.Trim();
        _store.Config.DownloadDir = string.IsNullOrWhiteSpace(_dirBox.Text) ? ConfigStore.GetDefaultDownloadDir() : _dirBox.Text.Trim();
        _store.Config.RelayUrl = _relayBox.Text.Trim();
        _store.Save();

        try
        {
            if (_contextMenuChk.Checked) ExplorerIntegration.RegisterContextMenu();
            else ExplorerIntegration.UnregisterContextMenu();
        }
        catch (Exception ex)
        {
            AppendLog($"Ошибка меню Проводника: {ex.Message}");
        }

        try { ExplorerIntegration.SetAutostart(_autostartChk.Checked); }
        catch (Exception ex) { AppendLog($"Ошибка автозапуска: {ex.Message}"); }

        _relay.Restart();
        Text = $"QuickBeam — Передача файлов ({_store.Config.DeviceName})";
        _subtitleLabel.Text = $"{_store.Config.DeviceName}  •  ПК ⇄ Android  •  AES-256-GCM";
        RefreshIps();
        _settingsSavedLabel.Text = "✓ Сохранено";
        AppendLog("Настройки сохранены.");
    }

    private void AppendLog(string msg)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {msg}{Environment.NewLine}";
        _logBox.AppendText(line);
    }

    private void SafeUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(action); } catch { }
    }

    public void ShowFromTray()
    {
        Show();
        ShowInTaskbar = true;
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            ShowInTaskbar = false;
            return;
        }
        _tray.Visible = false;
        _tray.Dispose();
        base.OnFormClosing(e);
    }

    private async Task ManualRefreshAsync()
    {
        AppendLog("Обновление списка устройств...");
        await _discovery.RefreshNowAsync(_client);
        RefreshPeers();
        RefreshPaired();
        RefreshIps();
        int found = _discovery.GetPeers().Count + _relay.GetPeers().Count;
        int paired = _store.Config.Peers.Count;
        var msg = $"Список обновлён: в сети — {found}, сопряжено — {paired}";
        AppendLog(msg);
        MessageBox.Show(this, msg, "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ExitApp()
    {
        _allowClose = true;
        _tray.Visible = false;
        _tray.Dispose();
        Close();
        Application.Exit();
    }
}
