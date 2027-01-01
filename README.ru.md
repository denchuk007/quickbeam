<div align="center">

<img src="docs/images/banner.jpg" alt="QuickBeam Banner" width="100%" />

# QuickBeam — Передача файлов

**Быстрый, лёгкий и зашифрованный обмен файлами между Windows и Android**
*Пересылка по Wi-Fi / LAN, VPN или через свой E2EE Relay — прямо из Проводника Windows или меню «Поделиться» на Android.*

[English](README.md) | **Русский**

[![Download Windows](https://img.shields.io/badge/Скачать-QuickBeam--Setup.exe-2563EB?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-Setup.exe)
[![Download Android](https://img.shields.io/badge/Скачать-QuickBeam--android.apk-34D399?style=for-the-badge&logo=android&logoColor=white)](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-android.apk)

[![Build Status](https://github.com/denchuk007/quickbeam/actions/workflows/build.yml/badge.svg)](https://github.com/denchuk007/quickbeam/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
![Windows](https://img.shields.io/badge/Windows-.NET%208%20WinForms-0078D4)
![Android](https://img.shields.io/badge/Android-Kotlin%208.0%2B-34D399)
![Encryption](https://img.shields.io/badge/Encryption-AES--256--GCM-059669)
![Theme](https://img.shields.io/badge/Theme-Light%20%2F%20Dark%20(System)-38BDF8)
![i18n](https://img.shields.io/badge/Language-EN%20%7C%20RU-60A5FA)

</div>

---

## О проекте

**QuickBeam** — лёгкое приложение без лишнего веса и облаков для прямой пересылки файлов между **ПК ⇄ Android**, **Android ⇄ Android** и **ПК ⇄ ПК**.

## Скачать и установить

| Платформа | Файл | Описание |
| --- | --- | --- |
| **Windows (установщик)** | [**QuickBeam-Setup.exe**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-Setup.exe) | Установщик с меню Проводника, автозапуском в трей и удалением |
| **Windows (портативная)** | [**QuickBeam-win-x64.zip**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-win-x64.zip) | Запуск без установки |
| **Android (8.0+)** | [**QuickBeam-android.apk**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-android.apk) | Подписанный release APK с меню «Поделиться» |
| **Relay (Linux x64)** | [**QuickBeam-Relay-linux-x64.tar.gz**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-Relay-linux-x64.tar.gz) | Опциональный WebSocket-релей для передачи через интернет |

> Все версии доступны на странице [**Releases**](https://github.com/denchuk007/quickbeam/releases). Приложения сами проверяют обновления и показывают кнопку **«Доступно обновление»** при выходе новой версии.

## Скриншоты

<div align="center">

| Windows и меню Проводника | Android и меню «Поделиться» |
| :---: | :---: |
| <img src="docs/images/windows-ui.jpg" width="420" alt="QuickBeam Windows UI" /> | <img src="docs/images/android-ui.jpg" width="420" alt="QuickBeam Android UI" /> |

</div>

<sub><i>* Представлены иллюстративные макеты интерфейса.</i></sub>

## Возможности

| Функция | Описание |
| --- | --- |
| **Меню Проводника Windows** | Правый клик по файлу → **«Отправить файл через QuickBeam»** (без прав администратора) |
| **Android Share Sheet** | Выберите один или несколько файлов → **«Поделиться» → QuickBeam** |
| **Симметричная передача** | Работает **ПК ⇄ Android**, **Android ⇄ Android** и **ПК ⇄ ПК** |
| **Автопоиск + Keepalive** | UDP-маяки (`45678`) с MulticastLock, broadcast по подсети и TCP-проверкой |
| **Через интернет (WAN)** | Прямой IP:порт (Tailscale / WireGuard) или свой E2EE **Relay-сервер** |
| **End-to-End шифрование** | Сопряжение по 6-значному **PIN** (PBKDF2 + HMAC) и потоковый **AES-256-GCM** |
| **Светлая и тёмная тема** | По умолчанию тема системы (`Системная / Светлая / Тёмная` в настройках) |
| **Язык RU / EN** | По умолчанию язык системы (`Системный / English / Русский` в настройках) |
| **Обновление внутри приложения** | Проверка GitHub Releases и кнопка скачивания новой версии |
| **Минимум ресурсов** | Нативный .NET 8 WinForms (~20–30 МБ ОЗУ) и лёгкий Kotlin APK |

## Быстрый старт

1. Установите **QuickBeam-Setup.exe** на ПК и **QuickBeam-android.apk** на телефон.
2. Подключите оба устройства к одной **Wi-Fi** сети (либо укажите Relay URL / VPN IP).
3. На принимающем устройстве нажмите **«Показать PIN»**.
4. На отправляющем выберите найденное устройство (или **«Сопрячь по IP»**) и введите 6-значный PIN.
5. Отправляйте файлы прямо из **Проводника** или меню **«Поделиться»**.

## Как это работает

```mermaid
flowchart LR
    PC["Windows PC\n(.NET 8 + Tray)"] -- "UDP 45678\nАвтопоиск" --> Phone["Android\n(Kotlin + Service)"]
    PC -- "TCP/HTTP 45679\nAES-256-GCM напрямую" --> Phone
    PC -. "WSS (опционально)\nE2EE Relay" .-> Relay["QuickBeam Relay\n(ваш VPS)"]
    Relay -. "WSS (E2EE)" .-> Phone
```

| Порт | Протокол | Назначение |
| :---: | :---: | :--- |
| `45678` | UDP | Автообнаружение устройств в локальной сети |
| `45679` | TCP | Прямая зашифрованная передача файлов и сопряжение |
| `45680` | TCP | Опциональный Relay-сервер (только на VPS) |

## Безопасность

- **Сопряжение:** одноразовый 6-значный PIN (3 мин, 5 попыток) → `PBKDF2-HMAC-SHA256` (`50 000` итераций) → `HMAC-SHA256` challenge-response → случайный 256-битный ключ в `AES-256-GCM`.
- **Передача:** чанки по 64 КБ, `AES-256-GCM`, уникальный nonce на чанк и AAD (`senderId:chunkIndex`). Relay-сервер пересылает только зашифрованные данные.

## Свой Relay-сервер (опционально)

```bash
tar -xzf QuickBeam-Relay-linux-x64.tar.gz
./QuickBeam.Relay --urls http://0.0.0.0:45680
```

Укажите `ws://ВАШ_IP:45680/ws` (или `wss://ваш-домен/ws` за Caddy/nginx) в настройках обоих приложений.

## Сборка из исходников

- **Windows:** `dotnet publish windows/QuickBeam.Windows.csproj -c Release -r win-x64 --self-contained true -o dist/windows`
- **Relay:** `dotnet publish relay/QuickBeam.Relay.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o dist/relay`
- **Android:** `cd android && gradle assembleRelease` (JDK 17, Android SDK 34)

## Лицензия

Проект распространяется под лицензией [MIT](LICENSE) © 2027 [denchuk007](https://github.com/denchuk007).
