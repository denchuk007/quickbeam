package com.quickbeam.app

import java.util.Locale

class QbStrings(private val isRu: Boolean) {
    val appSubtitle get() = if (isRu) "Передача файлов  •  AES-256-GCM" else "File Transfer  •  AES-256-GCM"
    val exit get() = if (isRu) "Выход" else "Exit"
    val sendFile get() = if (isRu) "Отправить файл" else "Send file"
    val showPin get() = if (isRu) "Показать PIN" else "Show PIN"
    val pairByIp get() = if (isRu) "Сопрячь по IP" else "Pair by IP"
    val downloads get() = if (isRu) "Загрузки" else "Downloads"
    val openFile get() = if (isRu) "Открыть" else "Open"
    val openFolder get() = if (isRu) "Папка" else "Folder"
    val cardReceived get() = if (isRu) "Полученные файлы" else "Received files"
    val cardReceivedHint get() = if (isRu) "нажмите, чтобы открыть" else "tap to open"
    val cannotOpenFile get() = if (isRu) "Нет приложения для открытия этого файла" else "No app found to open this file"
    val cannotOpenFolder get() = if (isRu) "Не удалось открыть папку загрузок" else "Could not open Downloads folder"
    val refreshList get() = if (isRu) "Обновить список" else "Refresh list"
    val refreshing get() = if (isRu) "Обновление списка..." else "Refreshing list..."
    fun refreshed(found: Int, paired: Int) = if (isRu)
        "Список обновлён: в сети — $found, сопряжено — $paired"
    else
        "List refreshed: online — $found, paired — $paired"

    val pinInactive get() = if (isRu) "PIN не активен" else "PIN inactive"
    fun pinActive(pin: String) = if (isRu) "PIN: $pin  •  3 мин" else "PIN: $pin  •  3 min"
    val noNetwork get() = if (isRu) "нет сети" else "no network"
    fun ipLine(ips: String, port: Int) = if (isRu) "IP: $ips  (порт $port)" else "IP: $ips  (port $port)"
    val relayOff get() = if (isRu) "● Relay: выключен" else "● Relay: off"
    val relayOn get() = if (isRu) "● Relay: подключён" else "● Relay: connected"
    val relayReconnecting get() = if (isRu) "● Relay: переподключение..." else "● Relay: reconnecting..."

    val cardDiscovered get() = if (isRu) "Найдены в сети" else "Discovered on network"
    val cardDiscoveredHint get() = if (isRu) "нажмите для пары" else "tap to pair"
    val cardPaired get() = if (isRu) "Сопряжённые устройства" else "Paired devices"
    val cardPairedHint get() = if (isRu) "зажать — удалить" else "hold to remove"
    val emptyDiscovered get() = if (isRu) "Поиск устройств в локальной сети..." else "Searching local network..."
    val emptyPaired get() = if (isRu)
        "Пока нет сопряжённых устройств.\nНажмите «Показать PIN» или выберите устройство выше."
    else
        "No paired devices yet.\nTap \"Show PIN\" or select a device above."
    val relayOnline get() = if (isRu) "Онлайн через интернет" else "Online via Relay"
    val waitingConnection get() = if (isRu) "Ожидает подключения" else "Waiting for connection"
    fun lastIp(addr: String, port: Int) = if (isRu) "Последний IP: $addr:$port" else "Last IP: $addr:$port"
    val footerHint get() = if (isRu)
        "Файлы сохраняются в Загрузки / QuickBeam\nРаботает между ПК ⇄ телефон и телефон ⇄ телефон"
    else
        "Files are saved to Downloads / QuickBeam\nWorks PC ⇄ phone and phone ⇄ phone"

