using System.Text.Json.Serialization;

namespace QuickBeam;

public static class Protocol
{
    public const string AppId = "quickbeam";
    public const int Version = 1;
    public const int DiscoveryPort = 45678;
    public const int TransferPort = 45679;
    public const int ChunkSize = 64 * 1024; // 64 KB
    public const int TagSize = 16;
    public const int NonceSize = 12;
    public const int KeySize = 32;
    public const int Pbkdf2Iterations = 50_000;
}

public sealed class BeaconMessage
{
    [JsonPropertyName("app")] public string App { get; set; } = Protocol.AppId;
    [JsonPropertyName("v")] public int Version { get; set; } = Protocol.Version;
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("platform")] public string Platform { get; set; } = "windows";
    [JsonPropertyName("port")] public int Port { get; set; } = Protocol.TransferPort;
}

public sealed class InfoResponse
{
    [JsonPropertyName("app")] public string App { get; set; } = Protocol.AppId;
    [JsonPropertyName("v")] public int Version { get; set; } = Protocol.Version;
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("platform")] public string Platform { get; set; } = "windows";
    [JsonPropertyName("pairingActive")] public bool PairingActive { get; set; }
    [JsonPropertyName("nonce")] public string Nonce { get; set; } = "";
}

public sealed class PairRequest
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("platform")] public string Platform { get; set; } = "windows";
    [JsonPropertyName("salt")] public string Salt { get; set; } = "";
    [JsonPropertyName("tag")] public string Tag { get; set; } = "";
    [JsonPropertyName("nonce")] public string Nonce { get; set; } = "";
}

public sealed class PairResponse
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("platform")] public string Platform { get; set; } = "windows";
    [JsonPropertyName("respNonce")] public string RespNonce { get; set; } = "";
    [JsonPropertyName("sealedKey")] public string SealedKey { get; set; } = "";
}

public sealed class DiscoveredPeer
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Platform { get; set; } = "";
    public string Address { get; set; } = "";
    public int Port { get; set; } = Protocol.TransferPort;
    public bool ViaRelay { get; set; }
    public DateTime LastSeenUtc { get; set; } = DateTime.UtcNow;

    public string EndpointLabel => ViaRelay ? "Relay" : $"{Address}:{Port}";
}

public sealed class PairedPeer
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("platform")] public string Platform { get; set; } = "";
    [JsonPropertyName("keyBase64")] public string KeyBase64 { get; set; } = "";
    [JsonPropertyName("lastAddress")] public string? LastAddress { get; set; }
    [JsonPropertyName("lastPort")] public int LastPort { get; set; } = Protocol.TransferPort;
    [JsonPropertyName("pairedAtUtc")] public DateTime PairedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AppConfig
{
    [JsonPropertyName("deviceId")] public string DeviceId { get; set; } = "";
    [JsonPropertyName("deviceName")] public string DeviceName { get; set; } = Environment.MachineName;
    [JsonPropertyName("port")] public int Port { get; set; } = Protocol.TransferPort;
    [JsonPropertyName("downloadDir")] public string DownloadDir { get; set; } = "";
    [JsonPropertyName("relayUrl")] public string RelayUrl { get; set; } = "";
    [JsonPropertyName("language")] public string Language { get; set; } = "system";
    [JsonPropertyName("theme")] public string Theme { get; set; } = "system";
    [JsonPropertyName("peers")] public List<PairedPeer> Peers { get; set; } = new();
}
