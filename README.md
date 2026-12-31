# Clipboard Manager

[![.NET 10.0](https://img.shields.io/badge/.NET-10.0--windows-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20(1903+)%20%2F%2011-0078D6?logo=windows&logoColor=white)](https://www.microsoft.com/windows)
[![Architecture](https://img.shields.io/badge/Architecture-WPF%20%7C%20MVVM%20%7C%20Win32-informational)](#architecture--technical-stack)
[![Database](https://img.shields.io/badge/Storage-SQLite%20(WAL%20%2B%20SecureDelete)-003B57?logo=sqlite&logoColor=white)](https://sqlite.org/)
[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
[![Privacy](https://img.shields.io/badge/Telemetry-0%25%20Offline-success.svg)](PRIVACY.md)
[![Pricing](https://img.shields.io/badge/Price-100%25%20Free%20%26%20FOSS-brightgreen.svg)](#)
[![Languages](https://img.shields.io/badge/Languages-English%20%7C%20Italiano-brightgreen)](#localization)

> **Clipboard Manager** is a high-performance, feature-packed Windows desktop application built with modern C# / WPF on .NET 10 and SQLite. It keeps an organized, searchable history of plain text, HTML, RTF, images, and file lists, empowering users to search, transform, compose, annotate, and paste content seamlessly—all while operating **100% offline with zero cloud telemetry**.

*Also available in: [Italiano](README.it.md)*

---

## Table of Contents

- [Overview](#overview)
- [Screenshots](#screenshots)
- [Feature Census](#feature-census)
  - [1. Virtualized History & Search Engine](#1-virtualized-history--search-engine)
  - [2. Rapid Paste, Form-Filling Queue & F1–F12 Direct Keys](#2-rapid-paste-form-filling-queue--f1f12-direct-keys)
  - [3. Integrated Image Annotator & Redaction Editor](#3-integrated-image-annotator--redaction-editor)
  - [4. Instant Text Transformations (18 Types)](#4-instant-text-transformations-18-types)
  - [5. On-Device OCR Engine (Windows WinRT)](#5-on-device-ocr-engine-windows-winrt)
  - [6. Dynamic Snippets with Interactive Prompts](#6-dynamic-snippets-with-interactive-prompts)
  - [7. Automated Capture Rules & Window Routing](#7-automated-capture-rules--window-routing)
  - [8. Security, DPAPI & Data Protection](#8-security-dpapi--data-protection)
  - [9. Retention, Auto-Cleanup & Database Compaction](#9-retention-auto-cleanup--database-compaction)
  - [10. Backup, Portability & Encrypted Archives (.clipbak)](#10-backup-portability--encrypted-archives-clipbak)
  - [11. Multi-Clip Composition & Batch Operations](#11-multi-clip-composition--batch-operations)
  - [12. System Tray & Single-Instance Reliability](#12-system-tray--single-instance-reliability)
- [Architecture & Technical Stack](#architecture--technical-stack)
  - [Project Structure](#project-structure)
  - [Core Technologies & Dependencies](#core-technologies--dependencies)
  - [Concurrency, Channels & Memory Guards](#concurrency-channels--memory-guards)
  - [Forensic & Path Safety](#forensic--path-safety)
- [Keyboard Shortcuts](#keyboard-shortcuts)
- [Getting Started](#getting-started)
  - [Prerequisites](#prerequisites)
  - [Building from Source](#building-from-source)
  - [Standalone Distribution (Self-Contained)](#standalone-distribution-self-contained)
- [Configuration & Storage](#configuration--storage)
- [Privacy & Security Summary](#privacy--security-summary)
- [Contributing & Community](#contributing--community)
- [Localization](#localization)
- [Author & License](#author--license)

---

## Overview

Most clipboard managers compromise either on security, features, or performance: they inject intrusive cloud synchronizations, rely on web-based Electron runtimes, or leave sensitive passwords unencrypted on disk.

**Clipboard Manager** takes a completely different path:
- **100% Free and Open Source (FOSS)**: Distributed under the GNU General Public License v3 (GPL-3.0).
- **100% Offline & Private-by-Design**: Operates strictly on your local PC. No external network requests, no remote telemetry, no third-party tracking, and no required accounts.
- **Enterprise-Grade Protection for Passwords**: Automatic DPAPI encryption for sensitive entries, zeroed memory buffers, sanitized JSON exports, and AES-256-GCM encrypted backup containers.
- **Native Windows Performance**: Powered by .NET 10, WPF, Win32 raw clipboard hooks, and SQLite WAL mode with asynchronous bounded processing pipelines.

---

## Screenshots

### Main History Popup & Text Preview
![Main Popup and Text Preview](docs/screenshots/copy-text.png)

### Image History & Live Preview
![Image History and Live Preview](docs/screenshots/image-preview.png)

### Filters & Group Management
![Filters and Group Management](docs/screenshots/fiter-and-groups.png)

### Paste Special & Instant Text Transformations
![Paste Special and Text Transformations](docs/screenshots/paste-special.png)

### Built-in Image Annotator & Redaction Editor
![Image Annotator and Redaction Editor](docs/screenshots/edit-image.png)

### Clip Properties & DPAPI Protection
![Clip Properties and DPAPI Protection](docs/screenshots/clip-properties.png)

### Application Settings & Customization
![Settings and Customization](docs/screenshots/settings.png)

---

## Feature Census

### 1. Virtualized History & Search Engine
- **Virtualized UI Pagination**: Smooth 60 FPS scrolling through tens of thousands of items using a virtualized ListView loaded in 100-item chunks.
- **Literal Search Engine**: Instant multi-term queries across text, user descriptions, tags, and **OCR text extracted from images**. Wildcards like `%` and `_` are treated as literal characters.
- **Multi-Dimensional Filtering**:
  - Filter by content type: Plain Text, Images, Files (`FileDrop`), Links, HTML, RTF.
  - Filter by flags: Pinned, Favorites, Important, Temporary, Snippets.
  - Filter by origin: Source executable name, user-defined Groups/Folders, capture date range.
- **Content-Aware Deduplication**: Updates the timestamp of identical copies without cluttering your history with duplicates.

### 2. Rapid Paste, Form-Filling Queue & F1–F12 Direct Keys
- **Primary Paste Actions**:
  - `Enter`: Pastes with full formatting (HTML/RTF/Image/Files).
  - `Shift+Enter`: Force pastes as **clean, plain text** (strips formatting, fonts, and inline styles).
- **Sequential Form-Filling Queue ("One Clip at a Time")**:
  - Select multiple clips and enqueue them for rapid multi-field data entry.
  - Switch to your target form and press `Ctrl+Enter` to paste items sequentially into successive inputs without switching windows back and forth.
- **Direct Function Keys (`F1`–`F12`)**: Assign single-tap function keys to frequently used templates or code blocks while the popup is open.
- **Target Window Awareness**: Automatically detects elevated windows (Administrator/UAC) and restores window focus cleanly before sending keystrokes.

### 3. Integrated Image Annotator & Redaction Editor
No need to launch Photoshop or external apps to annotate and share screenshots:
- **Vector Annotation Tools**: Freehand pen, semi-transparent highlighter, rectangles, ellipses, directional arrows, and straight lines.
- **Numbered Step Badges**: Place auto-incrementing circular badges (1, 2, 3...) for clear step-by-step documentation.
- **Privacy Censorship & Redaction**:
  - **Pixelation**: Blur out sensitive regions with customizable mosaic blocks.
  - **Opaque Blackout (Redact)**: Permanently cover confidential information with solid blocks written directly into the exported pixel buffer.
- **Non-Destructive Crop & Undo/Redo**: Full undo/redo stack across all drawing and cropping operations.
- **Instant Output Workflow**:
  - **Paste Immediately**: Copies and injects the annotated image straight into the previous active application.
  - **Save / Copy**: Export to PNG/JPEG or copy to the clipboard.

### 4. Instant Text Transformations (18 Types)
Quickly transform text before pasting via the dedicated Transform window:
- **Case Conversion**: `UPPERCASE`, `lowercase`, `Title Case`.
- **Developer Casing**: `camelCase`, `PascalCase`, `snake_case`, `kebab-case`.
- **Whitespace & Lines**: Trim whitespace per line, remove empty lines, collapse into a single line.
- **Code & Query Formatting**:
  - **JSON**: Pretty-prints and validates JSON.
  - **XML**: Indents and normalizes XML without external entity expansion.
  - **SQL**: Formats SQL keywords and indentation while strictly preserving comments and string literals.
- **Web & Markup**: URL Encode/Decode, HTML Entity Encode/Decode.

### 5. On-Device OCR Engine (Windows WinRT)
- **Zero-Cloud OCR**: Leverages the on-device `Windows.Media.Ocr.OcrEngine` built into Windows 10/11.
- **Background Extraction**: Asynchronous indexing queues analyze images without freezing the UI.
- **Searchable Screenshots**: Recognized text is stored alongside the image, making screenshots instantly discoverable through the main search bar.
- **Language Support**: Uses any installed Windows OCR language pack.

### 6. Dynamic Snippets with Interactive Prompts
- **Dynamic Placeholders**: Store reusable templates containing system tags like `{date}`, `{time}`, and custom interactive prompts like `{client_name}` or `{ticket_id}`.
- **Interactive Prompt on Paste**: When pasted, Clipboard Manager prompts for the values and injects the synthesized text in real time.

### 7. Automated Capture Rules & Window Routing
- **Process Matching**: Define granular capture rules based on the originating process name using wildcards (`*` and `?`).
- **Automated Actions**:
  - Auto-tag clips (e.g. tag clips from `devenv.exe` as `dev`).
  - Auto-assign to project groups.
  - Auto-set expiration time.
  - Automatic exclusion (never record copies from designated sensitive programs).

### 8. Security, DPAPI & Data Protection
- **Windows DPAPI Encryption**: Clips marked as **Password** have their payload encrypted at rest using `ProtectedData.Protect` tied to the current Windows user account.
- **Visual Redaction**: Passwords and sensitive clips are masked in the UI; thumbnails and OCR extraction are strictly omitted.
- **Privacy Flags Propagation**: When pasting sensitive clips, the coordinator sets:
  - `ExcludeClipboardContentFromMonitorProcessing`
  - `CanIncludeInClipboardHistory = 0`
  - `CanUploadToCloudClipboard = 0` (prevents cloud sync by Microsoft SwiftKey / Windows Cloud Clipboard).
- **Sanitized Memory**: Payloads decrypted in memory are cleared via `CryptographicOperations.ZeroMemory()`.

### 9. Retention, Auto-Cleanup & Database Compaction
- **Three-Tier Auto-Pruning**: Configure limits by age (days), maximum number of clips, or disk storage budget.
- **Protected Elements**: Pinned clips, Favorites, Important items, Snippets, and entries flagged as `NeverDelete` are immune to auto-pruning.
- **Live Database Compaction**: One-click SQLite `VACUUM` directly from the tray menu to recover unused space.

### 10. Backup, Portability & Encrypted Archives (.clipbak)
- **Encrypted Archive (`.clipbak`)**: Export sensitive and password clips with **AES-256-GCM** encryption and **PBKDF2** key derivation (minimum 12-character passphrase).
- **Sanitized JSON (`.json`)**: Human-readable export of non-sensitive history, groups, and metadata.
- **Verified SQLite Snapshot (`.db`)**: Live WAL-consistent database backup and non-destructive merge capability.

### 11. Multi-Clip Composition & Batch Operations
- **Composition Dialog**: Select multiple clips, reorder them via drag-and-drop or move buttons, specify custom separators (newlines, tabs, commas, custom strings), and preview the combined payload.
- **Batch Export & Categorization**: Select multiple items with `Shift+Click` or keyboard arrows to export, delete, pin, or assign to groups simultaneously.

### 12. System Tray & Single-Instance Reliability
- **System Tray Management**: Quick access to pause capture (5 min, 15 min, 1 hour, or until manually resumed), run maintenance, inspect storage stats, or open log folders.
- **Single Instance Guard**: Win32 named Mutex protection ensures only one instance runs per user session.
- **Light / Dark Themes**: Fluent-inspired themes matching Windows light and dark system preferences.

---

## Architecture & Technical Stack

```
ClipboardManager/
├── App.xaml / App.xaml.cs          # Startup lifecycle, Tray icon & Global exception handlers
├── Data/
│   └── ClipboardDbContext.cs       # Entity Framework Core 10 SQLite context & migrations
├── Helpers/
│   ├── NativeMethods.cs            # Win32 user32/kernel32/advapi32 P/Invoke interop
│   ├── ImageProcessingHelper.cs    # BitmapSource encoding/decoding & thumbnail utilities
│   ├── ThemeManager.cs             # Fluent Light / Dark theme dispatcher
│   └── Controls.xaml               # Shared UI styles & control templates
├── Models/
│   ├── ClipEntry.cs                # Core clipboard item entity
│   ├── ClipGroup.cs                # User-defined folder / category entity
│   └── AppSettings.cs              # Validated application preferences & capture rules
├── Services/
│   ├── ClipboardMonitorService.cs  # Win32 clipboard format listener & Bounded Channel producer
│   ├── PasteCoordinator.cs         # Serialized gate for all clipboard writes & pastes
│   ├── PasteService.cs             # Window focus resolution & SendInput keyboard injection
│   ├── ContentProtectionService.cs # DPAPI payload encryption & memory zeroization
│   ├── ClipSearchService.cs        # SQL/LINQ query builder with literal wildcard handling
│   ├── TextTransformService.cs     # 18 developer & text manipulation transforms
│   ├── OcrService.cs               # On-device Windows.Media.Ocr recognition wrapper
│   ├── ExportImportService.cs      # JSON, AES-GCM .clipbak & SQLite backup engine
│   └── LogService.cs               # Thread-safe daily rolling logger (30-day retention)
├── ViewModels/                     # MVVM CommunityToolkit ViewModels
└── Views/                          # WPF XAML Windows (Popup, Annotator, Settings, etc.)
```

### Core Technologies & Dependencies
- **Runtime**: [.NET 10.0 (Windows)](https://dotnet.microsoft.com/) (`net10.0-windows10.0.22621.0`)
- **UI Framework**: Windows Presentation Foundation (WPF) with WinForms tray interop
- **MVVM Framework**: [CommunityToolkit.Mvvm 8.4.2](https://github.com/CommunityToolkit/dotnet) (MIT)
- **Data Access**: [Microsoft.EntityFrameworkCore.Sqlite 10.0.12](https://github.com/dotnet/efcore) (MIT)
- **Native SQLite**: [SQLitePCLRaw 3.0.5](https://github.com/ericsink/SQLitePCL.raw) (Apache-2.0) with native SQLite 3.53.4 (Public Domain)
- **OCR Engine**: Windows Runtime (`Windows.Media.Ocr`, built-in Windows 10/11)

### Concurrency, Channels & Memory Guards
- **Bounded Channels**: Incoming clipboard events pass through a `System.Threading.Channels` queue bounded to 16 snapshots with a strict 256 MB memory limit to prevent memory bloat during rapid copying.
- **Paste Serialization**: All clipboard writes and injections route through `PasteCoordinator` protected by a `SemaphoreSlim`, preventing race conditions with third-party software.
- **Decoupled OCR Queue**: OCR analysis runs on a separate worker channel to ensure copying and pasting never stall.

### Forensic & Path Safety
- **SQLite Secure Delete**: Every database connection executes `PRAGMA secure_delete=ON`, forcing SQLite to overwrite deleted content with zeros on physical storage.
- **Atomic File Writes**: Settings, JSON exports, and databases use atomic temporary file swaps to prevent corruption during unexpected shutdowns.

---

## Keyboard Shortcuts

| Shortcut | Context | Action |
| :--- | :--- | :--- |
| `Ctrl+Shift+V` | Global | Open / toggle the clipboard history popup *(configurable)* |
| `Enter` | Main Popup | Paste selected item with original formatting |
| `Shift+Enter` | Main Popup | Paste selected item as **unformatted plain text** |
| `Shift+↑` / `Shift+↓` | Main Popup | Extend selection across multiple items |
| `Shift+Delete` | Main Popup | Permanently remove the selected clip |
| `F1` – `F12` | Main Popup | Paste clip bound to the corresponding function key |
| `Ctrl+Enter` | Global / Popup | Paste next item from the active form-filling queue |
| `Esc` | Any Window | Dismiss popup or cancel pending operation |
| `P`, `H`, `R`, `C`, `A`, `L`, `T`, `B`, `X` | Image Annotator | Select Pen, Highlighter, Rect, Ellipse, Arrow, Line, Text, Blur, Crop |
| `Ctrl+S` / `Ctrl+C` | Image Annotator | Save annotated image to disk / Copy to clipboard |

---

## Getting Started

### Prerequisites
- **Operating System**: Windows 10 (Version 1903 or newer) or Windows 11 (x64 / ARM64).
- **Developer Tools**: [.NET SDK 10.0](https://dotnet.microsoft.com/download/dotnet/10.0) or Visual Studio 2026+.

### Building from Source

```powershell
# Clone the repository
git clone https://github.com/bencyo/ClipboardManager.git
cd ClipboardManager

# Build solution in Release configuration
dotnet build ClipboardManager.sln -c Release --nologo

# Launch the application
dotnet run --project ClipboardManager/ClipboardManager.csproj -c Release
```

### Standalone Distribution (Self-Contained Single Executable)

To generate a fully autonomous, portable Windows x64 executable that runs immediately without requiring the .NET runtime to be installed:

```powershell
dotnet publish ClipboardManager/ClipboardManager.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o publish/win-x64
```

This outputs a single, self-contained `ClipboardManager.exe` inside `publish/win-x64/`.

---

## Configuration & Storage

All user configurations, databases, and logs are isolated within your Windows user profile:

| File / Folder | Purpose |
| :--- | :--- |
| `%LOCALAPPDATA%\ClipboardManager\clipboard.db` | Primary SQLite database (WAL mode) |
| `%LOCALAPPDATA%\ClipboardManager\settings.json` | JSON settings file (atomic write) |
| `%LOCALAPPDATA%\ClipboardManager\logs\clipboard_YYYY-MM-DD.log` | Rolling diagnostic logs (purged after 30 days) |

---

## Privacy & Security Summary

Clipboard Manager was engineered from line 1 with zero tolerance for data leaks:
- 🚫 **No Analytics or Telemetry**: No third-party SDKs, tracking pixels, or diagnostic beacons.
- 🚫 **No Network Access**: The binary contains no HTTP client code; it is completely network-isolated.
- 🔒 **DPAPI Encryption**: Sensitive clips are encrypted using your Windows credential keys.
- 🛡️ **Clipboard Protection Flags**: Injects standard exclusion markers when pasting credentials.
- 📖 Read the complete privacy policy in **[PRIVACY.md](PRIVACY.md)**.
- 🛡️ Read our security disclosure guidelines and threat model in **[SECURITY.md](SECURITY.md)**.

---

## Contributing & Community

Contributions are welcome! Please review our community guidelines before submitting pull requests or issues:
- **[CONTRIBUTING.md](CONTRIBUTING.md)**: Coding conventions, i18n rules, and build instructions.
- **[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)**: Standards of conduct and community pledge.
- **[SECURITY.md](SECURITY.md)**: Confidential vulnerability reporting via GitHub Advisories.

---

## Localization

- 🇬🇧 **English**: Default documentation ([README.md](README.md))
- 🇮🇹 **Italiano**: Documentazione in lingua italiana ([README.it.md](README.it.md))

---

## Author & License

Developed and maintained by **[Bencyo](https://github.com/bencyo)**.

Distributed under the **[GNU General Public License v3 (GPL-3.0)](LICENSE)**.  
*You are free to use, inspect, modify, and distribute this application under the copyleft protections of the GPL v3.*
