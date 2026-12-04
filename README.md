# Tagium

<p align="center">
  <img src="assets/tagium-banner.svg" alt="Tagium — Organize the details" width="100%">
</p>

<p align="center">
  A Windows media library for organizing, tagging, rating, and browsing images and videos — without moving or copying your files.
</p>

<p align="center">
  <a href="https://github.com/Vraxo/Tagium/actions/workflows/ci.yml"><img src="https://github.com/Vraxo/Tagium/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
</p>

## ✨ Features

- Index multiple folders in place and track moved or renamed files across scans.
- Browse images and videos in grid or list views, with folder navigation and configurable pagination.
- Organize files with color-coded tags, categories, aliases, ratings, and undo.
- Search with filters for tags, ratings, file size, extensions, and dates.
- Explore tag relationships in an interactive graph.
- Read and write embedded metadata through ExifTool.
- Find duplicates, inspect library statistics, and generate cached thumbnails.
- Customize the interface with themes, Fluent and macOS-inspired styles, density, zoom, and resizable sidebars.
- Use the command-line interface for scans, searches, backups, exports, and automation.

## 🖼️ Supported Formats

| Type | Extensions |
| :--- | :--- |
| Images | `.jpg`, `.jpeg`, `.png`, `.bmp`, `.gif`, `.webp` |
| Videos | `.mp4`, `.mkv`, `.mov`, `.avi`, `.wmv`, `.webm` |

## 📋 Requirements

- Windows 10/11 (x64)
- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)

[ExifTool](https://exiftool.org/) is optional for reading and writing embedded metadata. [FFmpeg](https://ffmpeg.org/) is optional for video thumbnails. Without either tool, Tagium remains usable; videos receive placeholder thumbnails when FFmpeg is unavailable.

## 📦 Install

**With [Scoop](https://scoop.sh/):**

```powershell
scoop bucket add tagium https://github.com/Vraxo/Tagium
scoop install tagium
```

**Or manually** — Tagium is distributed as a portable folder. No installer or administrator rights are required.

1. Download the latest `tagium-<version>-win-x64.zip` from [GitHub Releases](https://github.com/Vraxo/Tagium/releases).
2. Extract it to a folder of your choice.
3. Run `Tagium.exe`.

The first launch may display a Windows SmartScreen warning because releases are unsigned. Select **More info → Run anyway** if you trust the download.

## 🛠️ Build from Source

```powershell
git clone https://github.com/Vraxo/Tagium.git
cd Tagium
dotnet build Tagium.slnx
dotnet run --project Tagium.Photino.Blazor
```

On first launch, open **Settings → Library Folders** to add folders and start the initial scan. Build outputs are written to `artifacts/bin/`.

## 💻 Command Line

Tagium includes a headless CLI that shares the desktop app's services and data directory. It supports scanning, integrity checks, backups, restore, catalog export, search, tags, aliases, ratings, and library roots.

In CLI-enabled release archives, the GUI remains `Tagium.exe` and the CLI lives at `cli/tagium.exe`; Scoop exposes the CLI as `tagium` while the Start Menu shortcut continues to launch the GUI. Existing GUI-only archives do not contain the CLI.

See the [CLI reference](docs/cli.md) for commands, arguments, JSON output, and automation guidance.

## 📚 Documentation

- [CLI reference](docs/cli.md)
- [Search syntax and keyboard shortcuts](docs/usage.md)
- [UI design guide](Tagium.Photino.Blazor/design.md)

## 🗂️ Project Structure

| Project | Purpose |
| :--- | :--- |
| [Tagium.Core](Tagium.Core) | Library services, SQLite storage, scanning, search, metadata, and thumbnails |
| [Tagium.Photino.Blazor](Tagium.Photino.Blazor) | Desktop shell and user interface |
| [Tagium.Cli](Tagium.Cli) | Headless command-line interface |
| [Tagium.Core.Tests](Tagium.Core.Tests) | Unit tests |

## 💾 Data and Backups

Tagium stores its database, settings, and thumbnail cache in `%LOCALAPPDATA%\\Tagium`. The desktop app and CLI share this data.

Back up your library regularly using **Settings** or `tagium backup`. Uninstalling the portable app does not remove this data; delete the `%LOCALAPPDATA%\\Tagium` folder separately if you want to erase it.

## 🧪 Tests

```powershell
dotnet test Tagium.slnx
```
