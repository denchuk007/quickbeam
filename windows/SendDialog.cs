namespace QuickBeam;

public sealed class SendDialog : Form
{
    private readonly ConfigStore _store;
    private readonly DiscoveryService _discovery;
    private readonly TransferClient _client;
    private readonly RelayClient _relay;
    private readonly string[] _files;

    private readonly ListBox _peerList = new()
    {
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 9.5f),
        BackColor = Theme.Surface,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.None,
        ItemHeight = 32,
        IntegralHeight = false
    };
    private readonly TextBox _manualIp = new()
    {
        Dock = DockStyle.Fill,
        PlaceholderText = Strings.SendManualPlaceholder,
        Font = new Font("Segoe UI", 9.5f),
        BackColor = Theme.ConsoleBg,
        ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle
    };
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Height = 18, Visible = false };
    private readonly Label _status = new()
    {
        Dock = DockStyle.Fill,
        AutoSize = false,
        Font = new Font("Segoe UI", 9f),
        ForeColor = Theme.TextMuted,
        Text = Strings.SendPickTarget
    };
    private readonly RoundedButton _sendBtn;
    private readonly RoundedButton _cancelBtn;

    private List<TargetItem> _items = new();
    private CancellationTokenSource? _cts;

    public SendDialog(ConfigStore store, DiscoveryService discovery, TransferClient client, RelayClient relay, string[] files)
    {
        _store = store;
        _discovery = discovery;
        _client = client;
        _relay = relay;
        _files = files;

        Icon = Theme.CreateAppIcon();
        Text = Strings.SendDialogTitle;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = new Font("Segoe UI", 9.5f);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Width = 520;
        Height = 430;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        TopMost = true;
        HandleCreated += (_, _) => Theme.ApplyDarkTitleBar(this);

        _sendBtn = Theme.MakeButton(Strings.BtnSend, primary: true, minWidth: 130);
        _cancelBtn = Theme.MakeButton(Strings.BtnClose, minWidth: 105);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            RowCount = 5,
            ColumnCount = 1,
            BackColor = Theme.Bg
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var filesText = files.Length == 1
            ? Strings.FileLabel(Path.GetFileName(files[0]))
            : Strings.FilesLabel(files.Length, string.Join(", ", files.Take(2).Select(Path.GetFileName)));
        root.Controls.Add(new Label
        {
            Text = filesText,
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = Theme.Text,
            Margin = new Padding(0, 0, 0, 10)
        }, 0, 0);

        var listCard = new RoundedCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
        listCard.Controls.Add(_peerList);
        root.Controls.Add(listCard, 0, 1);

        var manualRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 10)
        };
        manualRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        manualRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        manualRow.Controls.Add(new Label
        {
            Text = Strings.SendManualLabel,
            AutoSize = true,
            ForeColor = Theme.TextMuted,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 4, 10, 0)
        }, 0, 0);
        manualRow.Controls.Add(_manualIp, 1, 0);
        root.Controls.Add(manualRow, 0, 2);

        var progPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            RowCount = 2,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 10)
        };
        progPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        progPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        progPanel.Controls.Add(_status, 0, 0);
        progPanel.Controls.Add(_progress, 0, 1);
        root.Controls.Add(progPanel, 0, 3);

        var btnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = Theme.Bg
        };
        _cancelBtn.Click += (_, _) => { _cts?.Cancel(); Close(); };
        _sendBtn.Margin = new Padding(0, 0, 8, 0);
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
                _peerList.Items.Add($"[LAN]  {p.Name} ({p.Platform}) — {lp.Address}:{lp.Port}");
            }
            else if (rel.TryGetValue(p.Id, out _))
            {
                _items.Add(new TargetItem(p, "", 0, true));
                _peerList.Items.Add($"[Relay]  {p.Name} ({p.Platform}) — {Strings.RelayOnlineLabel}");
            }
            else
            {
                _items.Add(new TargetItem(p, p.LastAddress ?? "", p.LastPort, false));
                var addr = string.IsNullOrWhiteSpace(p.LastAddress) ? Strings.OfflineLabel : $"IP {p.LastAddress}:{p.LastPort}";
                _peerList.Items.Add($"[{Strings.PairedBadge}]  {p.Name} ({p.Platform}) — {addr}");
            }
        }

        if (_peerList.Items.Count > 0)
            _peerList.SelectedIndex = 0;
        else
            _status.Text = Strings.SendNoPaired;
    }

    private async Task SendAsync()
    {
        if (_peerList.SelectedIndex < 0 || _peerList.SelectedIndex >= _items.Count)
        {
            MessageBox.Show(this, Strings.SendPickWarning, "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
            MessageBox.Show(this, Strings.SendOfflineWarning, "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                _status.Text = Strings.SendingItem(i + 1, _files.Length, fileName);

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

            _status.Text = Strings.SendDone;
            _status.ForeColor = Theme.Success;
            _progress.Value = 100;
            await Task.Delay(700);
            if (!IsDisposed) Close();
        }
        catch (OperationCanceledException)
        {
            _status.Text = Strings.SendCanceled;
        }
        catch (Exception ex)
        {
            _status.Text = Strings.SendError;
            _status.ForeColor = Theme.Warning;
            MessageBox.Show(this, Strings.SendFailedBody(ex.Message), "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!IsDisposed) _sendBtn.Enabled = true;
        }
    }

    private sealed record TargetItem(PairedPeer Peer, string Host, int Port, bool ViaRelay);
}
