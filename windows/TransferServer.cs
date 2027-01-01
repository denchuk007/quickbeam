using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace QuickBeam;

public sealed class PairingState
{
    private readonly object _lock = new();
    private string? _activePin;
    private string? _activeNonce;
    private DateTime _expiresUtc;
    private int _failedAttempts;

    public string StartPairing(TimeSpan duration)
    {
        lock (_lock)
        {
            _activePin = Crypto.GeneratePin();
            _activeNonce = Convert.ToHexString(Crypto.RandomBytes(16)).ToLowerInvariant();
            _expiresUtc = DateTime.UtcNow.Add(duration);
            _failedAttempts = 0;
            return _activePin;
        }
    }

    public void CancelPairing()
    {
        lock (_lock)
        {
            _activePin = null;
            _activeNonce = null;
            _failedAttempts = 0;
        }
    }

    public (bool Active, string Nonce, string? Pin) GetSnapshot()
    {
        lock (_lock)
        {
            if (_activePin == null || _activeNonce == null || DateTime.UtcNow > _expiresUtc)
            {
                _activePin = null;
                _activeNonce = null;
                return (false, "", null);
            }
            return (true, _activeNonce, _activePin);
        }
    }

    public bool RecordFailure()
    {
        lock (_lock)
        {
            _failedAttempts++;
            if (_failedAttempts >= 5)
            {
                _activePin = null;
                _activeNonce = null;
                return true; // locked out
            }
            return false;
        }
    }
}

public sealed class TransferServer : IDisposable
{
    private readonly ConfigStore _store;
    private readonly PairingState _pairing;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;

    public event Action<string, string, long>? FileReceived; // peerName, savedPath, size
    public event Action<PairedPeer>? PeerPaired;
    public event Action<string>? LogMessage;

