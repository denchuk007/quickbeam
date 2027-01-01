<p align="center">
  <img src="docs/images/banner.jpg" alt="QuickBeam Banner" width="100%">
</p>

<h1 align="center">QuickBeam — Передача файлов ПК ⇄ Android</h1>

<p align="center">
  Лёгкий, быстрый и зашифрованный обмен файлами между <strong>Windows</strong> и <strong>Android</strong><br>
  по локальной сети (Wi-Fi / LAN) и через интернет (прямой IP / VPN / собственный Relay).
</p>

<p align="center">
  <a href="https://github.com/denchuk007/quickbeam/actions/workflows/build.yml">
    <img src="https://github.com/denchuk007/quickbeam/actions/workflows/build.yml/badge.svg" alt="Build Status">
  </a>
  <img src="https://img.shields.io/badge/Windows-.NET%208%20WinForms-0078D4?logo=windows&logoColor=white" alt="Windows">
  <img src="https://img.shields.io/badge/Android-Kotlin%20API%2026+-3DDC84?logo=android&logoColor=white" alt="Android">
  <img src="https://img.shields.io/badge/Encryption-AES--256--GCM-2ea44f" alt="AES-256-GCM">
  <img src="https://img.shields.io/badge/License-MIT-blue" alt="License MIT">
</p>

<p align="center">
  <a href="https://github.com/denchuk007/quickbeam/releases/latest"><strong>📥 Скачать последний релиз</strong></a> •
  <a href="#возможности">Возможности</a> •
  <a href="#скриншоты">Скриншоты</a> •
  <a href="#как-это-работает">Архитектура</a> •
  <a href="#безопасность">Безопасность</a> •
  <a href="#сборка">Сборка</a>
</p>

## Скачать

| Платформа | Файл | Описание |
| --- | --- | --- |
| **Windows (x64)** | [**QuickBeam-Setup.exe**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-Setup.exe) | Установщик (меню Проводника + автозапуск + удаление) |
| **Windows (Portable)** | [**QuickBeam-win-x64.zip**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-win-x64.zip) | Портативная версия без установки |
| **Android (8.0+)** | [**QuickBeam-android.apk**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-android.apk) | Установщик для телефона (с меню «Поделиться») |
| **Relay (Linux x64)** | [**QuickBeam-Relay-linux-x64.tar.gz**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-Relay-linux-x64.tar.gz) | Опциональный сервер для передачи через интернет |

