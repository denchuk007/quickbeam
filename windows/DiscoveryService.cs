using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace QuickBeam;

public sealed class DiscoveryService : IDisposable
{
    private readonly ConfigStore _store;
    private readonly ConcurrentDictionary<string, DiscoveredPeer> _peers = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _cts;
    private Task? _listenTask;
    private Task? _broadcastTask;

    public event Action? PeersChanged;

    public DiscoveryService(ConfigStore store)
    {
        _store = store;
    }

    public IReadOnlyList<DiscoveredPeer> GetPeers()
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-15);
        return _peers.Values
            .Where(p => p.LastSeenUtc >= cutoff)
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _listenTask = Task.Run(() => ListenLoopAsync(_cts.Token));
        _broadcastTask = Task.Run(() => BroadcastLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _listenTask?.Wait(500); } catch { }
        try { _broadcastTask?.Wait(500); } catch { }
        _cts?.Dispose();
        _cts = null;
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        using var udp = new UdpClient();
        udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        udp.Client.Bind(new IPEndPoint(IPAddress.Any, Protocol.DiscoveryPort));

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var result = await udp.ReceiveAsync(ct);
                var json = Encoding.UTF8.GetString(result.Buffer);
                var beacon = JsonSerializer.Deserialize<BeaconMessage>(json);
                if (beacon == null || beacon.App != Protocol.AppId)
                    continue;
                if (string.Equals(beacon.Id, _store.Config.DeviceId, StringComparison.OrdinalIgnoreCase))
                    continue;

                var ip = result.RemoteEndPoint.Address.MapToIPv4().ToString();
                bool isNew = !_peers.ContainsKey(beacon.Id);
                _peers[beacon.Id] = new DiscoveredPeer
                {
                    Id = beacon.Id,
                    Name = string.IsNullOrWhiteSpace(beacon.Name) ? ip : beacon.Name,
                    Platform = beacon.Platform,
                    Address = ip,
                    Port = beacon.Port > 0 ? beacon.Port : Protocol.TransferPort,
                    ViaRelay = false,
                    LastSeenUtc = DateTime.UtcNow
                };

                _store.UpdatePeerEndpoint(beacon.Id, ip, beacon.Port);
                if (isNew)
                    PeersChanged?.Invoke();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(500, ct).ContinueWith(_ => { });
            }
        }
    }

    private async Task BroadcastLoopAsync(CancellationToken ct)
    {
        using var udp = new UdpClient { EnableBroadcast = true };

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var beacon = new BeaconMessage
                {
                    App = Protocol.AppId,
                    Version = Protocol.Version,
                    Id = _store.Config.DeviceId,
                    Name = _store.Config.DeviceName,
                    Platform = "windows",
                    Port = _store.Config.Port
                };
                var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(beacon));

                // Global broadcast
                try
                {
                    await udp.SendAsync(bytes, new IPEndPoint(IPAddress.Broadcast, Protocol.DiscoveryPort), ct);
                }
                catch { }

                // Directed subnet broadcasts for multi-NIC Windows machines
                foreach (var target in GetSubnetBroadcasts())
                {
                    try
                    {
                        await udp.SendAsync(bytes, new IPEndPoint(target, Protocol.DiscoveryPort), ct);
                    }
                    catch { }
                }

                // Prune stale peers
                var cutoff = DateTime.UtcNow.AddSeconds(-15);
                bool removed = false;
                foreach (var kv in _peers)
                {
                    if (kv.Value.LastSeenUtc < cutoff)
                    {
                        removed |= _peers.TryRemove(kv.Key, out _);
                    }
                }
                if (removed)
                    PeersChanged?.Invoke();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch { }

            try { await Task.Delay(3000, ct); } catch { break; }
        }
    }

    private static List<IPAddress> GetSubnetBroadcasts()
    {
        var list = new List<IPAddress>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null)
                        continue;

                    var ipBytes = ua.Address.GetAddressBytes();
                    var maskBytes = ua.IPv4Mask.GetAddressBytes();
                    var bcast = new byte[4];
                    for (int i = 0; i < 4; i++)
                        bcast[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
                    list.Add(new IPAddress(bcast));
                }
            }
        }
        catch { }
        return list;
    }

    public static List<string> GetLocalIpAddresses()
    {
        var result = new List<string>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        result.Add(ua.Address.ToString());
                }
            }
        }
        catch { }
        return result;
    }

    public void Dispose() => Stop();
}
