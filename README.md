<p align="center">
  <img src="src/Mop.App/Assets/mop-logo.png" alt="MOP — Master of PC" width="112" height="112" />
</p>

<h1 align="center">MOP — Master of PC</h1>

<p align="center">
  <strong>Open-source, fast, and clean Windows PC cleaner, repair, disk analyzer, and maintenance suite.</strong>
</p>

<p align="center">
  <strong>English</strong> | <a href="README.tr.md">Türkçe</a>
</p>

<p align="center">
  <a href="https://github.com/umitturkmen/MOP/releases/latest">
    <img src="https://img.shields.io/badge/release-v1.0.0%20(Stable)-FF5C28?style=flat-square" alt="Release v1.0.0 Stable" />
  </a>
  <a href="https://github.com/umitturkmen/MOP/actions/workflows/ci.yml">
    <img src="https://github.com/umitturkmen/MOP/actions/workflows/ci.yml/badge.svg" alt="CI Build & Test" />
  </a>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/license-GPL--3.0-blue?style=flat-square" alt="GPL-3.0 License" />
  </a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011%20(x64)-0078D6?style=flat-square" alt="Windows 10/11 x64" />
  <img src="https://img.shields.io/badge/.NET-10%20%2B%20Avalonia%2012-512BD4?style=flat-square" alt=".NET 10 + Avalonia 12" />
</p>

---

## Why MOP? (One Tool Instead of Fifteen)

Maintaining a Windows PC normally forces you to juggle a dozen separate utilities: one for cache cleaning, another for treemap disk analysis, a third for deep uninstallation, a fourth for privacy tweaks, a fifth for package updates, a sixth for SMART & hardware sensors, and PowerShell scripts for Windows repair.

**MOP (Master of PC)** exists to **unite the best capabilities of all these trusted open-source Windows utilities into a single, cohesive, native desktop application** — built from the ground up with **.NET 10** and **Avalonia UI**, with zero telemetry and a consistent modern interface.

Every cleaning, tweak, and repair action is designed around **transparency and reversibility**:
- **3-Tier Safety Badges** (**Safe** / **Optional** / **Caution**) with item-specific explanations across the entire app.
- **Recycle Bin by default** — permanent deletion always requires explicit confirmation.
- **Backup before every tweak** — every privacy, hosts, PATH, and registry change can be reverted cleanly.
- **Self-contained release** — no .NET runtime installation required.

---

## Download & Installation

