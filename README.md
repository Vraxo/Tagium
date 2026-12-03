<p align="center">
  <img src="assets/tagium-banner.svg" alt="Tagium — Organize the details" width="100%">
</p>

[![CI](https://github.com/Vraxo/Tagium/actions/workflows/ci.yml/badge.svg)](https://github.com/Vraxo/Tagium/actions/workflows/ci.yml)

Desktop media library and file tagger for Windows, built with [.NET 11](https://dotnet.microsoft.com/download/dotnet/11.0), [PhotinoX.Blazor](https://github.com/ivanvoyager/PhotinoX.Blazor), and SQLite.

## ✨ Features

- Index multiple local folders in place without moving or copying your files
- Track renamed and moved files across scans using SHA-256 hashes
- Browse media in grid or list views, or navigate by folder tree
- Choose 50, 100 (default), or 250 files per page, or switch to infinite scroll that appends files as you scroll (Settings → Appearance → File Browsing); the preference is remembered across sessions
- Sort the library by date added, name, path, size, modified time, or rating (ascending/descending)
- Filter with a query language — `tag:`, `rating:`, `size:`, `ext:`, `added:`, `modified:`, `has:`, `missing:`, `untagged`, the `artist:`/`series:`/… category filters and `-` to negate — with an in-app syntax reference on the search box and the last ten queries recalled from a dropdown under it
- Create color-coded tags with optional emoji labels, batch-tag selections, and undo tag changes; renaming or deleting a tag rewrites every file that carried it
- Explore up to 120 of the most-used tags in an interactive graph, rendered locally with PixiJS and laid out with D3 force simulation; tag emojis appear inside larger nodes, nodes scale by file count, links show shared files or explicit hierarchy, neighbors respond to forces while dragging, and Obsidian-style display/force controls tune the graph
- Read embedded metadata (`Subject`, `Keywords`, `Title`, `Description`, `Rating`) on scan and sync tag updates back to files via ExifTool — one write at a time, with the status bar showing progress and a warning when a file could not be written
- Rate files with a 1–5 star rating from the inspector (single or multi-select), searchable with `rating:` and undoable; ratings sync back to files via ExifTool
- Inspect read-only file details in the inspector: type, size, added/modified dates, content hash, and embedded metadata (title, description)
- Find duplicate files by content hash (View Options → Find Duplicates); scans also flag newly imported files that duplicate existing entries
- See library statistics — file counts, total size, missing/duplicate counts, tags, and a per-extension breakdown — from View Options → Library Statistics
- Generate cached image and video thumbnails in the background
- Customize the interface with JSON color themes, macOS-inspired and Windows 11 Fluent interface styles, component density (compact/comfortable), UI zoom, and resizable sidebars; on supported Windows 11 builds, the Windows 11 style requests the native DWM Mica backdrop and uses WebView2's transparent default background to reveal it while retaining the standard Windows window frame
- Check library integrity, purge missing entries, export catalogs to JSON or CSV, back up or restore the database, and manage tags, aliases, library roots and ratings from the command line

## 🖼️ Supported Formats

| Type | Extensions |
| :--- | :--- |
| Images | `.jpg`, `.jpeg`, `.png`, `.bmp`, `.gif`, `.webp` |
| Videos | `.mp4`, `.mkv`, `.mov`, `.avi`, `.wmv`, `.webm` |

## 🧰 Requirements

| Dependency | Status | Notes |
| :--- | :--- | :--- |
| Windows (x64) | Required | Targets `win-x64` |
| [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) | Required | Builds and runs the solution |
| [ExifTool](https://exiftool.org/) | Optional | `exiftool.exe` on `PATH` to read and write embedded file metadata |
| [FFmpeg](https://ffmpeg.org/) | Optional | `ffmpeg.exe` and `ffprobe.exe` in the app directory or on `PATH` for video thumbnails |

Without ExifTool or FFmpeg, Tagium still indexes and tags files in SQLite and generates placeholder thumbnails for videos.

## ⬇️ Install (Windows)

No installer and no admin rights required — the app is a portable folder.

1. Download `tagium-<version>-win-x64.zip` from the [latest release](https://github.com/Vraxo/Tagium/releases).
2. Extract it anywhere (e.g. `C:\Tools\Tagium`).
3. Run `Tagium.exe`.

Notes:

- The release is unsigned, so the first launch may show “Windows protected your PC” — click **More info → Run anyway**.
- Requires the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). It ships with up-to-date Windows 10 and 11; if the app shows a blank window or fails to start, install the **Evergreen WebView2 Runtime** first.
- Your library, tags, ratings, thumbnails and settings live in `%LOCALAPPDATA%\Tagium` and are shared with the CLI. Uninstalling = delete the extracted folder; that data stays put. To erase it, delete `%LOCALAPPDATA%\Tagium` as well.
- Prefer a package manager? With [Scoop](https://scoop.sh): `scoop bucket add tagium https://github.com/Vraxo/Tagium`, then `scoop install tagium`; update with `scoop update tagium`, remove with `scoop uninstall tagium`.
- Releases are built automatically from git tags by [`.github/workflows/release.yml`](.github/workflows/release.yml). Build from source instead below.

## 🚀 Quick Start

```powershell
git clone https://github.com/Vraxo/Tagium.git
cd Tagium
dotnet build Tagium.slnx
dotnet run --project Tagium.Photino.Blazor
```

Build outputs are written to `artifacts/bin/`. On first launch, open **Settings > Library Folders** to add folders and run an initial scan.

## ⌨️ Command Line

Tagium ships a headless CLI (`tagium`) for automation — nightly scans, scripted backups, and quick ad-hoc queries — that shares the same `Tagium.Core` services and data directory as the desktop app.

> 🤖 Driving the CLI from a script or AI agent? [`docs/cli.md`](docs/cli.md) is a one-file agent reference: exit codes, the `--json` contract, non-interactive rules and the search DSL.

```powershell
dotnet run --project Tagium.Cli -- scan
# or, after `dotnet publish Tagium.Cli -o out`:
out\tagium.exe stats
```

| Command | Description |
| :--- | :--- |
| `tagium scan [--json]` | Rescan every library root for new, changed or missing files |
| `tagium integrity [--json]` | Probe the filesystem and reconcile missing-file flags in the catalog |
| `tagium purge-missing [--yes] [--json]` | Remove catalog entries whose files no longer exist (`--yes` to skip the prompt) |
| `tagium thumbnails [--json]` | Pre-generate thumbnails for every file that has none |
| `tagium backup [--output <path>] [--json]` | Zip a consistent snapshot of `library.db`, `cache.db` and `settings.json` (defaults to the desktop) |
| `tagium restore [--yes] [--json] <file>` | Restore a backup archive over the current data files (clears stale WAL sidecars) |
| `tagium export <json\|csv> [--output <path>]` | Export the catalog to JSON or CSV |
| `tagium stats [--json]` | Print whole-library counters (file counts, size, duplicates, tags, roots) |
| `tagium search "<query>" [--limit N] [--json]` | Run the search DSL, e.g. `tag:wallpaper rating:>=4`; `--folder <path>` lists a folder instead (direct children, non-recursive) |
| `tagium file <path> [--json]` | Show one file's catalog entry (tags, rating, dates, hash, missing state) |
| `tagium tag list [--json]` | List tags with file counts and aliases |
| `tagium tag create <name> [--color <hex>] [--emoji <emoji>] [--json]` | Create a tag |
| `tagium tag edit <tag> [--color <hex>] [--emoji <emoji>] [--clear-emoji] [--json]` | Change a tag's color or emoji |
| `tagium tag rename <tag> <new-name> [--json]` | Rename a tag (rewrites embedded keywords of affected files) |
| `tagium tag delete <tag> [--yes] [--json]` | Delete a tag and its assignments (asks first; files otherwise untouched) |
| `tagium tag assign <tag> <file> [<file> ...] [--json]` | Tag files in the catalog and rewrite their embedded keywords |
| `tagium tag unassign <tag> <file> [<file> ...] [--json]` | Remove a tag from files |
| `tagium alias add <tag> <alias> [--json]` | Alias a tag (aliases match in search and `tag:` queries) |
| `tagium alias remove <tag> <alias> [--json]` | Remove an alias from a tag |
| `tagium alias list <tag> [--json]` | List a tag's aliases |
| `tagium root list [--json]` | List library roots with enabled state and last scan time |
| `tagium root add <path> [--json]` | Register a library folder |
| `tagium root remove <root> [--yes] [--json]` | Unregister a root and drop its cataloged entries (asks first; files untouched) |
| `tagium root enable <root> [--json]` | Enable a library root for scanning |
| `tagium root disable <root> [--json]` | Disable a library root for scanning |
| `tagium rate <1-5\|none> <file> [<file> ...] [--json]` | Set or clear file ratings (embedded keywords rewritten) |
| `tagium duplicates [--json]` | List duplicate file groups by content hash |

Tag arguments (`<tag>`) accept the exact tag name or full tag id; aliases are not accepted as tag identifiers. Root arguments (`<root>`) accept the full folder path (case-insensitive) or full root id. Tag mutations that touch file keywords rewrite embedded ExifTool metadata with the desktop app closed (the CLI exits only after the rewrites have settled). `tagium tag delete` and `tagium root remove` require `--yes` when stdin is not interactive (stdin redirected or a `CI=true`/`CI=1` environment), like `restore` and `purge-missing` — otherwise the confirm prompt would block forever under an agent.

Exit code `0` means success; `1` means something failed; `2` means the user (or a non-interactive run without `--yes`) declined the confirmation; usage errors surface as negative codes from the CLI framework. Every command supports `--json` and prints machine-readable camelCase output; abort paths emit JSON too (e.g. `{"cancelled": true}`). Mutations that rewrite embedded keywords report `embeddedWritesFailed` (number of files whose keywords could not be written) in their JSON payload — exit code stays `0` even then, because the catalog is authoritative; treat `embeddedWritesFailed > 0` as a partial success and inspect `tagium-cli.log` before assuming the files' embedded metadata changed. When stdin isn't interactive (redirected, or `CI=true`/`CI=1`), `--yes` is required for destructive commands (`purge-missing`, `restore`, `tag delete`, `root remove`).

> **Note:** the CLI and the desktop app both read and write `%LOCALAPPDATA%\Tagium`. Reads and exports are safe while the app is running (SQLite WAL); write operations (`scan`, `purge-missing`, `restore`, metadata sync) are best run with the desktop app closed. Diagnostics are appended to `tagium-cli.log` in the data directory.

> **Export details:** the JSON export lists each tag with an `aliases` array. The CSV export adds a trailing `TagAliases` column containing a JSON object mapping the row's tag names to their aliases (e.g. `{"beach":["seaside","shore"]}`), or an empty object when none of the file's tags have aliases.

## 🏷️ Cutting a release

Releases are cut from the Actions tab — no hand-typed versions:

1. Actions → **Release** → *Run workflow*. The version defaults to today's date (UTC, `YYYY.M.D`); set the optional `version` input for a same-day re-release (e.g. `2026.12.3`).
2. The workflow tags `main`, builds (the exe version comes from that tag), and drafts the release with `tagium-<version>-win-x64.zip` plus its `.sha256`.
3. Download and verify (`Get-FileHash .\tagium-<version>-win-x64.zip -Algorithm SHA256`), launch the app, then publish the draft (`gh release edit v<version> --draft=false`).
4. Publishing the draft bumps `bucket/tagium.json` automatically (bot commit on `main`), so `scoop update tagium` picks it up.

The tag flow still works for explicit versions: `git tag v<version> && git push origin v<version>`.

## 🧹 Formatting

A weekly Actions workflow runs `dotnet format` on `main` and opens a pull request if anything changed. CI does not check formatting, so pull requests are never blocked by it.

To apply the formatting rules yourself:

```powershell
dotnet format Tagium.slnx
```

## 🧪 Tests

Unit tests live in [`Tagium.Core.Tests/`](Tagium.Core.Tests) and use [xUnit v3](https://xunit.net/) with [AwesomeAssertions](https://awesomeassertions.org) for fluent assertions:

```powershell
dotnet test Tagium.Core.Tests
dotnet test Tagium.slnx
```

## 🔍 Search Syntax

Space-separated terms combine with `AND`. Prefix any token with `-` to exclude matches.

| Filter | Matches | Example |
| :--- | :--- | :--- |
| `<term>` | File name, path, tag name, or tag alias | `landscape` |
| `-<token>` | Excludes files matching `<token>` (works with every filter below) | `-draft -ext:gif` |
| `ext:<ext>` | File extension (`extension:` also supported) | `ext:webp` |
| `size:<op><val>` | File size (`=`, `>`, `<`, `>=`, `<=` with `b`, `kb`, `mb`, `gb`) | `size:>10mb` |
| `rating:<op><n>` | Imported file rating (`=`, `>`, `<`, `>=`, `<=`) | `rating:>=4` |
| `tag:<val>` | Has a tag or alias matching `<val>` (tag names/aliases only, not file names) | `tag:landscape` |
| `untagged` | Files with no tags (`-untagged` = has at least one tag) | `untagged` |
| `missing:<bool>` | Missing flag (`true`/`false`/`yes`/`no`/`1`/`0`) | `missing:true` |
| `has:<field>` | Field is present: `rating`, `title`, `description`, or `tags` | `has:rating` |
| `added:<op><date>` / `modified:<op><date>` | Date added/modified in ISO format (`=`, `>`, `<`, `>=`, `<=`; a bare date means on/after) | `added:>=2026-01-01` |
| `<category>:<val>` | Tag in category (`artist`, `character`, `series`, `location`, `person`, `franchise`, `species`, `year`, `meta`) | `artist:moebius` |

## ⌨️ Shortcuts

| Shortcut | Action |
| :--- | :--- |
| `Ctrl+F` | Focus search bar |
| `Ctrl+R` | Rescan library folders |
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` | Switch to Files, Folders, or Tags |
| `Ctrl+T` | Toggle between Files and Tags |
| `F6` / `Shift+F6` | Cycle focus through search, sidebar, workspace, and inspector |
| `?` | Open the contextual keyboard shortcut reference |
| `Shift+F10` / `Menu` key | Open the focused file, folder, or tag context menu |
| `↑` / `↓`, `Enter`, `Esc` in a context menu | Navigate commands, activate, or close |
| `T` | Focus the tag picker for the focused or selected file(s) |
| `Arrow Keys` | Move between files; in the folder tree, navigate and expand/collapse folders |
| `Shift+Arrow Keys` | Extend file selection continuously, including across pages |
| `Space` | Toggle selection for the focused file |
| `Page Up` / `Page Down` | Move to the previous or next file page, or one screenful in infinite scroll |
| `Shift+Page Up` / `Shift+Page Down` | Extend selection across the page boundary (or across loaded files in infinite scroll) |
| `Arrow Up/Left` at the first file or `Arrow Down/Right` at the last file | Continue into the adjacent page, or load the next batch in infinite scroll |
| `1`–`5` / `0` | Set rating / clear rating for the focused file or selection |
| `Enter` | Open the focused file in its default app |
| `Escape` | Clear file selection or close the tag picker and return to the file |
| `Ctrl+Z` | Undo the last tag or rating change |
| `Ctrl++` / `Ctrl+-` / `Ctrl+0` | Zoom in, zoom out, or reset zoom (`Ctrl+Scroll` also supported) |

## 🗂️ Project Layout

| Path | Description |
| :--- | :--- |
| [`Tagium.Core/`](Tagium.Core) | SQLite/Dapper repositories, search query compiler, folder scanner, SkiaSharp/FFmpeg thumbnails, ExifTool daemon, JSON/CSV export, and undo |
| [`Tagium.Photino.Blazor/`](Tagium.Photino.Blazor) | Photino desktop shell, Blazor UI components, custom `tagium://` preview/thumbnail scheme, and themes |
| [`Tagium.Cli/`](Tagium.Cli) | Headless automation CLI (`tagium`) built on Spectre.Console.Cli |
| [`Tagium.Photino.Blazor/design.md`](Tagium.Photino.Blazor/design.md) | UI design tokens, spacing grid, and component rules |
| [`Tagium.Photino.Blazor/build-tag-graph-vendors.mjs`](Tagium.Photino.Blazor/build-tag-graph-vendors.mjs) | Regenerates the checked-in PixiJS/d3-force bundle used by the tag graph; only needed to change a library version (requires Node.js) |

## 💾 Local Data

Application state is stored in `%LOCALAPPDATA%\Tagium`:

| Path | Contents |
| :--- | :--- |
| `library.db` | Tags, hierarchies, aliases, and configured library roots |
| `cache.db` | Indexed file entries and file-to-tag associations |
| `settings.json` | UI preferences, sort settings, sidebar widths, and zoom level |
| `Thumbnails/` | Cached JPEG thumbnails |
| `Themes/` | Custom JSON themes (ships with `Classic Light`, `Monokai Pro`, and `Nordic Frost`) |
| `app*.log` | Daily diagnostic logs (7-day retention) |
