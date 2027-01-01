using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace QuickBeam;

public sealed class TransferClient
{
    private readonly ConfigStore _store;
    private readonly HttpClient _http;

    public TransferClient(ConfigStore store)
    {
        _store = store;
        _http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    }

    public async Task<InfoResponse> GetInfoAsync(string host, int port, CancellationToken ct)
    {
        var url = $"http://{host}:{port}/api/info";
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(6));
        var json = await _http.GetStringAsync(url, cts.Token);
        return JsonSerializer.Deserialize<InfoResponse>(json) ?? throw new InvalidOperationException("Пустой ответ от устройства.");
    }

    public async Task<PairedPeer> PairAsync(string host, int port, string pin, CancellationToken ct)
    {
        var info = await GetInfoAsync(host, port, ct);
        if (!info.PairingActive || string.IsNullOrEmpty(info.Nonce))
            throw new InvalidOperationException("На целевом устройстве не включён режим сопряжения.");

        var salt = Crypto.RandomBytes(16);
        var clientNonce = Crypto.RandomBytes(Protocol.NonceSize);
        var pinKey = Crypto.DerivePinKey(pin, salt);
        var tag = Crypto.ComputePairTag(pinKey, _store.Config.DeviceId, info.Nonce);

        var req = new PairRequest
        {
            Id = _store.Config.DeviceId,
            Name = _store.Config.DeviceName,
            Platform = "windows",
            Salt = Convert.ToBase64String(salt),
            Tag = Convert.ToBase64String(tag),
            Nonce = Convert.ToBase64String(clientNonce)
        };

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(10));
        var content = new StringContent(JsonSerializer.Serialize(req), Encoding.UTF8, "application/json");
        var respMsg = await _http.PostAsync($"http://{host}:{port}/api/pair", content, cts.Token);
        var respJson = await respMsg.Content.ReadAsStringAsync(cts.Token);
        var resp = JsonSerializer.Deserialize<PairResponse>(respJson)
            ?? throw new InvalidOperationException("Некорректный ответ сопряжения.");

        if (!resp.Ok)
            throw new InvalidOperationException(resp.Error ?? "Сопряжение отклонено.");

        var respNonce = Convert.FromBase64String(resp.RespNonce);
        var sealedKey = Convert.FromBase64String(resp.SealedKey);
        var aad = Encoding.UTF8.GetBytes($"qb-pair:{resp.Id}:{_store.Config.DeviceId}");
        var sharedKey = Crypto.DecryptBytes(pinKey, respNonce, sealedKey, aad);

        var peer = new PairedPeer
        {
            Id = resp.Id,
            Name = resp.Name,
            Platform = resp.Platform,
            KeyBase64 = Convert.ToBase64String(sharedKey),
            LastAddress = host,
            LastPort = port,
            PairedAtUtc = DateTime.UtcNow
        };
        _store.UpsertPeer(peer);
        return peer;
    }

    public async Task SendFileDirectAsync(
        string host,
        int port,
        PairedPeer peer,
        string filePath,
        Action<long, long>? onProgress,
        CancellationToken ct)
    {
        var fi = new FileInfo(filePath);
        if (!fi.Exists)
            throw new FileNotFoundException("Файл не найден.", filePath);

        var key = Convert.FromBase64String(peer.KeyBase64);
        var baseNonce = Crypto.RandomBytes(Protocol.NonceSize);
        var encodedName = Uri.EscapeDataString(fi.Name);

        // Stream directly over TCP HTTP/1.1 with exact Content-Length for zero buffering
        long chunkCount = (fi.Length + Protocol.ChunkSize - 1) / Protocol.ChunkSize;
        long encryptedTotalLength =
            fi.Length +
            chunkCount * (4 + Protocol.TagSize) +
            4; // end sentinel

        using var tcp = new TcpClient();
        await tcp.ConnectAsync(host, port, ct);
        await using var net = tcp.GetStream();

        var header = Encoding.ASCII.GetBytes(
            $"POST /api/send HTTP/1.1\r\n" +
            $"Host: {host}:{port}\r\n" +
            $"Content-Type: application/octet-stream\r\n" +
            $"Content-Length: {encryptedTotalLength}\r\n" +
            $"X-QB-Sender-Id: {_store.Config.DeviceId}\r\n" +
            $"X-QB-File-Name: {encodedName}\r\n" +
            $"X-QB-File-Size: {fi.Length}\r\n" +
            $"X-QB-Nonce: {Convert.ToBase64String(baseNonce)}\r\n" +
            $"Connection: close\r\n\r\n");
        await net.WriteAsync(header, ct);

        await using (var fs = File.OpenRead(filePath))
        {
            await Crypto.EncryptStreamAsync(
                fs,
                net,
                key,
                baseNonce,
                _store.Config.DeviceId,
                sent => onProgress?.Invoke(sent, fi.Length),
                ct);
        }

        // Read HTTP status line
        using var reader = new StreamReader(net, Encoding.UTF8, leaveOpen: true);
        var statusLine = await reader.ReadLineAsync(ct) ?? "";
        if (!statusLine.Contains(" 200 "))
        {
            var rest = await reader.ReadToEndAsync(ct);
            throw new InvalidOperationException($"Ошибка приёма: {statusLine} {rest}");
        }

        _store.UpdatePeerEndpoint(peer.Id, host, port);
    }
}
