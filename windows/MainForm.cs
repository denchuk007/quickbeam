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

    private readonly ListBox _discoveredList = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f) };
    private readonly ListBox _pairedList = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f) };
    private readonly TextBox _logBox = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 8.5f) };
    private readonly Label _pinLabel = new() { Text = "PIN не активен", Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = Color.DarkBlue, AutoSize = true };
    private readonly Label _ipLabel = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly Label _relayStatus = new() { AutoSize = true, ForeColor = Color.DimGray };

    private readonly TextBox _nameBox = new() { Width = 200 };
    private readonly TextBox _dirBox = new() { Width = 280, ReadOnly = true };
    private readonly TextBox _relayBox = new() { Width = 280, PlaceholderText = "ws://ip:45680/ws (необязательно)" };
    private readonly CheckBox _contextMenuChk = new() { Text = "Пункт в меню Проводника «Отправить через QuickBeam»", AutoSize = true };
    private readonly CheckBox _autostartChk = new() { Text = "Запускать вместе с Windows (в трей)", AutoSize = true };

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

        Text = $"QuickBeam — {_store.Config.DeviceName}";
        Width = 760;
        Height = 560;
        MinimumSize = new Size(680, 480);
        StartPosition = FormStartPosition.CenterScreen;

        // Tray icon
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("Открыть QuickBeam", null, (_, _) => ShowFromTray());
        trayMenu.Items.Add("Отправить файл...", null, (_, _) => PickAndSendFile());
        trayMenu.Items.Add("Открыть папку загрузок", null, (_, _) => OpenDownloads());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("Выход", null, (_, _) => ExitApp());

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "QuickBeam",
            ContextMenuStrip = trayMenu,
            Visible = true
        };
        _tray.DoubleClick += (_, _) => ShowFromTray();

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
        var tabs = new TabControl { Dock = DockStyle.Fill };

        // --- Tab 1: Devices & Transfer ---
        var mainTab = new TabPage("Устройства");
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            RowCount = 4,
            ColumnCount = 2
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));

        // Top actions bar
        var topPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true };
        var sendBtn = new Button { Text = "Отправить файл...", Height = 34, Width = 140 };
        sendBtn.Click += (_, _) => PickAndSendFile();
        var pairBtn = new Button { Text = "Показать PIN", Height = 34, Width = 120 };
        pairBtn.Click += (_, _) => ShowNewPin();
        var connectBtn = new Button { Text = "Сопрячь по IP...", Height = 34, Width = 135 };
        connectBtn.Click += async (_, _) => await PairManuallyAsync();
        var openDirBtn = new Button { Text = "Загрузки", Height = 34, Width = 95 };
        openDirBtn.Click += (_, _) => OpenDownloads();

        topPanel.Controls.AddRange(new Control[] { sendBtn, pairBtn, connectBtn, openDirBtn, _pinLabel });
        layout.Controls.Add(topPanel, 0, 0);
        layout.SetColumnSpan(topPanel, 2);

        layout.Controls.Add(new Label { Text = "Найдены в сети (двойной клик для сопряжения):", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9f, FontStyle.Bold) }, 0, 1);
        layout.Controls.Add(new Label { Text = "Сопряжённые устройства:", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9f, FontStyle.Bold) }, 1, 1);

        _discoveredList.Format += FormatDiscoveredPeer;
        _discoveredList.DoubleClick += async (_, _) => await PairSelectedDiscoveredAsync();
        layout.Controls.Add(_discoveredList, 0, 2);

        var pairedPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        pairedPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pairedPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        pairedPanel.Controls.Add(_pairedList, 0, 0);
        var rmBtn = new Button { Text = "Удалить выбранное", Height = 28, Width = 150, Dock = DockStyle.Right };
        rmBtn.Click += (_, _) => RemoveSelectedPeer();
        pairedPanel.Controls.Add(rmBtn, 0, 1);
        layout.Controls.Add(pairedPanel, 1, 2);

        var bottomPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        bottomPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        bottomPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var infoBar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        infoBar.Controls.Add(_ipLabel);
        infoBar.Controls.Add(new Label { Text = "  |  ", AutoSize = true, ForeColor = Color.Gray });
        infoBar.Controls.Add(_relayStatus);
        bottomPanel.Controls.Add(infoBar, 0, 0);
        bottomPanel.Controls.Add(_logBox, 0, 1);
        layout.Controls.Add(bottomPanel, 0, 3);
        layout.SetColumnSpan(bottomPanel, 2);

        mainTab.Controls.Add(layout);

        // --- Tab 2: Settings ---
        var settingsTab = new TabPage("Настройки");
        var sPanel = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(16), ColumnCount = 2 };
        sPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        sPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _nameBox.Text = _store.Config.DeviceName;
        _dirBox.Text = _store.Config.DownloadDir;
        _relayBox.Text = _store.Config.RelayUrl;
        _contextMenuChk.Checked = ExplorerIntegration.IsContextMenuRegistered();
        _autostartChk.Checked = ExplorerIntegration.IsAutostartEnabled();

        AddSettingRow(sPanel, 0, "Имя этого ПК:", _nameBox);

        var dirFlow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        var browseBtn = new Button { Text = "Обзор...", Width = 80 };
        browseBtn.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = _dirBox.Text };
            if (dlg.ShowDialog(this) == DialogResult.OK) _dirBox.Text = dlg.SelectedPath;
        };
        dirFlow.Controls.Add(_dirBox);
        dirFlow.Controls.Add(browseBtn);
        AddSettingRow(sPanel, 1, "Папка загрузок:", dirFlow);

        AddSettingRow(sPanel, 2, "Relay URL (WAN):", _relayBox);

        sPanel.Controls.Add(_contextMenuChk, 1, 3);
        sPanel.Controls.Add(_autostartChk, 1, 4);

        var saveBtn = new Button { Text = "Сохранить настройки", Width = 170, Height = 34 };
        saveBtn.Click += (_, _) => SaveSettings();
        sPanel.Controls.Add(saveBtn, 1, 5);

        settingsTab.Controls.Add(sPanel);

        tabs.TabPages.Add(mainTab);
        tabs.TabPages.Add(settingsTab);
        Controls.Add(tabs);
    }

    private static void AddSettingRow(TableLayoutPanel panel, int row, string label, Control control)
    {
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        panel.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 0, 0) }, 0, row);
        control.Margin = new Padding(0, 5, 0, 0);
        panel.Controls.Add(control, 1, row);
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
        _pinLabel.Text = $"  PIN: {pin} (3 мин)";
        AppendLog($"Режим сопряжения включён. PIN: {pin} (действует 3 минуты).");
    }

    private void RefreshIps()
    {
        var ips = DiscoveryService.GetLocalIpAddresses();
        var ipText = ips.Count > 0 ? string.Join(", ", ips) : "нет сети";
        _ipLabel.Text = $"IP: {ipText} (порт {_store.Config.Port})";
        _relayStatus.Text = string.IsNullOrWhiteSpace(_store.Config.RelayUrl)
            ? "Relay: не задан"
            : (_relay.IsConnected ? "Relay: подключён" : "Relay: переподключение...");
    }

    private void RefreshPeers()
    {
        var peers = _discovery.GetPeers().Concat(_relay.GetPeers()).ToList();
        _discoveredList.Items.Clear();
        foreach (var p in peers)
            _discoveredList.Items.Add(p);
    }

    private void FormatDiscoveredPeer(object? sender, ListControlConvertEventArgs e)
    {
        if (e.ListItem is DiscoveredPeer p)
            e.Value = $"[{(p.ViaRelay ? "Relay" : "LAN")}] {p.Name} ({p.Platform}) — {p.EndpointLabel}";
    }

    private void RefreshPaired()
    {
        _pairedList.Items.Clear();
        foreach (var p in _store.Config.Peers)
            _pairedList.Items.Add($"{p.Name} ({p.Platform}) — {p.LastAddress ?? "без IP"}");
    }

    private async Task PairSelectedDiscoveredAsync()
    {
        if (_discoveredList.SelectedItem is not DiscoveredPeer peer)
            return;
        if (peer.ViaRelay)
        {
            MessageBox.Show(this, "Для первичного сопряжения укажите IP:порт устройства (или локальный Wi-Fi).", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        await PromptAndPairAsync(peer.Address, peer.Port);
    }

    private async Task PairManuallyAsync()
    {
        using var dlg = new Form
        {
            Text = "Сопряжение по IP",
            Width = 360,
            Height = 160,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };
        var box = new TextBox { Left = 14, Top = 36, Width = 316, PlaceholderText = "192.168.1.15:45679" };
        var ok = new Button { Text = "Далее", Left = 230, Top = 74, Width = 100, DialogResult = DialogResult.OK };
        dlg.Controls.Add(new Label { Text = "Введите IP:порт целевого устройства:", Left = 14, Top = 14, AutoSize = true });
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
        using var dlg = new Form
        {
            Text = "Введите PIN",
            Width = 320,
            Height = 155,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };
        var pinBox = new TextBox { Left = 14, Top = 36, Width = 276, MaxLength = 6, Font = new Font("Segoe UI", 13f) };
        var ok = new Button { Text = "Сопрячь", Left = 190, Top = 74, Width = 100, DialogResult = DialogResult.OK };
        dlg.Controls.Add(new Label { Text = $"6-значный PIN с устройства {host}:", Left = 14, Top = 14, AutoSize = true });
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

    private void RemoveSelectedPeer()
    {
        int idx = _pairedList.SelectedIndex;
        if (idx < 0 || idx >= _store.Config.Peers.Count)
            return;
        var peer = _store.Config.Peers[idx];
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
        Text = $"QuickBeam — {_store.Config.DeviceName}";
        RefreshIps();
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

    private void ExitApp()
    {
        _allowClose = true;
        Close();
        Application.Exit();
    }
}
