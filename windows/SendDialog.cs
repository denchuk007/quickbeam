namespace QuickBeam;

public sealed class SendDialog : Form
{
    private readonly ConfigStore _store;
    private readonly DiscoveryService _discovery;
    private readonly TransferClient _client;
    private readonly RelayClient _relay;
    private readonly string[] _files;

    private readonly ListBox _peerList = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10f) };
    private readonly TextBox _manualIp = new() { PlaceholderText = "или IP:порт (например 192.168.1.15:45679)", Width = 280 };
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Height = 22, Visible = false };
    private readonly Label _status = new() { Dock = DockStyle.Fill, AutoSize = false, Height = 22, Text = "Выберите устройство для отправки" };
    private readonly Button _sendBtn = new() { Text = "Отправить", Width = 120, Height = 32 };
    private readonly Button _cancelBtn = new() { Text = "Закрыть", Width = 100, Height = 32 };

    private List<TargetItem> _items = new();
    private CancellationTokenSource? _cts;

    public SendDialog(ConfigStore store, DiscoveryService discovery, TransferClient client, RelayClient relay, string[] files)
    {
        _store = store;
        _discovery = discovery;
        _client = client;
        _relay = relay;
        _files = files;

        Text = "QuickBeam — Отправка файла";
        Width = 460;
        Height = 380;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            RowCount = 5,
            ColumnCount = 1
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        var filesText = files.Length == 1
            ? $"Файл: {Path.GetFileName(files[0])}"
            : $"Файлов: {files.Length} ({string.Join(", ", files.Take(2).Select(Path.GetFileName))}...)";
        root.Controls.Add(new Label
        {
            Text = filesText,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            AutoEllipsis = true
        }, 0, 0);

        root.Controls.Add(_peerList, 0, 1);

        var manualPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
        manualPanel.Controls.Add(new Label { Text = "Вручную:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        manualPanel.Controls.Add(_manualIp);
        root.Controls.Add(manualPanel, 0, 2);

        var progPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        progPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        progPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        progPanel.Controls.Add(_status, 0, 0);
        progPanel.Controls.Add(_progress, 0, 1);
        root.Controls.Add(progPanel, 0, 3);

        var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        _cancelBtn.Click += (_, _) => { _cts?.Cancel(); Close(); };
        _sendBtn.Click += async (_, _) => await SendAsync();
        btnPanel.Controls.Add(_cancelBtn);
        btnPanel.Controls.Add(_sendBtn);
        root.Controls.Add(btnPanel, 0, 4);

        Controls.Add(root);
        LoadTargets();
    }

    private void LoadTargets()
    {
        var lan = _discovery.GetPeers().ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        var rel = _relay.GetPeers().ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);

        _items = new List<TargetItem>();
        _peerList.Items.Clear();

        foreach (var p in _store.Config.Peers)
        {
            if (lan.TryGetValue(p.Id, out var lp))
            {
                _items.Add(new TargetItem(p, lp.Address, lp.Port, false));
                _peerList.Items.Add($"[LAN] {p.Name} ({p.Platform}) — {lp.Address}:{lp.Port}");
            }
            else if (rel.TryGetValue(p.Id, out _))
            {
                _items.Add(new TargetItem(p, "", 0, true));
                _peerList.Items.Add($"[Relay] {p.Name} ({p.Platform}) — онлайн через интернет");
            }
            else
            {
                _items.Add(new TargetItem(p, p.LastAddress ?? "", p.LastPort, false));
                var addr = string.IsNullOrWhiteSpace(p.LastAddress) ? "офлайн" : $"последний IP {p.LastAddress}:{p.LastPort}";
                _peerList.Items.Add($"[Сопряжён] {p.Name} ({p.Platform}) — {addr}");
            }
        }

        if (_peerList.Items.Count > 0)
            _peerList.SelectedIndex = 0;
        else
            _status.Text = "Нет сопряжённых устройств. Сначала выполните сопряжение (PIN).";
    }

    private async Task SendAsync()
    {
        if (_peerList.SelectedIndex < 0 || _peerList.SelectedIndex >= _items.Count)
        {
            MessageBox.Show(this, "Выберите сопряжённое устройство из списка.", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var target = _items[_peerList.SelectedIndex];
        string host = target.Host;
        int port = target.Port > 0 ? target.Port : Protocol.TransferPort;
        bool useRelay = target.ViaRelay;

        var manual = _manualIp.Text.Trim();
        if (!string.IsNullOrEmpty(manual))
        {
            var parts = manual.Split(':');
            host = parts[0].Trim();
            port = parts.Length > 1 && int.TryParse(parts[1], out var mp) ? mp : Protocol.TransferPort;
            useRelay = false;
        }

        if (!useRelay && string.IsNullOrWhiteSpace(host))
        {
            MessageBox.Show(this, "Устройство не найдено в сети. Укажите IP:порт вручную или настройте Relay.", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _sendBtn.Enabled = false;
        _progress.Visible = true;
        _progress.Value = 0;
        _cts = new CancellationTokenSource();

        try
        {
            for (int i = 0; i < _files.Length; i++)
            {
                var file = _files[i];
                var fileName = Path.GetFileName(file);
                _status.Text = $"Отправка ({i + 1}/{_files.Length}): {fileName}...";

                Action<long, long> onProg = (sent, total) =>
                {
                    if (IsDisposed) return;
                    BeginInvoke(() =>
                    {
                        int pct = total > 0 ? (int)Math.Clamp(sent * 100L / total, 0, 100) : 100;
                        _progress.Value = pct;
                        _status.Text = $"{fileName}: {pct}% ({TransferServer.FormatBytes(sent)} / {TransferServer.FormatBytes(total)})";
                    });
                };

                if (useRelay)
                    await _relay.SendFileViaRelayAsync(target.Peer, file, onProg, _cts.Token);
                else
                    await _client.SendFileDirectAsync(host, port, target.Peer, file, onProg, _cts.Token);
            }

            _status.Text = "Готово! Файл(ы) успешно отправлены.";
            _progress.Value = 100;
            await Task.Delay(700);
            if (!IsDisposed) Close();
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Отправка отменена.";
        }
        catch (Exception ex)
        {
            _status.Text = "Ошибка отправки.";
            MessageBox.Show(this, $"Не удалось отправить файл:\n{ex.Message}", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed)
                _sendBtn.Enabled = true;
        }
    }

    private sealed record TargetItem(PairedPeer Peer, string Host, int Port, bool ViaRelay);
}
