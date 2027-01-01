<div align="center">

<img src="docs/images/banner.jpg" alt="QuickBeam Banner" width="100%" />

# QuickBeam — File Transfer

**Fast, lightweight & encrypted file transfer between Windows and Android**
*Send files over Wi-Fi / LAN, VPN, or an optional self-hosted E2EE Relay — right from File Explorer or Android Share Sheet.*

**English** | [Русский](README.ru.md)

[![Download Windows](https://img.shields.io/badge/Download-QuickBeam--Setup.exe-2563EB?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-Setup.exe)
[![Download Android](https://img.shields.io/badge/Download-QuickBeam--android.apk-34D399?style=for-the-badge&logo=android&logoColor=white)](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-android.apk)

[![Build Status](https://github.com/denchuk007/quickbeam/actions/workflows/build.yml/badge.svg)](https://github.com/denchuk007/quickbeam/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
![Windows](https://img.shields.io/badge/Windows-.NET%208%20WinForms-0078D4)
![Android](https://img.shields.io/badge/Android-Kotlin%208.0%2B-34D399)
![Encryption](https://img.shields.io/badge/Encryption-AES--256--GCM-059669)
![Theme](https://img.shields.io/badge/Theme-Light%20%2F%20Dark%20(System)-38BDF8)
![i18n](https://img.shields.io/badge/Language-EN%20%7C%20RU-60A5FA)

</div>

---

## Overview

**QuickBeam** is a lightweight, zero-bloat alternative for sending files directly between **PC ⇄ Android**, **Android ⇄ Android**, and **PC ⇄ PC**. No cloud uploads, no file size limits, and no Electron overhead.

## Download & Install

| Platform | File | Description |
| --- | --- | --- |
| **Windows (Installer)** | [**QuickBeam-Setup.exe**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-Setup.exe) | Installer with Explorer context menu, tray autostart & uninstaller |
| **Windows (Portable)** | [**QuickBeam-win-x64.zip**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-win-x64.zip) | Run without installation |
| **Android (8.0+)** | [**QuickBeam-android.apk**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-android.apk) | Signed release APK with system Share Sheet integration |
| **Relay (Linux x64)** | [**QuickBeam-Relay-linux-x64.tar.gz**](https://github.com/denchuk007/quickbeam/releases/latest/download/QuickBeam-Relay-linux-x64.tar.gz) | Optional self-hosted WebSocket relay for WAN transfers |

> All versions are also available on the [**Releases**](https://github.com/denchuk007/quickbeam/releases) page. Apps automatically check for updates and show an **Update available** button when a newer version is released.

## Screenshots

<div align="center">

| Windows App & Explorer Menu | Android App & Share Sheet |
| :---: | :---: |
| <img src="docs/images/windows-ui.jpg" width="420" alt="QuickBeam Windows UI" /> | <img src="docs/images/android-ui.jpg" width="420" alt="QuickBeam Android UI" /> |

</div>

<sub><i>* Illustrative UI mockups.</i></sub>

## Features

| Feature | Details |
| --- | --- |
| **Windows Explorer Integration** | Right-click any file → **Send file via QuickBeam** (no admin rights required) |
| **Android Share Sheet** | Share one or multiple files from any gallery or file manager → **QuickBeam** |
| **Symmetric Transfers** | Works **PC ⇄ Android**, **Android ⇄ Android**, and **PC ⇄ PC** |
| **LAN Auto-Discovery + Keepalive** | UDP beacons (`45678`) with MulticastLock, subnet broadcasts & TCP keepalive probe |
| **Internet (WAN) Support** | Direct IP:port (great with Tailscale / WireGuard) or optional E2EE **Relay** server |
| **End-to-End Encryption** | 6-digit **PIN pairing** (PBKDF2 + HMAC) and chunked **AES-256-GCM** streaming |
| **Light & Dark Theme** | Automatically follows your system theme (`System / Light / Dark` in Settings) |
| **English & Russian UI** | Automatically follows your system language (`System / English / Русский` in Settings) |
| **In-App Updates** | Checks GitHub Releases and shows a one-click update button |
| **Lightweight & Fast** | Native .NET 8 WinForms (~20–30 MB RAM) and compact Kotlin APK |

## Quick Start

1. Install **QuickBeam-Setup.exe** on Windows and **QuickBeam-android.apk** on Android.
2. Connect both devices to the same **Wi-Fi** network (or configure a Relay URL / VPN IP).
3. Tap **Show PIN** on the receiving device to generate a 6-digit pairing code.
4. Select the discovered device (or tap **Pair by IP**) on the sending device and enter the PIN.
5. Send files right from **File Explorer** or the Android **Share Sheet**.

## How It Works

```mermaid
flowchart LR
    PC["Windows PC\n(.NET 8 + Tray)"] -- "UDP 45678\nDiscovery" --> Phone["Android\n(Kotlin + Service)"]
    PC -- "TCP/HTTP 45679\nAES-256-GCM Direct" --> Phone
    PC -. "WSS (optional)\nE2EE Relay" .-> Relay["QuickBeam Relay\n(Self-hosted VPS)"]
    Relay -. "WSS (E2EE)" .-> Phone
```

| Port | Protocol | Purpose |
| :---: | :---: | :--- |
| `45678` | UDP | Local network device discovery |
| `45679` | TCP | Direct encrypted file transfer & PIN pairing |
| `45680` | TCP | Optional self-hosted Relay server |

## Security

- **Pairing:** One-time 6-digit PIN (3-minute expiration, 5-attempt limit) → `PBKDF2-HMAC-SHA256` (`50,000` iterations) → `HMAC-SHA256` challenge-response → random 256-bit `sharedKey` sealed with `AES-256-GCM`.
- **Transfers:** Streaming 64 KB chunks encrypted with `AES-256-GCM`, unique per-chunk nonce, and AAD (`senderId:chunkIndex`). The optional Relay server never sees plaintext file contents.

## Self-Hosted Relay (Optional)

```bash
tar -xzf QuickBeam-Relay-linux-x64.tar.gz
./QuickBeam.Relay --urls http://0.0.0.0:45680
```

Set `ws://YOUR_IP:45680/ws` (or `wss://your-domain/ws` behind Caddy/nginx) in both apps' Settings.

## Build from Source

- **Windows:** `dotnet publish windows/QuickBeam.Windows.csproj -c Release -r win-x64 --self-contained true -o dist/windows`
- **Relay:** `dotnet publish relay/QuickBeam.Relay.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o dist/relay`
- **Android:** `cd android && gradle assembleRelease` (JDK 17, Android SDK 34)

## Tech Stack

- **Windows:** C# / .NET 8 WinForms, PerMonitorV2 DPI, custom rounded Fluent-inspired UI, Inno Setup 6
- **Android:** Kotlin, Adaptive Vector Icon, Foreground Service, OkHttp WebSocket
- **Relay:** ASP.NET Core .NET 8 WebSocket
- **CI/CD:** GitHub Actions (persistent PKCS12 Android signing + automatic versioned Releases)

## License

Licensed under the [MIT License](LICENSE) © 2027 [denchuk007](https://github.com/denchuk007).