> Все версии также доступны на странице [**Releases**](https://github.com/denchuk007/quickbeam/releases).

---

## Возможности

| Функция | Описание |
| --- | --- |
| **Меню Проводника Windows** | Правый клик по любому файлу → **«Отправить через QuickBeam»** (без прав администратора) |
| **Android Share Sheet** | Выберите файл в галерее/проводнике → **«Поделиться» → QuickBeam** (один или несколько файлов) |
| **Автообнаружение в LAN** | Мгновенный поиск устройств в одной Wi-Fi / LAN сети через UDP-маяки (порт `45678`) |
| **Работа через интернет** | Прямой ввод IP:порт (удобно с Tailscale / WireGuard) или свой лёгкий WebSocket **Relay** |
| **End-to-End шифрование** | Сопряжение по 6-значному **PIN** + потоковое шифрование файлов **AES-256-GCM** |
| **Минимум ресурсов** | Нативный .NET 8 WinForms (трей, ~20–30 МБ ОЗУ) и лёгкий Kotlin APK без тяжёлых фреймворков |
| **Автосборка CI/CD** | При каждом пуше в `main` GitHub Actions собирает установщик Windows, APK и Relay |

---

## Скриншоты

> *Иллюстративные макеты интерфейса приложений.*

### Windows — приложение в трее и меню Проводника
<p align="center">
  <img src="docs/images/windows-ui.jpg" alt="QuickBeam Windows UI и контекстное меню Проводника" width="92%">
</p>

### Android — основное окно и меню «Поделиться»
<p align="center">
  <img src="docs/images/android-ui.jpg" alt="QuickBeam Android UI и Share Sheet" width="92%">
</p>

---

## Как это работает

```mermaid
flowchart LR
    PC["Windows PC\n(.NET 8 + Tray)"] -- "UDP 45678\nАвтообнаружение" --> Phone["Android\n(Kotlin + Service)"]
    PC -- "TCP/HTTP 45679\nAES-256-GCM (прямой LAN/VPN)" --> Phone
    PC -. "WSS (опционально)\nE2EE через интернет" .-> Relay["QuickBeam Relay\n(ваш VPS)"]
    Relay -. "WSS (E2EE)" .-> Phone
```

- В одной сети файлы идут **напрямую** между ПК и телефоном на максимальной скорости Wi-Fi/LAN.
- Если устройства в разных сетях, можно указать **IP через VPN** (Tailscale / WireGuard / ZeroTier) или адрес своего **Relay-сервера** — в обоих случаях трафик остаётся зашифрованным end-to-end.

---

## Безопасность

1. **Первичное сопряжение (PIN):**
   - Принимающее устройство генерирует одноразовый **6-значный PIN** (действует 3 минуты, максимум 5 попыток).
   - Ключ выводится через **PBKDF2-HMAC-SHA256** (`50 000` итераций) со случайной солью.
   - Выполняется **HMAC-SHA256 challenge-response**; после проверки сервер передаёт случайный 256-битный `sharedKey`, запечатанный в AES-256-GCM.
2. **Передача файлов:**
   - Каждый файл шифруется потоково чанками по **64 КБ** с помощью **AES-256-GCM**.
   - Уникальный `nonce` на каждый чанк и AAD (`senderId:chunkIndex`) защищают от подмены и перестановки блоков.
   - Relay-сервер пересылает только зашифрованные байты и **не имеет доступа** к содержимому файлов.

---

## Установка и быстрый старт

### 1. Скачать и установить
Скачайте файлы из раздела [**Скачать**](#скачать) выше (или на странице [**Releases**](https://github.com/denchuk007/quickbeam/releases/latest)):
- **Windows:** запустите `QuickBeam-Setup.exe` (или распакуйте `QuickBeam-win-x64.zip`);
- **Android:** установите `QuickBeam-android.apk` (при необходимости разрешите установку из неизвестных источников).

> Новые релизы создаются автоматически при пуше тега (например, `git tag v1.1.0 && git push origin v1.1.0`).

### 2. Сопрячь устройства (один раз)
1. Запустите **QuickBeam** на ПК и на Android (в одной Wi-Fi сети).
2. На принимающем устройстве нажмите **«Показать PIN»** — появится 6-значный код.
3. На отправляющем устройстве выберите найденный ПК/телефон (или нажмите **«Сопрячь по IP»**) и введите PIN.

### 3. Отправлять файлы
- **С ПК на телефон:** правый клик по файлу в Проводнике → **«Отправить через QuickBeam»** (или через иконку в трее).
- **С телефона на ПК:** откройте любой файл/фото → **«Поделиться»** → **QuickBeam**.

---

## Запуск своего Relay-сервера (опционально)

Для передачи файлов через интернет без VPN разверните `QuickBeam.Relay` на любом VPS:

```bash
tar -xzf QuickBeam-Relay-linux-x64.tar.gz
./QuickBeam.Relay --urls http://0.0.0.0:45680
```

В настройках обоих приложений укажите:
- `ws://ВАШ_IP:45680/ws` (или `wss://ваш-домен/ws` за Caddy / nginx с TLS).

---

## Сборка из исходников

### Windows
```powershell
dotnet publish windows/QuickBeam.Windows.csproj -c Release -r win-x64 --self-contained true -o dist/windows
```
Установщик собирается через Inno Setup 6 (`installer/QuickBeam.iss`).

### Relay (Linux / Windows)
```powershell
dotnet publish relay/QuickBeam.Relay.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o dist/relay
```

### Android
Откройте папку `android/` в Android Studio или соберите из консоли (JDK 17 + Android SDK 34):
```bash
cd android
gradle assembleDebug
```

---

## Структура проекта

```text
quickbeam/
├── windows/                 # Десктопное приложение (.NET 8 WinForms, Tray, Explorer menu)
├── android/                 # Android-приложение (Kotlin, Share Sheet, Foreground Service)
├── relay/                   # Опциональный WebSocket-релей (.NET 8) для WAN
├── installer/QuickBeam.iss  # Скрипт установщика Inno Setup 6
├── docs/images/             # Баннер и скриншоты интерфейса
└── .github/workflows/       # GitHub Actions CI/CD (Windows, Android, Relay, Releases)
```

## Сетевые порты (Firewall)

| Порт | Протокол | Назначение |
| --- | --- | --- |
| `45678` | UDP | Автообнаружение устройств в локальной сети |
| `45679` | TCP | Прямая зашифрованная передача файлов и сопряжение |
| `45680` | TCP | Опциональный Relay-сервер (только на VPS) |

## Лицензия

[MIT](LICENSE)
