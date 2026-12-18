<p align="center">
  <img src="assets/savepop-icon.png" width="76" height="76" alt="SavePop" />
</p>

<h1 align="center">SavePop</h1>

<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong> · <a href="https://pangucheng.github.io/SavePop/">Website & Download</a>
</p>

<p align="center">
  <strong>Press <code>Ctrl+S</code> to save your document, then press <code>Ctrl+C</code> or click the button to copy the file itself straight to the clipboard — ready to <code>Ctrl+V</code> into any chat or folder.</strong>
</p>

<p align="center">
  <a href="https://github.com/PanGucheng/SavePop/actions/workflows/ci.yml">
    <img src="https://github.com/PanGucheng/SavePop/actions/workflows/ci.yml/badge.svg" alt="CI" />
  </a>
  <a href="https://github.com/PanGucheng/SavePop/releases/latest">
    <img src="https://img.shields.io/badge/Release-v1.4.0%20(~170%20KB)-2563EB.svg" alt="Latest Release" />
  </a>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-16A34A.svg" alt="License: MIT" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%2011%20%2F%2010%20x64-0078D6.svg" alt="Platform" />
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8%20Built--in-512BD4.svg" alt=".NET Framework 4.8" />
</p>

<p align="center">
  <img src="assets/demo.gif" width="760" alt="SavePop Workflow Demo" />
</p>

---

## Why SavePop?

Sending a document you just edited on Windows is surprisingly tedious:

1. You finish editing a Word / Excel / PowerPoint / WPS document or annotating a local PDF in Edge, and press `Ctrl+S`.
2. Now you want to send that exact file in Teams, Slack, WeChat, Discord, email, or copy it to another folder.
3. Instead of pasting right away, you have to switch to File Explorer, hunt through folders, find the right file (and hope you didn't grab an older file with the same name), and copy or drag it over.

**SavePop turns that entire detour into one effortless flow:**

```
Edit → Press Ctrl+S → Press Ctrl+C or click the floating button → Switch to chat/folder & Ctrl+V
```

It places the **actual file** onto the Windows clipboard (`CF_HDROP` + `DROPEFFECT_COPY`, identical to pressing `Ctrl+C` in File Explorer) without moving, deleting, or duplicating your source file.

---

## Popup Preview

<p align="center">
  <img src="assets/popup-preview.png" width="760" alt="SavePop Popup Preview (Light & Dark, Standard & Compact Icon Mode)" />
</p>

---

## Supported Apps & Key Features

- **Supported Desktop Apps**:
  - **Microsoft Office**: Word, Excel, PowerPoint
  - **WPS Office**: Writer, Spreadsheets, Presentation (including multi-tab same-name switching and all-in-one container windows)
  - **Microsoft Edge**: Local `.pdf` files (ignores web `http/https` pages and active address-bar editing)
- **Fast, Non-Intrusive Floating UI**:
  - Instant appearance + crisp `25 ms` fade-out, never steals focus (`WS_EX_NOACTIVATE`).
  - Auto-hides on outside click, `Esc`, typing, window switch, or timeout (hover pauses countdown).
  - Supports **Compact Icon Mode** (`36 × 36 DIP`), **Copy Animations** (`Ring & Check`, `Gentle Fade`, `Off`), automatic **Light / Dark theme**, high-DPI scaling, and multi-monitor edge clamping.
- **Keyboard-First `Ctrl+C` Quick Copy**:
  - While the popup is visible, simply press `Ctrl+C` to copy the file itself (toggleable in tray, plus an option to respect or override active text selection in Word / WPS / PowerPoint).
- **Accurate Real Paths — Zero Guessing**:
  - Uses a dedicated STA thread calling Win32 `AccessibleObjectFromWindow` (`OBJID_NATIVEOM`) for Office/WPS and cached UI Automation (`OmniboxViewViews`) for Edge local PDFs — **never guesses from window titles or recent-file lists**.
  - Accurately distinguishes identically named files in different folders and re-verifies document identity, save state, and local file readability before copying.
- **Ultra-Lightweight, Native & 100% Offline**:
  - Single **`~170 KB`** standalone `SavePop.exe` targeting Windows 10/11's built-in **.NET Framework 4.8** — zero extra runtime install, zero temp extraction, zero loose DLLs.
  - Pure native Win32 tray icon (`Shell_NotifyIconW` with Explorer restart recovery) and Windows 11 native context menu (`TrackPopupMenuEx`).
  - Bilingual UI (**English / 简体中文**) auto-detected from Windows UI language or manually selectable in the tray.
  - **Zero network requests, zero telemetry, zero keylogging**, never modifies Office/WPS/Edge settings, idle CPU `< 0.02%`, idle working set `~6.4 MB`.

---

## Quick Start

1. Download **`SavePop.exe`** from the [official landing page](https://pangucheng.github.io/SavePop/) or [GitHub Releases](https://github.com/PanGucheng/SavePop/releases/latest).
2. Double-click to run — it resides quietly in the system tray (single instance, no main window).
   > **SmartScreen note**: Because this is an unsigned open-source indie utility, Windows Defender SmartScreen may show "Unknown publisher" on first launch. Click **More info → Run anyway** (or right-click `SavePop.exe` → **Properties** → check **Unblock**). All official releases are built transparently from this repository via [GitHub Actions](.github/workflows/release.yml).
3. Press `Ctrl+S` in any supported app, then press `Ctrl+C` or click **Copy File**, and paste (`Ctrl+V`) into any folder or chat window.

---

## Building from Source

Requires [.NET 10 SDK (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) (`.NET Framework 4.8` reference assemblies are restored automatically via NuGet):

```powershell
# Build solution
dotnet build SavePop.slnx -c Release

# Run fast core unit tests
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/test-office.ps1

# Build true single-file dist/SavePop.exe (~170 KB)
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/publish.ps1
```

See [CONTRIBUTING.md](CONTRIBUTING.md) if you'd like to add an `IDocumentAdapter` for another app, and [CHANGELOG.md](CHANGELOG.md) for release history.

---

## Author & License

<table>
  <tr>
    <td align="center" width="76">
      <a href="https://github.com/PanGucheng">
        <img src="assets/cider-avatar.jpg" width="52" height="52" alt="Cider" />
      </a>
    </td>
    <td>
      <strong>Cider</strong> (<a href="https://github.com/PanGucheng">@PanGucheng</a>)<br />
      Repository: <a href="https://github.com/PanGucheng/SavePop">https://github.com/PanGucheng/SavePop</a><br />
      License: <a href="LICENSE">MIT License</a>
    </td>
  </tr>
</table>