    val pairRelayHint get() = if (isRu)
        "Для первичного сопряжения нужен Wi-Fi или IP:порт"
    else
        "Use local Wi-Fi or IP:port for initial pairing"
    val pairIpTitle get() = if (isRu) "Сопряжение по IP" else "Pair by IP"
    val next get() = if (isRu) "Далее" else "Next"
    val cancel get() = if (isRu) "Отмена" else "Cancel"
    val pair get() = if (isRu) "Сопрячь" else "Pair"
    val save get() = if (isRu) "Сохранить" else "Save"
    val saved get() = if (isRu) "Сохранено" else "Saved"
    val remove get() = if (isRu) "Удалить" else "Remove"
    val removeTitle get() = if (isRu) "Удалить устройство?" else "Remove device?"
    fun pinFrom(host: String) = if (isRu) "PIN с $host" else "PIN from $host"
    val pinHint get() = if (isRu) "6-значный PIN" else "6-digit PIN"
    val pinMustBe6 get() = if (isRu) "PIN должен содержать 6 цифр" else "PIN must be 6 digits"
    fun pairedOk(name: String) = if (isRu) "Сопряжено: $name" else "Paired: $name"
    fun errorPrefix(msg: String?) = if (isRu) "Ошибка: $msg" else "Error: $msg"

    val settingsTitle get() = if (isRu) "Настройки" else "Settings"
    val settingName get() = if (isRu) "Имя устройства" else "Device name"
    val settingRelay get() = if (isRu) "Relay URL (WAN)" else "Relay URL (WAN)"
    val settingRelayHint get() = if (isRu) "ws://ip:45680/ws (необязательно)" else "ws://ip:45680/ws (optional)"
    val settingLang get() = if (isRu) "Язык" else "Language"
    val settingTheme get() = if (isRu) "Тема" else "Theme"
    val optSystem get() = if (isRu) "Авто" else "Auto"
    val optThemeSystem get() = if (isRu) "Авто" else "Auto"
    val optLight get() = if (isRu) "Светлая" else "Light"
    val optDark get() = if (isRu) "Тёмная" else "Dark"

    val serviceStarting get() = if (isRu) "Сервис ещё запускается..." else "Service is starting..."
    val pairFirst get() = if (isRu)
        "Сначала выполните сопряжение с другим устройством (PIN)"
    else
        "Pair with another device (PIN) first"
    fun sendToTitle(count: Int) = if (isRu) "Отправить $count файл(ов) на:" else "Send $count file(s) to:"
    fun sendingProgress(count: Int, name: String) = if (isRu) "Отправка $count файл(ов) → $name..." else "Sending $count file(s) → $name..."
    fun sentDone(count: Int) = if (isRu) "Готово! Отправлено $count файл(ов)." else "Done! Sent $count file(s)."
    val sendErrorTitle get() = if (isRu) "Ошибка отправки" else "Send failed"
    val offlineError get() = if (isRu)
        "Устройство не найдено в сети и Relay не подключён"
    else
        "Device not found on network and Relay is disconnected"

    fun updateAvailable(tag: String) = if (isRu) "Доступно обновление: $tag" else "Update available: $tag"
    fun updateDownloading(pct: Int) = if (isRu) "Скачивание... $pct%" else "Downloading... $pct%"
    val updateInstallPerm get() = if (isRu)
        "Разрешите установку обновлений и нажмите кнопку снова"
    else
        "Allow installing updates, then tap again"
    val checkUpdates get() = if (isRu) "Проверить обновления" else "Check for updates"
    val checkingUpdates get() = if (isRu) "Проверка..." else "Checking..."
    fun upToDate(ver: String) = if (isRu) "Установлена последняя версия (v$ver)" else "You have the latest version (v$ver)"
    val sectionGeneral get() = if (isRu) "Сеть и устройство" else "Network & Device"
    val sectionAppearance get() = if (isRu) "Внешний вид и язык" else "Appearance & Language"
    val sectionUpdates get() = if (isRu) "Обновления и о программе" else "Updates & About"
    val back get() = if (isRu) "Назад" else "Back"
    fun versionLabel(ver: String) = if (isRu) "Версия v$ver" else "Version v$ver"

    companion object {
        fun resolve(preference: String): QbStrings {
            val isRu = when (preference.trim().lowercase()) {
                "ru" -> true
                "en" -> false
                else -> Locale.getDefault().language.equals("ru", ignoreCase = true)
            }
            return QbStrings(isRu)
        }
    }
}
