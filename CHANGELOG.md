# Changelog

All notable changes to **MOP — Master of PC** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Documentation & CI
- Replaced SignPath code-signing notice with a transparent Windows SmartScreen / unsigned binary verification guide across `README.md`, `README.tr.md`, GitHub Pages, and release notes.
- Added `SECURITY.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, GitHub issue/PR templates, and a GitHub Actions CI workflow (`ci.yml`).

## [1.0.0] - 2026-12-15

### Added
- **F3 Modern UI & Live Telemetry Rail:** Collapsible left navigation rail (`58px` ↔ `216px`), one-click Dark/Light theme toggle, live top telemetry bar (CPU, GPU, VRAM, RAM, C: drive, Uptime, sparklines), and interactive 3-ring storage map (`StorageRingsControl`).
- **One-Click Deep System Scan:** 60fps radar animation scanning 7 system scopes plus a separate Large Files (500 MB+) group.
- **3-Tier Safety Badges:** Green (Safe), Yellow (Optional), and Red (Caution) with item-specific explanations across the entire app.
- **Cleanup:** 107+ BleachBit CleanerML definitions, Windows & developer cache rules (`npm`, `yarn`, `pnpm`, `NuGet`, `pip`, `Gradle`, `Maven`, `Cargo`, `Go`, etc.), browser SQLite cleanup & `VACUUM` with protected cookies allowlist, optional `Winapp2.ini` support, custom exclusions, Recycle Bin default, CLI (`clean`, `repair`, `schedule`), and portable mode.
- **Repair & Health:** One-click SFC, DISM, chkdsk, WMI, Network/Update/Store/winget reset, Icon & Font cache, Print Spooler, CompactOS, NGEN, Power Plans, Free Space Wipe, File Association Reset, Symptom-Based Repair Wizards, RepairBadTweaks (16 harmful tweaks), Crash/BSOD History, and System Restore Points.
- **Disk Analysis:** Fast parallel scanner & read-only NTFS MFT scanner, interactive Space Lens (Bubble Map) & Treemap with right-click menus, Largest Files (CSV), Duplicates (Recycle Bin / NTFS Hardlink), Empty Folders/Files, Broken Shortcuts, Regex/Wildcard search, `.mopscan` save/load, NTFS Compression, Secure Delete, Move Folder via Junction, "Who's Using This?" (Restart Manager), File Health & lossless JPEG EXIF/GPS strip, Similar Media (dHash + optional `czkawka_cli`), and MFT Deleted File Recovery.
- **Programs (BCU-Style) & App Installer:** Filter sidebar, certificate verification, startup cross-check, size bar, normal & silent bulk uninstall, deep leftover cleanup, multi-package-manager support (`winget`, `Scoop`, `Chocolatey`, `pip`, `npm`), and curated `winutil` bulk App Installer.
- **Windows Features:** DISM component manager (WSL, Sandbox, Hyper-V, .NET 3.5, etc.), Known Folders mover, Default Apps, `autounattend.xml` generator, and reversible Edge removal (Danger Zone).
- **Startup, Scheduled Tasks & Context Menu:** Startup manager, Scheduled Tasks manager (with XML backup), third-party Context Menu manager, and `Win+R` / Desktop shortcuts.
- **Privacy & Network:** 90+ reversible tweaks with full backup & 1-to-1 restore, DNS switcher with Windows 11 DNS-over-HTTPS (DoH) & latency test, Ping, Hosts Editor, Telemetry Domain Blocker, and Application Firewall.
- **Hardware & Settings:** System overview, SMART health, Battery report, Win11 compatibility check, Live Hardware Sensors, Live Disk I/O Monitor, User/System `PATH` Editor, EN/TR localization, Minimal/Standard/Advanced profiles + JSON import/export, Support Bundle (`.zip`), and GitHub Releases update checker.
- **Distribution:** Inno Setup 6 Windows Installer (`MOP-1.0.0-win-x64-Setup.exe`), Portable `.rar`/`.zip` archives, `SHA256SUMS.txt`, GitHub Actions release pipeline, WinGet manifests, and GitHub Pages site.

[Unreleased]: https://github.com/umitturkmen/MOP/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/umitturkmen/MOP/releases/tag/v1.0.0
