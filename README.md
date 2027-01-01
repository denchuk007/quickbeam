# QuickBeam

Лёгкое, быстрое и зашифрованное приложение для обмена файлами между **Windows** и **Android** по локальной сети (Wi-Fi/LAN) и через интернет (прямой IP/VPN или свой релей-сервер).

## Возможности
- **Отправка из Проводника Windows:** правый клик по любому файлу → «Отправить через QuickBeam».
- **Отправка с Android:** системное меню «Поделиться» → **QuickBeam** (поддерживается один или несколько файлов).
- **Автообнаружение в локальной сети:** UDP-маяки на порту `45678`, передача по TCP/HTTP на порту `45679`.
- **Работа через интернет:**
  - прямое подключение по IP/домену (удобно с Tailscale / WireGuard / ZeroTier);
  - или через встроенный лёгкий **Relay-сервер** (`relay/`) — весь трафик всё равно шифруется end-to-end.
- **Безопасность:** сопряжение по одноразовому **6-значному PIN** (PBKDF2-HMAC-SHA256 + HMAC challenge-response), после чего все файлы передаются по потоковому **AES-256-GCM** (почасовая/поблочная аутентификация чанками по 64 КБ).
- **Минимум ресурсов:**
  - Windows: нативный C# / .NET 8 WinForms (трей, ~20–30 МБ ОЗУ, без Electron/Chromium).
  - Android: нативный Kotlin (без тяжёлых фреймворков, маленький APK).
- **CI/CD на GitHub:** при пуше в `main` (или теге `v*`) автоматически собираются:
  - `QuickBeam-Setup.exe` (установщик для Windows с меню Проводника и удалением);
  - `QuickBeam-win-x64.zip` (портативная версия);
  - `QuickBeam-android.apk` (установщик для Android);
  - `QuickBeam-Relay-linux-x64.tar.gz` (опциональный релей для VPS).

## Структура проекта
- `windows/` — десктопное приложение для Windows (.NET 8 WinForms + Tray + HTTP server + UDP discovery + Explorer menu).
- `android/` — Android-приложение (Kotlin + Share Sheet + LAN discovery + AES-256-GCM streaming).
- `relay/` — опциональный легковесный WebSocket-релей (.NET 8) для передачи файлов через интернет.
- `installer/QuickBeam.iss` — скрипт Inno Setup для сборки `QuickBeam-Setup.exe`.
- `.github/workflows/build.yml` — GitHub Actions workflow для автоматической сборки.

## Быстрый старт (использование)
1. Установите `QuickBeam-Setup.exe` на ПК и `QuickBeam-android.apk` на Android.
2. Запустите оба приложения (они должны быть в одной Wi-Fi сети, либо укажите IP/релей).
3. Нажмите **«Сопряжение»** на принимающем устройстве — появится **6-значный PIN**.
4. На отправляющем устройстве выберите найденное устройство, введите PIN — устройства сохранят общий 256-битный ключ.
5. Отправляйте файлы:
   - На ПК: правый клик по файлу в Проводнике → **«Отправить через QuickBeam»** (или через окно/трей).
   - На Android: **«Поделиться»** → **QuickBeam**.

## Сборка локально
### Windows
```powershell
dotnet publish windows/QuickBeam.Windows.csproj -c Release -r win-x64 --self-contained true -o dist/windows
```
### Relay (Linux/Windows)
```powershell
dotnet publish relay/QuickBeam.Relay.csproj -c Release -r linux-x64 --self-contained true -o dist/relay
```
### Android
Откройте папку `android/` в Android Studio или выполните (при наличии JDK 17 и Android SDK):
```powershell
cd android
gradle assembleDebug
```
> В GitHub Actions все три сборки выполняются автоматически без локальной настройки Android SDK и Inno Setup.

## Запуск своего Relay-сервера (опционально, для интернета)
На любом VPS с Linux:
```bash
./QuickBeam.Relay --urls http://0.0.0.0:45680
```
На обоих устройствах укажите адрес `ws://ВАШ_IP:45680/ws` (или `wss://ваш-домен/ws` за nginx/Caddy с HTTPS). Сервер **не видит** содержимое файлов — шифрование выполняется на клиентах ключом из PIN.

## Порты (Windows Firewall)
При установке или первом запуске разрешите:
- UDP `45678` — автообнаружение в локальной сети;
- TCP `45679` — прямая передача файлов.
