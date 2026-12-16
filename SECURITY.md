# Security Policy

## Supported Versions

Only the latest stable release receives security fixes and updates:

| Version | Supported |
| ------- | --------- |
| `1.0.x` | Yes       |
| `< 1.0` | No        |

## Reporting a Vulnerability

MOP requests Administrator privileges on Windows and performs file deletion, registry tweaks, and system maintenance. We take security issues seriously — especially anything involving:

- `PathGuard` bypasses, symlink/junction traversal, or unintended file deletion
- Elevated helper (`--elevated`) command injection or privilege escalation
- Backup/restore corruption or unsafe external tool invocation

**Please do not report security vulnerabilities through public GitHub issues.**

Instead, please report them privately using one of the following methods:

1. **GitHub Security Advisories (Preferred):** Go to the [Security tab](https://github.com/umitturkmen/MOP/security/advisories/new) and open a private vulnerability report.
2. **Direct Contact:** Reach out via the repository owner's GitHub profile ([@umitturkmen](https://github.com/umitturkmen)).

Please include:
- A clear description of the vulnerability and potential impact
- Steps to reproduce or a minimal proof of concept
- Affected MOP version and Windows build

We will acknowledge your report within **72 hours** and work with you on a fix and coordinated disclosure.

## Windows SmartScreen & Antivirus False Positives

Official MOP releases are currently **not signed** with a paid Windows Authenticode code-signing certificate. Because of this, Windows SmartScreen or heuristic antivirus engines may flag the installer or executable as an *"Unknown publisher"* or false positive.

- **Verify integrity:** Compare your download's SHA-256 hash against [`SHA256SUMS.txt`](https://github.com/umitturkmen/MOP/releases/latest/download/SHA256SUMS.txt).
- **Verify builds:** Official release artifacts are built transparently via [`.github/workflows/release.yml`](.github/workflows/release.yml) or can be [built from source](README.md#4-build-from-source).
- **Report a false positive:** If an antivirus vendor flags an official MOP release, please open a regular GitHub issue mentioning the vendor name, detection name, and MOP version so we can submit a false-positive report.
