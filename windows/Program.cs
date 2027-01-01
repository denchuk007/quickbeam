using System.IO.Pipes;
using System.Text;

namespace QuickBeam;

internal static class Program
{
    private const string MutexName = "QuickBeam-SingleInstance-Mutex";
    private static string PipeName => $"QuickBeam-IPC-{Environment.UserName}";

    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        ApplicationConfiguration.Initialize();

        // Handle CLI registration flags used by installer
        if (args.Contains("--register-context-menu", StringComparer.OrdinalIgnoreCase))
        {
            ExplorerIntegration.RegisterContextMenu();
            return;
        }
        if (args.Contains("--unregister-context-menu", StringComparer.OrdinalIgnoreCase))
        {
            ExplorerIntegration.UnregisterContextMenu();
            return;
        }

        var sendFiles = ParseSendFiles(args);
        bool startInTray = args.Contains("--tray", StringComparer.OrdinalIgnoreCase);

        using var mutex = new Mutex(true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            // Forward command to running instance via named pipe
            TrySendIpc(sendFiles.Length > 0 ? sendFiles : new[] { "__SHOW__" });
            return;
        }

        var store = new ConfigStore();
        Strings.Apply(store.Config.Language);
        Theme.Apply(store.Config.Theme);
        var pairing = new PairingState();
        var discovery = new DiscoveryService(store);
        var server = new TransferServer(store, pairing);
        var client = new TransferClient(store);
        var relay = new RelayClient(store);

        try { server.Start(); }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось открыть порт {store.Config.Port}:\n{ex.Message}", "QuickBeam", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        discovery.Start();
        relay.Restart();

        var form = new MainForm(store, discovery, pairing, server, client, relay, startInTray && sendFiles.Length == 0);

        using var ipcCts = new CancellationTokenSource();
        var ipcTask = Task.Run(() => IpcLoopAsync(form, ipcCts.Token));

        if (sendFiles.Length > 0)
        {
            form.Shown += (_, _) => form.OpenSendDialog(sendFiles);
        }

        Application.Run(form);

        ipcCts.Cancel();
        relay.Dispose();
        discovery.Dispose();
        server.Dispose();
        try { ipcTask.Wait(300); } catch { }
    }

    private static string[] ParseSendFiles(string[] args)
    {
        var files = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--send", StringComparison.OrdinalIgnoreCase))
            {
                for (int j = i + 1; j < args.Length; j++)
                {
                    if (!args[j].StartsWith("--"))
                        files.Add(args[j]);
                }
                break;
            }
        }
        return files.ToArray();
    }

    private static void TrySendIpc(string[] items)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            pipe.Connect(1500);
            var payload = string.Join("\n", items);
            var bytes = Encoding.UTF8.GetBytes(payload);
            pipe.Write(bytes, 0, bytes.Length);
            pipe.Flush();
        }
        catch { }
    }

    private static async Task IpcLoopAsync(MainForm form, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await pipe.WaitForConnectionAsync(ct);
                using var reader = new StreamReader(pipe, Encoding.UTF8);
                var content = await reader.ReadToEndAsync(ct);
                var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (lines.Length == 0) continue;

                if (form.IsExiting || form.IsDisposed || !form.IsHandleCreated) break;
                form.BeginInvoke(() =>
                {
                    if (form.IsExiting || form.IsDisposed) return;
                    if (lines.Length == 1 && lines[0] == "__SHOW__")
                        form.ShowFromTray();
                    else
                        form.OpenSendDialog(lines);
                });
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                await Task.Delay(200, ct).ContinueWith(_ => { });
            }
        }
    }
}
