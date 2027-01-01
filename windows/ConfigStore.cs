using System.Text.Json;

namespace QuickBeam;

public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly object _lock = new();

    public string ConfigPath { get; }
    public AppConfig Config { get; private set; }

    public ConfigStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "QuickBeam");
        Directory.CreateDirectory(dir);
        ConfigPath = Path.Combine(dir, "config.json");
        Config = Load();
    }

    private AppConfig Load()
    {
        if (File.Exists(ConfigPath))
        {
            try
            {
                var json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg != null)
                {
                    if (string.IsNullOrWhiteSpace(cfg.DeviceId))
                        cfg.DeviceId = Convert.ToHexString(Crypto.RandomBytes(16)).ToLowerInvariant();
                    if (string.IsNullOrWhiteSpace(cfg.DownloadDir))
                        cfg.DownloadDir = GetDefaultDownloadDir();
                    if (cfg.Port <= 0 || cfg.Port > 65535)
                        cfg.Port = Protocol.TransferPort;
                    return cfg;
                }
            }
            catch
            {
                // Fall through to recreate default config
            }
        }

        var fresh = new AppConfig
        {
            DeviceId = Convert.ToHexString(Crypto.RandomBytes(16)).ToLowerInvariant(),
            DeviceName = Environment.MachineName,
            Port = Protocol.TransferPort,
            DownloadDir = GetDefaultDownloadDir(),
            RelayUrl = ""
        };
        SaveInternal(fresh);
        return fresh;
    }

    public static string GetDefaultDownloadDir()
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var downloads = Path.Combine(userProfile, "Downloads", "QuickBeam");
        Directory.CreateDirectory(downloads);
        return downloads;
    }

    public void Save()
    {
        lock (_lock)
        {
            SaveInternal(Config);
        }
    }

    private void SaveInternal(AppConfig cfg)
    {
        var json = JsonSerializer.Serialize(cfg, JsonOptions);
        File.WriteAllText(ConfigPath, json);
    }

    public PairedPeer? FindPeer(string deviceId)
    {
        lock (_lock)
        {
            return Config.Peers.FirstOrDefault(p => string.Equals(p.Id, deviceId, StringComparison.OrdinalIgnoreCase));
        }
    }

    public void UpsertPeer(PairedPeer peer)
    {
        lock (_lock)
        {
            var existing = Config.Peers.FirstOrDefault(p => string.Equals(p.Id, peer.Id, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.Name = peer.Name;
                existing.Platform = peer.Platform;
                existing.KeyBase64 = peer.KeyBase64;
                if (!string.IsNullOrWhiteSpace(peer.LastAddress))
                    existing.LastAddress = peer.LastAddress;
                if (peer.LastPort > 0)
                    existing.LastPort = peer.LastPort;
                existing.PairedAtUtc = peer.PairedAtUtc;
            }
            else
            {
                Config.Peers.Add(peer);
            }
            SaveInternal(Config);
        }
    }

    public void UpdatePeerEndpoint(string deviceId, string address, int port)
    {
        lock (_lock)
        {
            var existing = Config.Peers.FirstOrDefault(p => string.Equals(p.Id, deviceId, StringComparison.OrdinalIgnoreCase));
            if (existing != null && !string.IsNullOrWhiteSpace(address))
            {
                existing.LastAddress = address;
                existing.LastPort = port > 0 ? port : Protocol.TransferPort;
                SaveInternal(Config);
            }
        }
    }

    public void RemovePeer(string deviceId)
    {
        lock (_lock)
        {
            Config.Peers.RemoveAll(p => string.Equals(p.Id, deviceId, StringComparison.OrdinalIgnoreCase));
            SaveInternal(Config);
        }
    }
}
