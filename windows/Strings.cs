using System.Globalization;

namespace QuickBeam;

public static class Strings
{
    private static bool _isRu = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase);

    public static bool IsRu => _isRu;

    public static void Apply(string preference)
    {
        _isRu = (preference?.Trim().ToLowerInvariant()) switch
        {
            "ru" => true,
            "en" => false,
            _ => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase)
        };
    }

    public static string AppTitle => _isRu ? "QuickBeam — Передача файлов" : "QuickBeam — File Transfer";
    public static string AppSubtitle(string deviceName) => _isRu
        ? $"{deviceName}  •  ПК ⇄ Android  •  AES-256-GCM"
        : $"{deviceName}  •  PC ⇄ Android  •  AES-256-GCM";
    public static string TabDevices => _isRu ? "Устройства" : "Devices";
    public static string TabSettings => _isRu ? "Настройки" : "Settings";
    public static string BtnExit => _isRu ? "Выход" : "Exit";
    public static string BtnSendFile => _isRu ? "Отправить файл..." : "Send file...";
    public static string BtnShowPin => _isRu ? "Показать PIN" : "Show PIN";
    public static string BtnPairIp => _isRu ? "Сопрячь по IP..." : "Pair by IP...";
    public static string BtnDownloads => _isRu ? "Папка загрузок" : "Downloads";
    public static string BtnRefresh => _isRu ? "Обновить" : "Refresh";
    public static string BtnRemoveSelected => _isRu ? "Удалить выбранное" : "Remove selected";
    public static string BtnBrowse => _isRu ? "Обзор..." : "Browse...";
    public static string BtnSaveSettings => _isRu ? "Сохранить настройки" : "Save settings";
    public static string BtnSaved => _isRu ? "✓ Сохранено" : "✓ Saved";
    public static string BtnNext => _isRu ? "Далее" : "Next";
    public static string BtnPair => _isRu ? "Сопрячь" : "Pair";
    public static string BtnSend => _isRu ? "Отправить" : "Send";
    public static string BtnClose => _isRu ? "Закрыть" : "Close";
    public static string BtnOpen => _isRu ? "Открыть QuickBeam" : "Open QuickBeam";
    public static string UpdateAvailable(string ver) => _isRu
        ? $"⬇ Доступно обновление: {ver}"
        : $"⬇ Update available: {ver}";
    public static string UpdateDownloading(int pct) => _isRu
        ? $"⏳ Скачивание обновления... {pct}%"
        : $"⏳ Downloading update... {pct}%";
    public static string UpdateFailed(string msg) => _isRu
        ? $"Не удалось скачать обновление:\n{msg}"
        : $"Failed to download update:\n{msg}";
    public static string CheckUpdates => _isRu ? "Проверить обновления" : "Check for updates";
    public static string CheckingUpdates => _isRu ? "Проверка..." : "Checking...";
    public static string UpToDate(string ver) => _isRu ? $"✓ Установлена последняя версия ({ver})" : $"✓ You have the latest version ({ver})";
    public static string SectionGeneral => _isRu ? "Сеть и файлы" : "Network & Files";
    public static string SectionAppearance => _isRu ? "Внешний вид и язык" : "Appearance & Language";
    public static string SectionIntegration => _isRu ? "Интеграция с Windows" : "Windows Integration";
    public static string SectionUpdates => _isRu ? "Обновления и о программе" : "Updates & About";
    public static string VersionLabel(string ver) => _isRu ? $"Версия {ver}" : $"Version {ver}";

    public static string PinInactive => _isRu ? "PIN не активен" : "PIN inactive";
    public static string PinActive(string pin) => _isRu ? $"PIN: {pin}  •  3 мин" : $"PIN: {pin}  •  3 min";

    public static string CardDiscovered => _isRu ? "Найдены в сети" : "Discovered on network";
    public static string CardPaired => _isRu ? "Сопряжённые устройства" : "Paired devices";
    public static string CardLog => _isRu ? "Журнал событий" : "Activity log";

    public static string PeerRelaySub => _isRu
        ? "Доступен через интернет (двойной клик для сопряжения)"
        : "Available via Relay (double-click to pair)";
    public static string PeerLanSub(string addr, int port) => _isRu
        ? $"{addr}:{port}  •  двойной клик для сопряжения"
        : $"{addr}:{port}  •  double-click to pair";
    public static string PairedWaiting => _isRu ? "Ожидает подключения" : "Waiting for connection";
    public static string PairedLastIp(string addr, int port) => _isRu
        ? $"Последний IP: {addr}:{port}"
        : $"Last IP: {addr}:{port}";

    public static string RelayOff => _isRu ? "● Relay: выключен" : "● Relay: off";
    public static string RelayOn => _isRu ? "● Relay: подключён" : "● Relay: connected";
    public static string RelayReconnecting => _isRu ? "● Relay: переподключение..." : "● Relay: reconnecting...";
    public static string NoNetwork => _isRu ? "нет сети" : "no network";
    public static string IpLabel(string ips, int port) => _isRu
        ? $"IP: {ips}  (порт {port})"
        : $"IP: {ips}  (port {port})";

    public static string SettingName => _isRu ? "Имя этого ПК:" : "Device name:";
    public static string SettingDir => _isRu ? "Папка загрузок:" : "Download folder:";
    public static string SettingRelay => _isRu ? "Relay URL (WAN):" : "Relay URL (WAN):";
    public static string SettingRelayPlaceholder => _isRu ? "ws://ip:45680/ws (необязательно)" : "ws://ip:45680/ws (optional)";
    public static string SettingLanguage => _isRu ? "Язык:" : "Language:";
    public static string SettingTheme => _isRu ? "Тема:" : "Theme:";
    public static string SettingContextMenu => _isRu
        ? "Добавить «Отправить файл через QuickBeam» в меню Проводника"
        : "Add \"Send file via QuickBeam\" to Explorer context menu";
    public static string SettingAutostart => _isRu
        ? "Запускать вместе с Windows (свернуто в трей)"
        : "Launch at Windows startup (minimized to tray)";
    public static string OptionSystem => _isRu ? "Системный" : "System default";
    public static string OptionThemeSystem => _isRu ? "Системная" : "System default";
    public static string OptionThemeLight => _isRu ? "Светлая" : "Light";
    public static string OptionThemeDark => _isRu ? "Тёмная" : "Dark";

    public static string LogPairingEnabled(string pin) => _isRu
        ? $"Режим сопряжения включён. PIN: {pin} (действует 3 минуты)."
        : $"Pairing enabled. PIN: {pin} (valid for 3 minutes).";
    public static string LogRefreshing => _isRu ? "Обновление списка устройств..." : "Refreshing device list...";
    public static string RefreshedMsg(int found, int paired) => _isRu
        ? $"Список обновлён: в сети — {found}, сопряжено — {paired}"
        : $"List refreshed: online — {found}, paired — {paired}";
    public static string LogSaved => _isRu ? "Настройки сохранены." : "Settings saved.";
    public static string LogRemoved(string name) => _isRu ? $"Удалено устройство: {name}" : $"Removed device: {name}";
    public static string LogPaired(string name) => _isRu ? $"Успешно сопряжено: {name}" : $"Successfully paired: {name}";
    public static string LogPairing(string host, int port) => _isRu ? $"Сопряжение с {host}:{port}..." : $"Pairing with {host}:{port}...";
    public static string LogPairError(string msg) => _isRu ? $"Ошибка сопряжения: {msg}" : $"Pairing error: {msg}";
    public static string TrayPaired(string name) => _isRu ? $"Сопряжено устройство: {name}" : $"Device paired: {name}";
    public static string TrayReceivedTitle => _isRu ? "QuickBeam — файл получен" : "QuickBeam — file received";
    public static string TrayReceivedBody(string file, string size, string peer) => _isRu
        ? $"{file} ({size}) от {peer}"
        : $"{file} ({size}) from {peer}";
    public static string PairRelayHint => _isRu
        ? "Для первичного сопряжения укажите IP:порт устройства (или используйте одну Wi-Fi сеть)."
        : "For initial pairing, enter the device IP:port (or use the same Wi-Fi network).";
    public static string PairIpTitle => _isRu ? "Сопряжение по IP" : "Pair by IP";
    public static string PairIpPrompt => _isRu ? "Введите IP:порт целевого устройства:" : "Enter target device IP:port:";
    public static string EnterPinTitle => _isRu ? "Введите PIN" : "Enter PIN";
    public static string EnterPinPrompt(string host) => _isRu ? $"6-значный PIN с устройства {host}:" : $"6-digit PIN shown on {host}:";
    public static string PinMustBe6 => _isRu ? "PIN должен состоять из 6 цифр." : "PIN must be 6 digits.";
    public static string PairSuccess(string name) => _isRu ? $"Устройство «{name}» успешно сопряжено!" : $"Device \"{name}\" paired successfully!";
    public static string PairFailed(string msg) => _isRu ? $"Ошибка сопряжения:\n{msg}" : $"Pairing failed:\n{msg}";
    public static string PickFilesTitle => _isRu ? "Выберите файл(ы) для отправки" : "Select file(s) to send";

    public static string SendDialogTitle => _isRu ? "QuickBeam — Отправка файла" : "QuickBeam — Send File";
    public static string SendPickTarget => _isRu ? "Выберите устройство для отправки" : "Select a device to send to";
    public static string SendManualLabel => _isRu ? "IP:порт вручную:" : "Manual IP:port:";
    public static string SendManualPlaceholder => _isRu ? "192.168.1.15:45679 (необязательно)" : "192.168.1.15:45679 (optional)";
    public static string SendNoPaired => _isRu
        ? "Нет сопряжённых устройств. Сначала выполните сопряжение (PIN)."
        : "No paired devices yet. Pair with PIN first.";
    public static string SendDone => _isRu ? "✓ Готово! Файл(ы) успешно отправлены." : "✓ Done! File(s) sent successfully.";
    public static string SendCanceled => _isRu ? "Отправка отменена." : "Transfer canceled.";
    public static string SendError => _isRu ? "Ошибка отправки." : "Send failed.";
    public static string SendPickWarning => _isRu ? "Выберите сопряжённое устройство из списка." : "Select a paired device from the list.";
    public static string SendOfflineWarning => _isRu
        ? "Устройство не найдено в сети. Укажите IP:порт вручную или настройте Relay."
        : "Device not found on network. Enter IP:port manually or configure Relay.";
    public static string SendFailedBody(string msg) => _isRu ? $"Не удалось отправить файл:\n{msg}" : $"Failed to send file:\n{msg}";
    public static string SendingItem(int i, int total, string name) => _isRu
        ? $"Отправка ({i}/{total}): {name}..."
        : $"Sending ({i}/{total}): {name}...";
    public static string RelayOnlineLabel => _isRu ? "онлайн через интернет" : "online via Relay";
    public static string OfflineLabel => _isRu ? "офлайн" : "offline";
    public static string PairedBadge => _isRu ? "Сопряжён" : "Paired";
    public static string FileLabel(string name) => _isRu ? $"Файл: {name}" : $"File: {name}";
    public static string FilesLabel(int count, string preview) => _isRu ? $"Файлов: {count} ({preview}...)" : $"Files: {count} ({preview}...)";
}
