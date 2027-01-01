using Microsoft.Win32;

namespace QuickBeam;

public static class ExplorerIntegration
{
    private const string FileShellKey = @"Software\Classes\*\shell\QuickBeam";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "QuickBeam";

    public static bool IsContextMenuRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(FileShellKey);
        return key != null;
    }

    public static void RegisterContextMenu()
    {
        var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
        using var key = Registry.CurrentUser.CreateSubKey(FileShellKey);
        key.SetValue("", "Отправить файл через QuickBeam");
        key.SetValue("Icon", $"\"{exePath}\",0");
        using var cmd = key.CreateSubKey("command");
        cmd.SetValue("", $"\"{exePath}\" --send \"%1\"");
    }

    public static void UnregisterContextMenu()
    {
        Registry.CurrentUser.DeleteSubKeyTree(FileShellKey, throwOnMissingSubKey: false);
    }

    public static bool IsAutostartEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunValueName) is string;
    }

    public static void SetAutostart(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            var exePath = Environment.ProcessPath ?? Application.ExecutablePath;
            key.SetValue(RunValueName, $"\"{exePath}\" --tray");
        }
        else
        {
            key.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
    }
}
