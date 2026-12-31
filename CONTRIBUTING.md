# Contributing to Clipboard Manager

Thank you for your interest in contributing to **Clipboard Manager**!  
We welcome contributions from the community to help improve functionality, fix bugs, and refine user experience.

Clipboard Manager is an open-source project licensed under the [GNU General Public License v3.0 (GPLv3)](./LICENSE). By contributing, you agree that your contributions will be licensed under the same license.

---

## Table of Contents

- [Core Principles](#core-principles)
- [How Can I Contribute?](#how-can-i-contribute)
- [Development Environment Setup](#development-environment-setup)
- [Project Architecture & Conventions](#project-architecture--conventions)
- [Internationalization (i18n) Rules](#internationalization-i18n-rules)
- [Git Workflow & Commit Guidelines](#git-workflow--commit-guidelines)
- [Submitting a Pull Request](#submitting-a-pull-request)
- [Reporting Issues](#reporting-issues)

---

## Core Principles

Any contribution must strictly adhere to the project's foundational pillars:

1. **100% Offline & Zero Telemetry**:
   - Clipboard Manager makes **zero network calls**, uses no cloud APIs, and contains no tracking or analytics SDKs.
   - Any pull request introducing network dependencies, HTTP requests, or external telemetry will be rejected.
2. **Privacy by Default**:
   - Sensitive items (passwords) must remain protected via Windows DPAPI and excluded from unencrypted exports and cloud clipboard monitors.
3. **Bilingual Parity**:
   - The application is natively bilingual: English (default) and Italian. Any UI addition or alteration must provide matching strings in both languages.
4. **Performance & Lightweight Footprint**:
   - As a persistent tray utility, memory usage and startup time must remain lean. Avoid heavy external dependencies.

---

## How Can I Contribute?

- **Report Bugs**: Submit detailed bug reports via [GitHub Issues](https://github.com/bencyo/ClipboardManager/issues).
- **Suggest Features**: Propose enhancements or new features using our feature request template.
- **Code Improvements**: Fix open issues, optimize database queries, or enhance UI/UX.
- **Translations**: Help keep Italian and English translations polished and accurate.
- **Documentation**: Improve guides, READMEs, or architectural documentation.

---

## Development Environment Setup

### Prerequisites

- **Operating System**: Windows 10 (version 1809+ / build 17763+) or Windows 11.
- **.NET SDK**: [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (or latest servicing release).
- **IDE**:
  - [Visual Studio 2022 / latest](https://visualstudio.microsoft.com/) (with *.NET Desktop Development* workload), OR
  - [Visual Studio Code](https://code.visualstudio.com/) with C# Dev Kit extension, OR
  - JetBrains Rider.

### Building and Running Locally

1. **Clone the repository**:
   ```powershell
   git clone https://github.com/bencyo/ClipboardManager.git
   cd ClipboardManager
   ```

2. **Restore and build the solution**:
   ```powershell
   dotnet build ClipboardManager.sln -c Debug
   ```

3. **Run the application**:
   ```powershell
   dotnet run --project ClipboardManager/ClipboardManager.csproj
   ```

4. **Verify Release build**:
   ```powershell
   dotnet build ClipboardManager/ClipboardManager.csproj -c Release
   ```

---

## Project Architecture & Conventions

- **Platform**: WPF (.NET 10, C# 13, Windows 10.0.22621.0 SDK target).
- **Database**: SQLite via `Microsoft.Data.Sqlite` / EF Core, stored locally in `%LOCALAPPDATA%\ClipboardManager\clipboard.db`.
- **System Integration**:
  - Win32 API clipboard monitoring (`AddClipboardFormatListener`, `WM_CLIPBOARDUPDATE`).
  - Low-level keyboard hooks for global hotkeys (`RegisterHotKey` / `SetWindowsHookEx`).
  - Windows DPAPI (`System.Security.Cryptography.ProtectedData`) for password encryption.
- **Code Style**:
  - Follow standard [.NET C# Coding Conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions).
  - Use file-scoped namespaces (`namespace ClipboardManager.Services;`).
  - Prefer modern C# pattern matching, collection expressions (`[...]`), and record types where appropriate.
  - All warnings must be resolved (`<TreatWarningsAsErrors>` or zero warnings on Release).

---

## Internationalization (i18n) Rules

Clipboard Manager uses strongly-typed `.resx` resource files located in `ClipboardManager/Resources/`:

- `Strings.resx`: English (Default / Fallback)
- `Strings.it.resx`: Italian

When adding or modifying user-facing text:
1. **Never hardcode string literals** in `.xaml` or `.cs` files.
2. Add the English string to `Strings.resx`.
3. Add the corresponding Italian translation to `Strings.it.resx` with the **exact same key**.
4. If format tokens are used (e.g. `{0}`, `{1}`), ensure the exact same placeholders exist in both languages.
5. In XAML, bind via `{x:Static res:Strings.YourKeyName}`.
6. In C#, reference via `Strings.YourKeyName`.

---

## Git Workflow & Commit Guidelines

1. **Create a topic branch**:
   ```powershell
   git checkout -b feature/my-cool-feature
   # or
   git checkout -b fix/issue-description
   ```
2. **Keep commits focused and semantic**:
   Use clear, imperative commit messages:
   - `feat: add filter by application source`
   - `fix: resolve crash on null clipboard format`
   - `i18n: add Italian localization for hotkey settings`
   - `docs: update build instructions in README`
3. **Ensure a clean working tree**:
   Do not commit build artifacts (`bin/`, `obj/`, `publish/`), database files (`*.db`), or temporary test scripts.

---

## Submitting a Pull Request

1. Push your branch to your GitHub fork:
   ```powershell
   git push origin feature/my-cool-feature
   ```
2. Open a Pull Request against the `main` branch of `https://github.com/bencyo/ClipboardManager`.
3. Fill out the provided **Pull Request Template**.
4. Confirm:
   - [ ] The solution builds cleanly in Release mode (`dotnet build -c Release`).
   - [ ] No new network, cloud, or tracking dependencies were introduced.
   - [ ] All new UI strings have 1:1 parity in both `Strings.resx` and `Strings.it.resx`.
   - [ ] No sensitive credentials, personal paths, or test databases are committed.

We will review your PR, provide constructive feedback, and merge once all checks pass!

---

## Reporting Issues

- For **bugs** and **feature requests**, please open a ticket on [GitHub Issues](https://github.com/bencyo/ClipboardManager/issues) using the provided issue templates.
- For **security vulnerabilities**, please refer to our [Security Policy (SECURITY.md)](./SECURITY.md) to report confidentially via GitHub Security Advisories.

