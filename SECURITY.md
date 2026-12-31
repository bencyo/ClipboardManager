# Security Policy

## Supported Versions

Only the latest release branch of **Clipboard Manager** receives security patches.

| Version | Supported          |
| ------- | ------------------ |
| 1.x     | :white_check_mark: |
| < 1.0   | :x:                |

---

## Reporting a Vulnerability

We take the security and privacy of Clipboard Manager very seriously.

If you believe you have discovered a security vulnerability in Clipboard Manager, **please do not open a public GitHub issue**. Instead, report it privately through GitHub:

1. Navigate to the **[Security Advisories](https://github.com/bencyo/ClipboardManager/security/advisories)** tab of this repository.
2. Click **"Report a vulnerability"** to submit a confidential report.
3. Include as much detail as possible:
   - A description of the vulnerability and its potential impact.
   - Step-by-step reproduction instructions or a minimal Proof of Concept (PoC).
   - The version of Clipboard Manager and Windows OS build used during testing.

We will review your submission promptly, confirm the vulnerability, and coordinate a fix and advisory prior to public disclosure.

---

## Security Architecture & Threat Model

Clipboard Manager is designed from the ground up as a **100% offline, local-only** utility. Understanding our threat model helps evaluate potential security concerns:

### 1. In Scope
- **Data at Rest Protection**: Sensitive entries marked as *Password* are encrypted on disk via Windows DPAPI (`CryptProtectData`) tied to the active Windows user account.
- **Export Sanitization**: Standard JSON exports automatically strip all entries marked as *Password*.
- **Encrypted Backup Containers (`.clipbak`)**: Encrypted using AES-256-GCM with key derivation via PBKDF2 (SHA-256) and authenticated encryption tags.
- **Clipboard Metadata Privacy**: When copying password clips, Clipboard Manager attaches Win32 exclusion formats (`ExcludeClipboardContentFromMonitorProcessing`, `CanIncludeInClipboardHistory`, `CanUploadToCloudClipboard`) to prevent cloud clipboard sync and third-party monitors from capturing secrets.
- **Network Isolation**: Clipboard Manager contains zero HTTP/REST clients, zero cloud SDKs, zero telemetry, and makes zero outbound network requests. Any introduction of network activity constitutes a critical security regression.

### 2. Out of Scope (Operating System Boundaries)
- **Same-User Process Isolation**: Under the Windows security architecture, any process executing in the same user session with the same user privileges has direct access to the user's DPAPI keys and memory. Protection against existing malware already running inside the same user context is out of scope for a user-mode desktop utility.
- **Compromised Operating System / Kernel Drivers**: Keyloggers or kernel drivers running with administrative or SYSTEM privileges.
- **Physical Device Access**: Unattended unlocked workstations.

