using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(args.Length > 0 && args[0].StartsWith("--urls")
    ? args.Skip(1).FirstOrDefault() ?? "http://0.0.0.0:45680"
    : Environment.GetEnvironmentVariable("QUICKBEAM_RELAY_URLS") ?? "http://0.0.0.0:45680");

var app = builder.Build();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(25) });

var clients = new ConcurrentDictionary<string, ConnectedClient>(StringComparer.OrdinalIgnoreCase);

app.MapGet("/", () => Results.Ok(new
{
    service = "QuickBeam Relay",
    version = 1,
    online = clients.Count,
    ws = "/ws?id=<deviceId>&name=<deviceName>&platform=<windows|android>"
}));

app.Map("/ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    var id = context.Request.Query["id"].ToString().Trim();
    var name = context.Request.Query["name"].ToString().Trim();
    var platform = context.Request.Query["platform"].ToString().Trim();
    if (string.IsNullOrEmpty(id) || id.Length > 64)
    {
        context.Response.StatusCode = 400;
        return;
    }

    using var ws = await context.WebSockets.AcceptWebSocketAsync();
    var client = new ConnectedClient
    {
        Id = id,
        Name = string.IsNullOrEmpty(name) ? id : name,
        Platform = string.IsNullOrEmpty(platform) ? "unknown" : platform,
        Socket = ws
    };

    if (clients.TryGetValue(id, out var old))
    {
        try { old.Socket.Abort(); } catch { }
    }
    clients[id] = client;
    Console.WriteLine($"[+] {client.Name} ({client.Platform}) connected. Online: {clients.Count}");
    await BroadcastPeerListAsync();

    var buffer = new byte[128 * 1024];
    using var ms = new MemoryStream();
    try
    {
        while (ws.State == WebSocketState.Open)
        {
            ms.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(buffer, CancellationToken.None);
                if (result.MessageType == WebSocketMessageType.Close)
                    goto Done;
                ms.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            var payload = ms.ToArray();
            if (result.MessageType == WebSocketMessageType.Text)
            {
                await ForwardTextAsync(payload);
            }
            else if (result.MessageType == WebSocketMessageType.Binary)
            {
                await ForwardBinaryAsync(payload);
            }
        }
    }
    catch { }
Done:
    if (clients.TryGetValue(id, out var cur) && ReferenceEquals(cur, client))
        clients.TryRemove(id, out _);

    Console.WriteLine($"[-] {client.Name} disconnected. Online: {clients.Count}");
    await BroadcastPeerListAsync();
});

app.Run();

async Task BroadcastPeerListAsync()
{
    var list = clients.Values.Select(c => new { id = c.Id, name = c.Name, platform = c.Platform }).ToList();
    var json = JsonSerializer.SerializeToUtf8Bytes(new { type = "peer_list", peers = list });
    foreach (var c in clients.Values)
    {
        if (c.Socket.State == WebSocketState.Open)
            await SafeSendAsync(c, json, WebSocketMessageType.Text);
    }
}

async Task ForwardTextAsync(byte[] payload)
{
    try
    {
        using var doc = JsonDocument.Parse(payload);
        if (!doc.RootElement.TryGetProperty("to", out var toProp))
            return;
        var to = toProp.GetString();
        if (!string.IsNullOrEmpty(to) && clients.TryGetValue(to, out var target))
            await SafeSendAsync(target, payload, WebSocketMessageType.Text);
    }
    catch { }
}

async Task ForwardBinaryAsync(byte[] payload)
{
    // Format: [1 byte toLen][toId UTF8]...
    if (payload.Length < 2) return;
    int toLen = payload[0];
    if (payload.Length < 1 + toLen) return;
    var toId = Encoding.UTF8.GetString(payload, 1, toLen);
    if (clients.TryGetValue(toId, out var target))
        await SafeSendAsync(target, payload, WebSocketMessageType.Binary);
}

async Task SafeSendAsync(ConnectedClient target, byte[] data, WebSocketMessageType type)
{
    if (target.Socket.State != WebSocketState.Open) return;
    await target.SendLock.WaitAsync();
    try
    {
        if (target.Socket.State == WebSocketState.Open)
            await target.Socket.SendAsync(data, type, true, CancellationToken.None);
    }
    catch { }
    finally
    {
        target.SendLock.Release();
    }
}

sealed class ConnectedClient
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Platform { get; set; } = "";
    public WebSocket Socket { get; set; } = null!;
    public SemaphoreSlim SendLock { get; } = new(1, 1);
}