All official binaries are published on the [**GitHub Releases**](https://github.com/umitturkmen/MOP/releases/latest) page.

| Package | Type | Direct Download | VirusTotal | Best For |
| --- | --- | --- | :---: | --- |
| **Windows Setup** | Self-extracting Installer (`.exe`) | [**MOP-1.0.0-win-x64-Setup.exe**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Setup.exe) | [**0/68**](https://www.virustotal.com/gui/file/fb0e92be24891906ef918de2f89e33d06793d89376161469760dec6257063124/detection) | Recommended for most users (installs to `Program Files\MOP`, creates Desktop & Start Menu shortcuts) |
| **Portable (RAR)** | Portable Archive (`.rar`) | [**MOP-1.0.0-win-x64-Portable.rar**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.rar) | [**1/46**](https://www.virustotal.com/gui/file/d03b0ca8d48340117dfdb2f319b5155129b620850cda3fafe2160bd0f2de160e/detection) | USB drives & zero-install usage (includes `portable` marker) |
| **Portable (ZIP)** | Portable Archive (`.zip`) | [**MOP-1.0.0-win-x64-Portable.zip**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.zip) | [**2/60**](https://www.virustotal.com/gui/file/c447b97cc2f0aaea78baa37982b9b54e680b4a538c9fe26f50c173dbf649ec45/detection) | Portable usage without WinRAR |
| **Checksums** | SHA-256 Hashes (`.txt`) | [**SHA256SUMS.txt**](https://github.com/umitturkmen/MOP/releases/latest/download/SHA256SUMS.txt) | — | Verifying archive integrity |

> **System Requirements:** Windows 10 or Windows 11 (64-bit / `win-x64`). MOP requests Administrator privileges on launch so repair, MFT disk scanning, leftover cleanup, and Windows component management work seamlessly without repeated UAC prompts.

> [!NOTE]
> **Windows SmartScreen / Antivirus Warning (False Positive):** MOP is currently **not digitally code-signed** with a commercial certificate (EV/OV code-signing certificates are expensive for independent open-source projects). Because of this, Windows SmartScreen (*"Windows protected your PC"*) or some antivirus engines may flag the installer or executable as an "unknown publisher" or false positive. **MOP is 100% open-source, clean, and telemetry-free.** You can verify every release via `SHA256SUMS.txt`, inspect the public [GitHub Actions](.github/workflows/release.yml) build, or build directly from source. To run past SmartScreen, click **More info → Run anyway**. See [SmartScreen, Antivirus & Verification](#smartscreen-antivirus--verification) for details.

### 1. Windows Setup (Recommended)

1. Download [**MOP-1.0.0-win-x64-Setup.exe**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Setup.exe).
2. Double-click the installer and click **Install**.
3. MOP extracts into `C:\Program Files\MOP`, creates **Desktop** and **Start Menu** shortcuts, and launches automatically.

### 2. Portable Edition (`.rar` or `.zip`)

1. Download [**MOP-1.0.0-win-x64-Portable.rar**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.rar) (or [**Portable.zip**](https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.zip)).
2. Extract the archive to any folder or USB drive.
3. Run `MOP.exe`.

> **Portable Mode:** The portable package includes an empty file named `portable` next to `MOP.exe`. When this file is present, MOP stores all settings (`settings.json`) and logs (`logs\`) inside a local `Data\` folder instead of `%LocalAppData%\MOP`.

### 3. Install via Terminal (PowerShell)

**Download and run the Setup installer:**

```powershell
$url = "https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Setup.exe"
$out = "$env:TEMP\MOP-1.0.0-win-x64-Setup.exe"
Invoke-WebRequest -Uri $url -OutFile $out
Start-Process $out
```

**Download and extract the Portable edition (ZIP) into `.\MOP`:**

```powershell
$url = "https://github.com/umitturkmen/MOP/releases/latest/download/MOP-1.0.0-win-x64-Portable.zip"
$zip = "$env:TEMP\MOP-1.0.0-win-x64-Portable.zip"
Invoke-WebRequest -Uri $url -OutFile $zip
Expand-Archive -Path $zip -DestinationPath ".\MOP" -Force
Start-Process ".\MOP\MOP-1.0.0-Portable\MOP.exe"
```

**Verify file integrity (SHA-256):**

```powershell
Get-FileHash .\MOP-1.0.0-win-x64-Setup.exe -Algorithm SHA256
# Compare with https://github.com/umitturkmen/MOP/releases/latest/download/SHA256SUMS.txt
```

### 4. Build from Source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows:

```powershell
git clone https://github.com/umitturkmen/MOP.git
cd MOP
dotnet build Mop.slnx
dotnet test --solution Mop.slnx
```

To run the app directly from source:

```powershell
dotnet run --project src/Mop.App/Mop.App.csproj
```

To publish a self-contained `win-x64` Release build:

```powershell
dotnet publish src/Mop.App/Mop.App.csproj -c Release -r win-x64 --self-contained true -p:PublishAot=false -p:PublishTrimmed=false -o dist/publish-win-x64
```

---

## Features

### Modern Interface & Live Telemetry
- **Collapsible Navigation Rail** (`58px` icon rail ↔ `216px` expanded sidebar) with one-click **Dark / Light** theme switching.
- **Top Live Telemetry Bar** displaying real-time **CPU % + temperature + sparkline**, **GPU % + temperature + VRAM + sparkline**, **RAM % + GB + sparkline**, **C: drive usage**, **System Uptime**, and a **Quick Scan** trigger.
- **3-Ring Interactive Storage Map** (`StorageRingsControl`) on the Home and Scan Results pages — hover or click individual segments to inspect storage categories.

### Deep System Scan & Safety Badges
- **One-click Deep System Scan** with a smooth 60fps radar animation that inspects **7 system scopes** in one pass:
  1. Cleanup & Application Caches
  2. Repair, Harmful Registry Tweaks & Crash History
  3. Disk Usage & Broken Shortcuts
  4. Large Files (500 MB+ across all fixed drives, kept in a separate group and unchecked by default)
  5. Installed Programs, Bloatware & Leftovers
  6. Startup Items & Scheduled Tasks
  7. Privacy Tweaks, Risky Windows Features & Hardware/SMART Summary
- **3-Tier Safety Badges** throughout the entire application:
  - **Green (Safe):** Safe to select with no functional downside.
  - **Yellow (Optional):** User preference — review before applying.
  - **Red (Caution):** High-impact or potentially disruptive — hover or click any badge to read the **item-specific reason**.

### Cleanup
- **107+ BleachBit CleanerML definitions** plus MOP's own Windows and developer cache rules (`npm`, `yarn`, `pnpm`, `NuGet`, `pip`, `Gradle`, `Maven`, `Cargo`, `Go`, etc.).
- **Browser database cleanup**: History (bookmarks preserved), Cookies (with a protected-sites allowlist), Autofill, Search Engines, Favicons, and **SQLite VACUUM**.
- **Winapp2.ini support**: optional download from Settings; automatically filters to only installed applications.
- **Custom exclusions**, Recycle Bin & Clipboard cleanup, JSON/INI cleaning, and scheduled automatic cleaning.

### Repair & Health
- Built-in one-click repairs for **SFC**, **DISM**, **chkdsk**, **WMI**, **Network Stack Reset**, **Windows Update & Microsoft Store Reset**, **winget repair**, **Icon & Font Cache**, **Print Spooler**, **Disk Cleanup**, **Hibernation**, **Reserved Storage**, **CompactOS**, **.NET NGEN**, **Windows Defender Scan**, **Power Plans** (Balanced / High / Ultimate), **Free Space Wipe** (`cipher /w`), and **File Association Reset**.
- **Symptom-Based Repair Wizards**: pick what's broken (Internet, Audio, Printer, Windows Update, Store, Icons, Apps won't open) and run guided fixes.
- **RepairBadTweaks**: detects and restores 16 known harmful registry tweaks.
- **Crash & BSOD History** viewer and **System Restore Point** creation.

### Disk Analysis
- **Fast Parallel Scanner** + **NTFS MFT Direct Scanner** (read-only) for rapid drive indexing.
- **Interactive Bubble Map (Space Lens)** and **Treemap** — every folder and file supports a **right-click context menu** (*Open Folder*, *Show in Explorer*, *Copy Path*, *Who's Using This?*, *Move to Another Drive*, *Delete*).
- **Largest Files** (with CSV export), **File Types**, **Duplicate Files** (Recycle Bin or NTFS Hardlink deduplication), **Empty Folders/Files**, **Broken Shortcuts**, and **Regex / Wildcard / Size Search**.
- **Save & Load Scans** (`.mopscan`), **NTFS Compression**, **Secure Delete**, **Move Folder to Another Drive** (reversible NTFS junction), and **"Who's Using This?"** via Windows Restart Manager.
- **File Health**: corrupted files, mismatched extensions, problematic filenames, and **lossless JPEG EXIF/GPS metadata removal**.
- **Similar Media**: built-in dHash similar image finder, duplicate audio finder, and optional `czkawka_cli` similar video finder.
- **Deleted File Recovery**: read-only NTFS MFT scan with safe recovery strictly to a different drive.

### Programs (BCU-Style) & App Installer
- **Bulk Crap Uninstaller (BCU)-inspired interface**:
  - Left search & filter sidebar (match mode, target property, invert results, hide Microsoft, show unregistered apps, system components, protected items, updates, Store apps, Steam games, package managers, bloatware).
  - Grouping, digital certificate verification, startup cross-check, bottom treemap size bar, properties panel, and right-click context menu.
  - **Normal & Silent Bulk Uninstall** followed by **Deep Leftover Scanning & Cleanup** (`Program Files`, `AppData\Local / LocalLow / Roaming`, `HKCU / HKLM` registry keys, orphan startup entries, services, scheduled tasks, and broken shortcuts).
- **Multi-Package Manager Support**: list, update, and remove packages from **winget**, **Scoop**, **Chocolatey**, **pip**, and **npm** globals.
- **App Installer**: bulk silent installation from the curated `winutil` catalog via `winget`.

### Windows Features
- Enable/disable **WSL**, **Windows Sandbox**, **Hyper-V**, **.NET 3.5**, and 14+ optional Windows components via DISM.
- **Known Folders Mover** (move Desktop, Documents, Downloads, Pictures, Videos, Music to another drive) and **Default Apps** shortcuts.
- **Clean Install `autounattend.xml` Generator**.
- **Danger Zone**: Microsoft Edge removal (Win11Debloat method with explicit risk checklist and confirmation; reversible via `winget`).

### Startup, Scheduled Tasks & Context Menu
- **Startup Programs Manager** (uses the official Windows Task Manager approval mechanism).
- **Scheduled Tasks Manager** (enable, disable, run, or delete with automatic XML backup first).
- **Context Menu Manager** (disable third-party shell extensions without deleting them), plus `Win+R` command shortcuts and Desktop context menu tools.

### Privacy & Tweaks
- **90+ reversible tweaks** combining Win11Debloat and MOP's own tweaks (Windows telemetry, ads, Copilot/Recall, Office & NVIDIA telemetry, Edge debloat, HAGS, MPO, UAC always-notify, and 9 service profiles).
- One-click **Select Recommended**, full registry backup before applying, and exact **1-to-1 restore**.

### Network
- **DNS Switcher** (Cloudflare, Google, Quad9, AdGuard, OpenDNS) with **Windows 11 DNS-over-HTTPS (DoH)** template support and live latency benchmarking.
- **Ping**, **Hosts File Editor** (with backup), **Telemetry Domain Blocker**, and **Application Firewall** rules.

### Hardware & System
- **System Overview**, **Disk SMART Health** (CrystalDiskInfo-style attributes), **Battery Report**, **Windows 11 Compatibility Check**, and **System Report Export**.
- **Live Hardware Sensors** (temperatures, fans, voltages) and **Live Disk I/O Monitor**.
- **User & System `PATH` Editor** (highlights missing and duplicate entries, with backup before saving).

### Settings, Profiles & CLI
- **Languages**: English & Turkish (`EN` / `TR`), **Themes**: Dark / Light / System.
- **Configuration Profiles**: Minimal / Standard / Advanced presets + JSON Import/Export.
- **Support Bundle (`.zip`)**: bundles logs, `settings.json`, and system report with user paths masked.
- **Command-Line Interface**:
  ```powershell
  MOP.exe clean --dry-run      # Preview cleanup without deleting anything
  MOP.exe clean                # Run configured cleanup
  MOP.exe repair <id>          # Run a specific repair action
  MOP.exe schedule             # Trigger scheduled cleanup
  MOP.exe --page disk          # Launch directly on a specific page
  ```

---

## Screenshots

| Home (Dark) | Cleanup |
| :---: | :---: |
| ![Home](docs/screenshots/ana-sayfa-koyu.jpg) | ![Cleanup](docs/screenshots/temizlik.jpg) |

| Disk Analysis | Programs |
| :---: | :---: |
| ![Disk Analysis](docs/screenshots/disk-analizi.jpg) | ![Programs](docs/screenshots/programlar.jpg) |

| Repair | Hardware |
| :---: | :---: |
| ![Repair](docs/screenshots/onarim.jpg) | ![Hardware](docs/screenshots/donanim.jpg) |

---

## Architecture & Security

```text
Mop.slnx
├── src/Mop.Core              # Platform-independent core (CleanerML, Disk Analysis, Tweaks, Localization)
├── src/Mop.Platform.Windows  # Windows implementation (Registry, P/Invoke, DISM, MFT, Restart Manager, winget)
├── src/Mop.App               # Avalonia 12 desktop UI (MVVM, F3 Telemetry Rail, Storage Rings)
└── tests/Mop.Tests           # 284+ automated xUnit v3 tests
```

- **PathGuard**: Every deletion passes through `PathGuard` before touching disk; junctions/symlinks are never traversed during recursive deletes, and user exclusions are always respected.
- **Safe Elevation Protocol**: Elevated sub-commands (`--elevated <cmd> <request.json>`) accept only catalog IDs/keys and re-validate every action internally rather than executing arbitrary commands.
- **Zero Telemetry**: MOP makes no background network calls and collects zero analytics. Network requests happen only when you explicitly download Winapp2, install/update apps via package managers, or test DNS latency.

---

## SmartScreen, Antivirus & Verification

Official MOP release binaries are currently **unsigned** (not signed with a paid Windows Authenticode code-signing certificate). Because MOP is a new, independent open-source system utility that requests Administrator privileges and performs registry/system maintenance, Windows SmartScreen (*"Windows protected your PC"*) or heuristic antivirus scanners may display a warning.

- **Not a virus (False Positive):** MOP contains zero malware, adware, or telemetry. Every line of code is publicly auditable in this repository under the **GPL-3.0** license.
- **Why the warning appears:** Windows Defender SmartScreen builds reputation based on either an expensive commercial code-signing certificate or a high volume of downloads over time. Until MOP gains broader community adoption or obtains an open-source signing certificate, Windows marks unsigned executables from new publishers as "Unknown publisher".
- **How to run past SmartScreen:** If Windows shows *"Windows protected your PC"*, click **More info** and then **Run anyway**.
- **How to verify the binaries:**
  - Inspect the public **VirusTotal** reports: [Setup `.exe` (0/68)](https://www.virustotal.com/gui/file/fb0e92be24891906ef918de2f89e33d06793d89376161469760dec6257063124/detection) · [Portable `.rar` (1/46 — generic ML archive false positive)](https://www.virustotal.com/gui/file/d03b0ca8d48340117dfdb2f319b5155129b620850cda3fafe2160bd0f2de160e/detection) · [Portable `.zip` (2/60 — generic ML/MSIL false positives)](https://www.virustotal.com/gui/file/c447b97cc2f0aaea78baa37982b9b54e680b4a538c9fe26f50c173dbf649ec45/detection).
  - Compare your downloaded file's SHA-256 hash against [`SHA256SUMS.txt`](https://github.com/umitturkmen/MOP/releases/latest/download/SHA256SUMS.txt).
  - Review the transparent build workflow in [`.github/workflows/release.yml`](.github/workflows/release.yml).
  - Or [build MOP yourself from source](#4-build-from-source) using the .NET 10 SDK.
- **Privacy Policy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

---

## License & Credits

MOP is licensed under the **GNU General Public License v3.0** ([LICENSE](LICENSE)).

MOP was built to unify the best ideas from the Windows open-source ecosystem into one place. Huge thanks and full credit go to the authors and maintainers of these remarkable projects:

| Project | License | What MOP Learned / Adopted |
| --- | --- | --- |
| [**BleachBit**](https://github.com/bleachbit/bleachbit) | GPL-3.0 | 107+ CleanerML cleaning definitions, Winapp2 reader concept, secure delete & free-space wipe |
| [**WinDirStat**](https://github.com/windirstat/windirstat) | GPL-3.0 | Treemap visualization, NTFS MFT fast scanning, duplicate detection & deleted file recovery concepts |
| [**Bulk Crap Uninstaller (BCU)**](https://github.com/Klocman/Bulk-Crap-Uninstaller) | Apache-2.0 | Uninstaller UX, filter sidebar, certificate checks, silent bulk uninstall & deep leftover cleanup workflow |
| [**ChrisTitusTech / winutil**](https://github.com/ChrisTitusTech/winutil) | MIT | Curated winget app catalog, preset profiles (Minimal/Standard/Advanced) & system tweak ideas |
| [**Raphire / Win11Debloat**](https://github.com/Raphire/Win11Debloat) | MIT | Up-to-date Windows 10/11 privacy & debloat registry tweaks (Copilot/Recall, ads, telemetry, Edge removal) |
| [**Devolutions / UniGetUI**](https://github.com/Devolutions/UniGetUI) | MIT | Multi-package-manager architecture (`winget`, `Scoop`, `Chocolatey`, `pip`, `npm`) & Avalonia + elevated helper pattern |
| [**qarmin / czkawka**](https://github.com/qarmin/czkawka) | MIT | Duplicate files, similar images/audio/video, empty folders, corrupted files & mismatched extension checks |
| [**hellzerg / optimizer**](https://github.com/hellzerg/optimizer) | GPL-3.0 | DNS switcher, hosts editor, startup management, file-lock detection & clean Windows tweaking |
| [**itsfatduck / optimizerDuck**](https://github.com/itsfatduck/optimizerDuck) | GPL-3.0 | 3-tier safety/risk labeling (Safe / Optional / Caution) & backup-before-apply design |
| [**farag2 / Sophia Script**](https://github.com/farag2/Sophia-Script-for-Windows) & [**SophiApp**](https://github.com/Sophia-Community/SophiApp) | MIT | Strictly reversible Windows tweaks & scheduled maintenance tasks |
| [**LibreHardwareMonitor**](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | MPL-2.0 | Live hardware sensors (CPU/GPU temperatures, fans, voltages) & SMART data reading |
| [**CrystalDiskInfo**](https://github.com/hiyohiyo/CrystalDiskInfo) | MIT | Disk SMART health scoring & attribute interpretation |
| [**bmrf / Tron**](https://github.com/bmrf/tron) | MIT | Battle-tested Windows repair sequence (WMI, DISM, SFC, chkdsk, network & Windows Update reset) |
| [**builtbybel / Bloatynosy**](https://github.com/builtbybel/Bloatynosy) | MIT | Data-driven tweak schema (check, apply, revert, OS filter) |
| [**MoscaDotTo / Winapp2**](https://github.com/MoscaDotTo/Winapp2) | CC BY-SA 4.0 | Optional community-maintained extended cleaning rules (downloaded on demand from Settings) |
| [**zoicware / RepairBadTweaks**](https://github.com/zoicware/RepairBadTweaks) | MIT | Detection and restoration of 16 harmful registry tweaks commonly broken by third-party "optimizers" |
| [**privacy.sexy**](https://github.com/undergroundwires/privacy.sexy) | AGPL-3.0 | Conceptual reference for reversible privacy hardening (no code copied) |
| [**Winhance**](https://github.com/memstechtips/Winhance) & [**WindowsCleaner**](https://github.com/darkmatter2048/WindowsCleaner) | Proprietary / NC | Conceptual UX inspiration only — zero code used |
