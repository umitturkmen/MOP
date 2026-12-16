# Contributing to MOP — Master of PC

Thank you for your interest in contributing to **MOP**! Bug reports, feature ideas, translations, cleaner definitions, and pull requests are all welcome.

## Prerequisites

- **Windows 10 or Windows 11 (x64)**
- **[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)**
- Git

## Building & Testing Locally

```powershell
git clone https://github.com/umitturkmen/MOP.git
cd MOP
dotnet build Mop.slnx
dotnet test --solution Mop.slnx
```

To launch the desktop app directly from source:

```powershell
dotnet run --project src/Mop.App/Mop.App.csproj
```

## Project Structure

```text
Mop.slnx
├── src/Mop.Core              # Platform-independent core (no Windows-specific APIs; CA1416 is an error)
├── src/Mop.Platform.Windows  # Windows implementation (Registry, P/Invoke, DISM, MFT, Restart Manager, winget)
├── src/Mop.App               # Avalonia 12 desktop UI (MVVM, CommunityToolkit.Mvvm)
└── tests/Mop.Tests           # Automated xUnit v3 tests
```

## Guidelines

1. **Keep `Mop.Core` platform-independent:** Never reference Windows-only APIs in `src/Mop.Core` (`CA1416` is enforced as a build error).
2. **Safety first:**
   - All file deletions must go through `PathGuard` and default to the Recycle Bin unless the user explicitly chooses permanent deletion.
   - Never traverse junctions or symlinks during recursive operations.
   - Every registry/system tweak must back up original state before applying and support exact 1-to-1 revert.
   - Elevated sub-commands (`--elevated`) must only accept catalog IDs/keys, never arbitrary shell commands or raw paths.
3. **Localization:** Both `src/Mop.Core/Localization/Strings/en.json` and `tr.json` must have the exact same key set (verified by unit tests).
4. **Tests:** Add or update unit tests in `tests/Mop.Tests` for any new logic or bug fix. Never modify the user's real system state in tests — use isolated temporary directories or dedicated test keys cleaned up after the run.
5. **License compatibility:** MOP is licensed under **GPL-3.0**. Do not copy code from proprietary, non-commercial, or incompatible-license projects.

## Submitting a Pull Request

1. Fork the repository and create a descriptive branch from `main`.
2. Keep pull requests focused on a single feature or bug fix.
3. Ensure `dotnet build Mop.slnx` and `dotnet test --solution Mop.slnx` pass with zero errors.
4. Open a Pull Request describing **what** changed, **why**, and how you tested it.
