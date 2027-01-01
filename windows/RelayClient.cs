using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace QuickBeam;

public sealed class RelayClient : IDisposable
{
    private readonly ConfigStore _store;
    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private readonly ConcurrentDictionary<string, DiscoveredPeer> _relayPeers = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, IncomingRelayFile> _incoming = new(StringComparer.OrdinalIgnoreCase);

    public bool IsConnected => _ws?.State == WebSocketState.Open;
    public event Action? StatusChanged;
    public event Action<string, string, long>? FileReceived;
    public event Action<string>? LogMessage;

    public RelayClient(ConfigStore store)
    {
        _store = store;
    }

    public IReadOnlyList<DiscoveredPeer> GetPeers() => _relayPeers.Values.ToList();

    public void Restart()
    {
        Stop();
        var url = _store.Config.RelayUrl?.Trim();
        if (string.IsNullOrWhiteSpace(url))
            return;

        _cts = new CancellationTokenSource();
        _loopTask = Task.Run(() => RunLoopAsync(url, _cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _ws?.Dispose(); } catch { }
        try { _loopTask?.Wait(500); } catch { }
        _ws = null;
        _cts?.Dispose();
        _cts = null;
        _relayPeers.Clear();
        StatusChanged?.Invoke();
    }

    private async Task RunLoopAsync(string baseUrl, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var sep = baseUrl.Contains('?') ? "&" : "?";
                var fullUrl = $"{baseUrl}{sep}id={Uri.EscapeDataString(_store.Config.DeviceId)}" +
                              $"&name={Uri.EscapeDataString(_store.Config.DeviceName)}" +
                              $"&platform=windows";

                _ws = new ClientWebSocket();
                await _ws.ConnectAsync(new Uri(fullUrl), ct);
                LogMessage?.Invoke($"Relay подключён: {baseUrl}");
                StatusChanged?.Invoke();

                await ReceiveLoopAsync(_ws, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke($"Relay отключён: {ex.Message}");
            }
            finally
            {
                _relayPeers.Clear();
                StatusChanged?.Invoke();
                try { _ws?.Dispose(); } catch { }
                _ws = null;
            }

            try { await Task.Delay(5000, ct); } catch { break; }
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[Protocol.ChunkSize + 1024];
        using var ms = new MemoryStream();

        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            ms.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(buffer, ct);
                if (result.MessageType == WebSocketMessageType.Close)
                    return;
                ms.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Text)
            {
                HandleTextMessage(Encoding.UTF8.GetString(ms.ToArray()));
            }
            else if (result.MessageType == WebSocketMessageType.Binary)
            {
                HandleBinaryFrame(ms.ToArray());
            }
        }
    }

    private void HandleTextMessage(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp))
                return;
            var type = typeProp.GetString();

            if (type == "peer_list" && root.TryGetProperty("peers", out var peersEl))
            {
                _relayPeers.Clear();
                foreach (var p in peersEl.EnumerateArray())
                {
                    var id = p.GetProperty("id").GetString() ?? "";
                    if (string.Equals(id, _store.Config.DeviceId, StringComparison.OrdinalIgnoreCase))
                        continue;
                    _relayPeers[id] = new DiscoveredPeer
                    {
                        Id = id,
                        Name = p.GetProperty("name").GetString() ?? id,
                        Platform = p.TryGetProperty("platform", out var pl) ? pl.GetString() ?? "" : "",
                        Address = "relay",
                        Port = 0,
                        ViaRelay = true,
                        LastSeenUtc = DateTime.UtcNow
                    };
                }
                StatusChanged?.Invoke();
            }
            else if (type == "file_start")
            {
                var from = root.GetProperty("from").GetString() ?? "";
                var transferId = root.GetProperty("transferId").GetString() ?? "";
                var fileName = TransferServer.SanitizeFileName(root.GetProperty("fileName").GetString() ?? "file.bin");
                var nonceB64 = root.GetProperty("nonce").GetString() ?? "";

                var peer = _store.FindPeer(from);
                if (peer == null)
                    return;

                Directory.CreateDirectory(_store.Config.DownloadDir);
                var target = TransferServer.GetUniquePath(_store.Config.DownloadDir, fileName);
                var part = target + ".qbpart";
                _incoming[transferId] = new IncomingRelayFile
                {
                    FromId = from,
                    PeerName = peer.Name,
                    Key = Convert.FromBase64String(peer.KeyBase64),
                    BaseNonce = Convert.FromBase64String(nonceB64),
                    TargetPath = target,
                    PartPath = part,
                    Stream = File.Create(part)
                };
            }
            else if (type == "file_end")
            {
                var transferId = root.GetProperty("transferId").GetString() ?? "";
                if (_incoming.TryRemove(transferId, out var inc))
                {
                    inc.Stream.Dispose();
                    File.Move(inc.PartPath, inc.TargetPath, overwrite: true);
                    LogMessage?.Invoke($"[Relay] Получен файл: {Path.GetFileName(inc.TargetPath)} от {inc.PeerName} ({TransferServer.FormatBytes(inc.Received)})");
                    FileReceived?.Invoke(inc.PeerName, inc.TargetPath, inc.Received);
                }
            }
        }
        catch (Exception ex)
        {
            LogMessage?.Invoke($"[Relay] Ошибка обработки сообщения: {ex.Message}");
        }
    }

    private void HandleBinaryFrame(byte[] data)
    {
        // Format: [1 byte toLen][toId][1 byte fromLen][fromId][1 byte tidLen][transferId][4 byte chunkIndex][encryptedPayload(cipher+tag)]
        try
        {
            int pos = 0;
            int toLen = data[pos++]; pos += toLen;
            int fromLen = data[pos++]; var fromId = Encoding.UTF8.GetString(data, pos, fromLen); pos += fromLen;
            int tidLen = data[pos++]; var tid = Encoding.UTF8.GetString(data, pos, tidLen); pos += tidLen;
            uint chunkIndex = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(pos, 4)); pos += 4;

            if (!_incoming.TryGetValue(tid, out var inc) || !string.Equals(inc.FromId, fromId, StringComparison.OrdinalIgnoreCase))
                return;

            var cipherWithTag = data.AsMemory(pos).ToArray();
            var nonce = new byte[Protocol.NonceSize];
            Crypto.DeriveChunkNonce(inc.BaseNonce, chunkIndex, nonce);
            var aad = Encoding.UTF8.GetBytes($"{fromId}:{chunkIndex}");
            var plain = Crypto.DecryptBytes(inc.Key, nonce, cipherWithTag, aad);
            inc.Stream.Write(plain, 0, plain.Length);
            inc.Received += plain.Length;
        }
        catch (Exception ex)
        {
            LogMessage?.Invoke($"[Relay] Ошибка расшифровки чанка: {ex.Message}");
        }
    }

    public async Task SendFileViaRelayAsync(
        PairedPeer peer,
        string filePath,
        Action<long, long>? onProgress,
        CancellationToken ct)
    {
        var ws = _ws;
        if (ws == null || ws.State != WebSocketState.Open)
            throw new InvalidOperationException("Relay не подключён.");

        var fi = new FileInfo(filePath);
        var transferId = Guid.NewGuid().ToString("N")[..12];
        var key = Convert.FromBase64String(peer.KeyBase64);
        var baseNonce = Crypto.RandomBytes(Protocol.NonceSize);

        var startMsg = JsonSerializer.Serialize(new
        {
            type = "file_start",
            from = _store.Config.DeviceId,
            to = peer.Id,
            transferId,
            fileName = fi.Name,
            fileSize = fi.Length,
            nonce = Convert.ToBase64String(baseNonce)
        });
        await SendTextAsync(ws, startMsg, ct);

        var toBytes = Encoding.UTF8.GetBytes(peer.Id);
        var fromBytes = Encoding.UTF8.GetBytes(_store.Config.DeviceId);
        var tidBytes = Encoding.UTF8.GetBytes(transferId);

        var buf = new byte[Protocol.ChunkSize];
        uint chunkIndex = 0;
        long sent = 0;

        await using (var fs = File.OpenRead(filePath))
        {
            while (true)
            {
                int n = await fs.ReadAsync(buf, ct);
                if (n == 0) break;

                var nonce = new byte[Protocol.NonceSize];
                Crypto.DeriveChunkNonce(baseNonce, chunkIndex, nonce);
                var aad = Encoding.UTF8.GetBytes($"{_store.Config.DeviceId}:{chunkIndex}");
                var encrypted = Crypto.EncryptBytes(key, nonce, buf.AsSpan(0, n).ToArray(), aad);

                var frame = new byte[1 + toBytes.Length + 1 + fromBytes.Length + 1 + tidBytes.Length + 4 + encrypted.Length];
                int pos = 0;
                frame[pos++] = (byte)toBytes.Length;
                toBytes.CopyTo(frame, pos); pos += toBytes.Length;
                frame[pos++] = (byte)fromBytes.Length;
                fromBytes.CopyTo(frame, pos); pos += fromBytes.Length;
                frame[pos++] = (byte)tidBytes.Length;
                tidBytes.CopyTo(frame, pos); pos += tidBytes.Length;
                BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(pos, 4), chunkIndex); pos += 4;
                encrypted.CopyTo(frame, pos);

                await SendBinaryAsync(ws, frame, ct);
                sent += n;
                chunkIndex++;
                onProgress?.Invoke(sent, fi.Length);
            }
        }

        var endMsg = JsonSerializer.Serialize(new
        {
            type = "file_end",
            from = _store.Config.DeviceId,
            to = peer.Id,
            transferId
        });
        await SendTextAsync(ws, endMsg, ct);
    }

    private async Task SendTextAsync(ClientWebSocket ws, string text, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        await _sendLock.WaitAsync(ct);
        try { await ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct); }
        finally { _sendLock.Release(); }
    }

    private async Task SendBinaryAsync(ClientWebSocket ws, byte[] frame, CancellationToken ct)
    {
        await _sendLock.WaitAsync(ct);
        try { await ws.SendAsync(frame, WebSocketMessageType.Binary, true, ct); }
        finally { _sendLock.Release(); }
    }

    public void Dispose() => Stop();

    private sealed class IncomingRelayFile
    {
        public string FromId { get; set; } = "";
        public string PeerName { get; set; } = "";
        public byte[] Key { get; set; } = Array.Empty<byte>();
        public byte[] BaseNonce { get; set; } = Array.Empty<byte>();
        public string TargetPath { get; set; } = "";
        public string PartPath { get; set; } = "";
        public FileStream Stream { get; set; } = null!;
        public long Received { get; set; }
    }
}