    public TransferServer(ConfigStore store, PairingState pairing)
    {
        _store = store;
        _pairing = pairing;
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, _store.Config.Port);
        _listener.Start();
        _acceptTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
        LogMessage?.Invoke($"Сервер запущен на порту {_store.Config.Port}");
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _listener?.Stop(); } catch { }
        try { _acceptTask?.Wait(500); } catch { }
        _cts?.Dispose();
        _cts = null;
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener != null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke($"Ошибка приёма соединения: {ex.Message}");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            client.ReceiveTimeout = 60_000;
            client.SendTimeout = 60_000;
            var remoteIp = (client.Client.RemoteEndPoint as IPEndPoint)?.Address.MapToIPv4().ToString() ?? "";

            await using var stream = client.GetStream();
            var (method, path, headers, leftover) = await ReadHttpHeaderAsync(stream, ct);
            if (string.IsNullOrEmpty(method))
                return;

            try
            {
                if (method == "GET" && path == "/api/info")
                {
                    var snap = _pairing.GetSnapshot();
                    var info = new InfoResponse
                    {
                        Id = _store.Config.DeviceId,
                        Name = _store.Config.DeviceName,
                        Platform = "windows",
                        PairingActive = snap.Active,
                        Nonce = snap.Active ? snap.Nonce : ""
                    };
                    await WriteJsonResponseAsync(stream, 200, "OK", info, ct);
                    return;
                }

                if (method == "POST" && path == "/api/pair")
                {
                    long contentLength = GetContentLength(headers);
                    var bodyStream = new PrefixedStream(leftover, stream);
                    var bodyBytes = await ReadBodyExactAsync(bodyStream, contentLength, 64 * 1024, ct);
                    var req = JsonSerializer.Deserialize<PairRequest>(bodyBytes);
                    if (req == null)
                    {
                        await WriteJsonResponseAsync(stream, 400, "Bad Request", new PairResponse { Ok = false, Error = "Invalid JSON" }, ct);
                        return;
                    }

                    var resp = ProcessPairRequest(_store, _pairing, req, remoteIp);
                    if (resp.Ok)
                    {
                        var peer = _store.FindPeer(req.Id);
                        if (peer != null) PeerPaired?.Invoke(peer);
                        LogMessage?.Invoke($"Сопряжено устройство: {req.Name} ({remoteIp})");
                    }
                    await WriteJsonResponseAsync(stream, resp.Ok ? 200 : 403, resp.Ok ? "OK" : "Forbidden", resp, ct);
                    return;
                }

                if (method == "POST" && path == "/api/send")
                {
                    if (!headers.TryGetValue("x-qb-sender-id", out var senderId) ||
                        !headers.TryGetValue("x-qb-file-name", out var rawName) ||
                        !headers.TryGetValue("x-qb-nonce", out var nonceB64))
                    {
                        await WriteTextResponseAsync(stream, 400, "Bad Request", "Missing headers", ct);
                        return;
                    }

                    var peer = _store.FindPeer(senderId);
                    if (peer == null)
                    {
                        await WriteTextResponseAsync(stream, 403, "Forbidden", "Device not paired", ct);
                        return;
                    }

                    var safeName = SanitizeFileName(Uri.UnescapeDataString(rawName));
                    var key = Convert.FromBase64String(peer.KeyBase64);
                    var baseNonce = Convert.FromBase64String(nonceB64);

                    var downloadDir = _store.Config.DownloadDir;
                    Directory.CreateDirectory(downloadDir);
                    var targetPath = GetUniquePath(downloadDir, safeName);
                    var partPath = targetPath + ".qbpart";

                    var bodyStream = new PrefixedStream(leftover, stream);
                    long contentLength = GetContentLength(headers);
                    Stream limited = contentLength >= 0 ? new LimitedReadStream(bodyStream, contentLength) : bodyStream;

                    long receivedBytes;
                    try
                    {
                        await using (var fs = File.Create(partPath))
                        {
                            receivedBytes = await Crypto.DecryptStreamAsync(limited, fs, key, baseNonce, senderId, null, ct);
                        }
                        File.Move(partPath, targetPath, overwrite: true);
                    }
                    catch
                    {
                        try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                        throw;
                    }

                    _store.UpdatePeerEndpoint(senderId, remoteIp, peer.LastPort);
                    LogMessage?.Invoke($"Получен файл: {Path.GetFileName(targetPath)} от {peer.Name} ({FormatBytes(receivedBytes)})");
                    FileReceived?.Invoke(peer.Name, targetPath, receivedBytes);

                    await WriteJsonResponseAsync(stream, 200, "OK", new { ok = true, path = targetPath, size = receivedBytes }, ct);
                    return;
                }

                await WriteTextResponseAsync(stream, 404, "Not Found", "Not found", ct);
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke($"Ошибка запроса {method} {path}: {ex.Message}");
                try
                {
                    await WriteTextResponseAsync(stream, 500, "Internal Server Error", ex.Message, ct);
                }
                catch { }
            }
        }
    }

    public static PairResponse ProcessPairRequest(ConfigStore store, PairingState pairing, PairRequest req, string remoteIp)
    {
        var snap = pairing.GetSnapshot();
        if (!snap.Active || snap.Pin == null)
        {
            return new PairResponse { Ok = false, Error = "Режим сопряжения выключен. Нажмите «Сопряжение» на принимающем устройстве." };
        }

        byte[] salt, clientTag, clientNonce;
        try
        {
            salt = Convert.FromBase64String(req.Salt);
            clientTag = Convert.FromBase64String(req.Tag);
            clientNonce = Convert.FromBase64String(req.Nonce);
        }
        catch
        {
            return new PairResponse { Ok = false, Error = "Некорректные данные сопряжения." };
        }

        var pinKey = Crypto.DerivePinKey(snap.Pin, salt);
        var expectedTag = Crypto.ComputePairTag(pinKey, req.Id, snap.Nonce);
        if (!Crypto.FixedTimeEquals(expectedTag, clientTag))
        {
            bool locked = pairing.RecordFailure();
            return new PairResponse
            {
                Ok = false,
                Error = locked ? "Превышено число попыток. Сгенерируйте новый PIN." : "Неверный PIN."
            };
        }

        var sharedKey = Crypto.RandomBytes(Protocol.KeySize);
        var respNonce = Crypto.RandomBytes(Protocol.NonceSize);
        var aad = Encoding.UTF8.GetBytes($"qb-pair:{store.Config.DeviceId}:{req.Id}");
        var sealedKey = Crypto.EncryptBytes(pinKey, respNonce, sharedKey, aad);

        var peer = new PairedPeer
        {
            Id = req.Id,
            Name = string.IsNullOrWhiteSpace(req.Name) ? remoteIp : req.Name,
            Platform = req.Platform,
            KeyBase64 = Convert.ToBase64String(sharedKey),
            LastAddress = string.IsNullOrWhiteSpace(remoteIp) ? null : remoteIp,
            LastPort = Protocol.TransferPort,
            PairedAtUtc = DateTime.UtcNow
        };
        store.UpsertPeer(peer);
        pairing.CancelPairing();

        return new PairResponse
        {
            Ok = true,
            Id = store.Config.DeviceId,
            Name = store.Config.DeviceName,
            Platform = "windows",
            RespNonce = Convert.ToBase64String(respNonce),
            SealedKey = Convert.ToBase64String(sealedKey)
        };
    }

    public static string SanitizeFileName(string name)
    {
        var baseName = Path.GetFileName(name);
        if (string.IsNullOrWhiteSpace(baseName))
            baseName = "file.bin";
        foreach (var ch in Path.GetInvalidFileNameChars())
            baseName = baseName.Replace(ch, '_');
        return baseName;
    }

    public static string GetUniquePath(string dir, string fileName)
    {
        var candidate = Path.Combine(dir, fileName);
        if (!File.Exists(candidate))
            return candidate;

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (int i = 1; i < 10_000; i++)
        {
            var next = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(next))
                return next;
        }
        return Path.Combine(dir, $"{stem}_{Guid.NewGuid():N}{ext}");
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double val = bytes;
        int idx = 0;
        while (val >= 1024 && idx < units.Length - 1)
        {
            val /= 1024;
            idx++;
        }
        return idx == 0 ? $"{bytes} {units[idx]}" : $"{val:F1} {units[idx]}";
    }

    private static long GetContentLength(Dictionary<string, string> headers)
    {
        if (headers.TryGetValue("content-length", out var val) && long.TryParse(val, out var len))
            return len;
        return -1;
    }

    private static async Task<(string Method, string Path, Dictionary<string, string> Headers, byte[] Leftover)>
        ReadHttpHeaderAsync(Stream stream, CancellationToken ct)
    {
        var buffer = new List<byte>(4096);
        var temp = new byte[4096];
        int headerEnd = -1;

        while (headerEnd < 0 && buffer.Count < 64 * 1024)
        {
            int n = await stream.ReadAsync(temp, ct);
            if (n == 0) return ("", "", new(), Array.Empty<byte>());
            buffer.AddRange(temp.AsSpan(0, n).ToArray());

            for (int i = Math.Max(0, buffer.Count - n - 3); i <= buffer.Count - 4; i++)
            {
                if (buffer[i] == '\r' && buffer[i + 1] == '\n' && buffer[i + 2] == '\r' && buffer[i + 3] == '\n')
                {
                    headerEnd = i + 4;
                    break;
                }
            }
        }

        if (headerEnd < 0)
            return ("", "", new(), Array.Empty<byte>());

        var headerText = Encoding.ASCII.GetString(buffer.GetRange(0, headerEnd - 4).ToArray());
        var leftover = buffer.GetRange(headerEnd, buffer.Count - headerEnd).ToArray();
        var lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
            return ("", "", new(), Array.Empty<byte>());

        var requestParts = lines[0].Split(' ');
        if (requestParts.Length < 2)
            return ("", "", new(), Array.Empty<byte>());

        var method = requestParts[0].ToUpperInvariant();
        var path = requestParts[1].Split('?')[0];
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 1; i < lines.Length; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon > 0)
            {
                var k = lines[i].Substring(0, colon).Trim().ToLowerInvariant();
                var v = lines[i].Substring(colon + 1).Trim();
                headers[k] = v;
            }
        }

        return (method, path, headers, leftover);
    }

    private static async Task<byte[]> ReadBodyExactAsync(Stream stream, long length, int maxBytes, CancellationToken ct)
    {
        if (length < 0 || length > maxBytes)
            throw new InvalidOperationException("Invalid body length.");
        var data = new byte[length];
        int total = 0;
        while (total < length)
        {
            int n = await stream.ReadAsync(data.AsMemory(total, (int)length - total), ct);
            if (n == 0) break;
            total += n;
        }
        return data;
    }

    private static async Task WriteJsonResponseAsync(Stream stream, int code, string status, object payload, CancellationToken ct)
    {
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        var header = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {code} {status}\r\n" +
            $"Content-Type: application/json; charset=utf-8\r\n" +
            $"Content-Length: {body.Length}\r\n" +
            $"Connection: close\r\n\r\n");
        await stream.WriteAsync(header, ct);
        await stream.WriteAsync(body, ct);
        await stream.FlushAsync(ct);
    }

    private static async Task WriteTextResponseAsync(Stream stream, int code, string status, string text, CancellationToken ct)
    {
        var body = Encoding.UTF8.GetBytes(text);
        var header = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {code} {status}\r\n" +
            $"Content-Type: text/plain; charset=utf-8\r\n" +
            $"Content-Length: {body.Length}\r\n" +
            $"Connection: close\r\n\r\n");
        await stream.WriteAsync(header, ct);
        await stream.WriteAsync(body, ct);
        await stream.FlushAsync(ct);
    }

    public void Dispose() => Stop();

    private sealed class PrefixedStream : Stream
    {
        private readonly byte[] _prefix;
        private readonly Stream _inner;
        private int _pos;

        public PrefixedStream(byte[] prefix, Stream inner)
        {
            _prefix = prefix;
            _inner = inner;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_pos < _prefix.Length)
            {
                int copy = Math.Min(count, _prefix.Length - _pos);
                Buffer.BlockCopy(_prefix, _pos, buffer, offset, copy);
                _pos += copy;
                return copy;
            }
            return _inner.Read(buffer, offset, count);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_pos < _prefix.Length)
            {
                int copy = Math.Min(buffer.Length, _prefix.Length - _pos);
                _prefix.AsSpan(_pos, copy).CopyTo(buffer.Span);
                _pos += copy;
                return ValueTask.FromResult(copy);
            }
            return _inner.ReadAsync(buffer, cancellationToken);
        }
    }

    private sealed class LimitedReadStream : Stream
    {
        private readonly Stream _inner;
        private long _remaining;

        public LimitedReadStream(Stream inner, long remaining)
        {
            _inner = inner;
            _remaining = remaining;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_remaining <= 0) return 0;
            int toRead = (int)Math.Min(count, _remaining);
            int n = _inner.Read(buffer, offset, toRead);
            _remaining -= n;
            return n;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_remaining <= 0) return 0;
            int toRead = (int)Math.Min(buffer.Length, _remaining);
            int n = await _inner.ReadAsync(buffer.Slice(0, toRead), cancellationToken);
            _remaining -= n;
            return n;
        }
    }
}
