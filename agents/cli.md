# Tagium CLI — agent reference

One-file brief for an AI agent or script that needs to drive the Tagium CLI (`tagium`)
without reading the codebase. The README's *Command Line* section is the human-facing
version; this file is the operational contract an agent needs.

> **Source of truth.** If this file and `tagium <command> --help` disagree, trust the
> binary, then fix this file in the same PR as the CLI change. The DSL section mirrors
> `Tagium.Core/Search/SearchSyntaxHelp.cs`, whose examples are compiled and verified by
> tests — keep them in sync.

## Invocation

- Windows binary: `tagium.exe` (after `dotnet publish Tagium.Cli -o out`). From source: `dotnet run --project Tagium.Cli -- <args>`.
- Data lives in `%LOCALAPPDATA%\Tagium` and is shared with the desktop app: `library.db`, `cache.db`, `settings.json`, `Thumbnails\`, `Themes\`, `tagium-cli.log`.
- Reads and exports are safe while the desktop app is running (SQLite WAL). Write operations (`scan`, `purge-missing`, `restore`, and everything that rewrites embedded metadata — `tag assign`, `tag unassign`, `tag rename`, `tag delete`, `rate`) are best run with the app closed.
- Diagnostics append to `tagium-cli.log` in the data directory (rolling daily, 7 files retained, Warning level and above).

## Global behavior

- **`--json`**: supported by every command except `export` (whose output *is* JSON or CSV). Pretty-printed, camelCase, stdout.
- Abort paths emit JSON too (e.g. `{"cancelled": true}`). Always branch on the **exit code**; a parseable payload still means the command failed if the exit code is non-zero.
- **Exit codes**: `0` success · `1` failure · `2` confirmation declined (user, or non-interactive run without `--yes`) · negative codes are usage errors reported by the CLI framework.
- **Non-interactive runs** (stdin redirected, or `CI=true` / `CI=1`): destructive commands require `--yes` — `purge-missing`, `restore`, `tag delete`, `roots remove` — otherwise the confirm prompt blocks forever. With stdin redirected, never rely on the default (`N`) answering for you: pass `--yes` deliberately or nothing happens.
- **Tag arguments** accept the exact tag name or the full tag id. **Aliases are not accepted** as tag identifiers; they only match in search and `tag:` queries.
- **Root arguments** accept the full folder path (case-insensitive) or the full root id.
- Files must already be in the catalog. Unknown paths fail with `Files not in the catalog; run tagium scan first` plus an `unknown` list — run `tagium scan` first if the tree changed.
- **Embedded keywords (ExifTool)**: commands that rewrite keywords do not exit until the rewrites have settled. They report **`embeddedWritesFailed`** (files whose keywords could not be written) while still exiting `0`. The catalog is authoritative. Treat `embeddedWritesFailed > 0` as partial success and inspect `tagium-cli.log` before assuming embedded metadata changed.
- Shorthand flags exist for the common ones (`-o` = `--output`, `-y` = `--yes`, `-n` = `--limit`); long form is shown below.

## Commands

```
tagium scan [--json]                                  Rescan every library root (new, changed, missing)
tagium integrity [--json]                             Probe the filesystem; reconcile missing-file flags
tagium purge-missing [--yes] [--json]                 Remove catalog entries whose files no longer exist
tagium thumbnails [--json]                            Pre-generate thumbnails for files that have none
tagium backup [--output <path>] [--json]              Zip library.db + cache.db + settings.json (VACUUM INTO)
tagium restore [--yes] [--json] <file>                Restore a backup over the current data files (clears WAL sidecars)
tagium export <json|csv> [--output <path>]            Export the catalog (no --json flag; output IS the format)
tagium stats [--json]                                 Whole-library counters
tagium search "<query>" [--limit N] [--json]          Search the DSL (see below); --folder <path> lists a folder instead
tagium file <path> [--json]                           One file's catalog entry (tags, rating, dates, hash, missing state)

tagium tag list [--json]                              Tags with file counts and aliases
tagium tag create <name> [--color <hex>] [--emoji <emoji>] [--json]
tagium tag edit <tag> [--color <hex>] [--emoji <emoji>] [--clear-emoji] [--json]
tagium tag rename <tag> <new-name> [--json]           Rewrites embedded keywords of affected files
tagium tag delete <tag> [--yes] [--json]              Asks first; assignments removed, files otherwise untouched
tagium tag assign <tag> <file> [<file> ...] [--json]  Tag files; rewrites embedded keywords
tagium tag unassign <tag> <file> [<file> ...] [--json]

tagium alias add <tag> <alias> [--json]               Aliases match in search and tag: queries
tagium alias remove <tag> <alias> [--json]
tagium alias list <tag> [--json]

tagium roots list [--json]                            Roots with enabled state and last scan time
tagium roots add <path> [--json]                      Register a library folder
tagium roots remove <root> [--yes] [--json]           Unregisters; cataloged entries dropped, files untouched
tagium roots enable <root> [--json]
tagium roots disable <root> [--json]

tagium rate <1-5|none> <file> [<file> ...] [--json]   Sets or clears ratings; rewrites embedded keywords
tagium duplicates [--json]                            Duplicate groups by content hash
```

Notes on specific commands:

- `backup`: default output is `tagium_backup_yyyyMMdd_HHmm.zip` on the desktop. Inside the archive: `library.db`, `cache.db` (both consistent `VACUUM INTO` snapshots) and `settings.json`.
- `restore`: the archive must contain `library.db` and `cache.db`; it overwrites the current data files. Always `backup` first.
- `export`: JSON output lists each tag with an `aliases` array. CSV appends a trailing `TagAliases` column containing a JSON object mapping tag names to aliases (empty object when none).
- `thumbnails`: non-`--json` renders a progress bar (bar/percentage/elapsed); `--json` emits `{ upToDate, generated, failed, cancelled }`.
- `search --folder <path>`: lists a folder's direct children, non-recursive — not the DSL.
- `tag delete` / `roots remove` / `purge-missing` / `restore`: ask for confirmation unless `--yes`.

## Search DSL (`tagium search "<query>"`)

Terms combine with AND. Prefix any term with `-` to exclude it.

| Syntax | Meaning | Examples |
| :--- | :--- | :--- |
| `beach` | Matches file name, path, tag names and aliases | `beach` |
| `tag:text` | Files carrying a tag or alias containing the text | `tag:beach` |
| `rating:n` | Star rating; combine with `>`, `>=`, `<`, `<=` | `rating:>=4` |
| `size:n` | File size in bytes, or with `kb`, `mb`, `gb` | `size:>5mb` |
| `ext:mp4` | File extension | `ext:mp4`, `ext:jpg` |
| `added:date` | Added on or after a date (operator accepted) | `added:2024-06-01`, `added:<2024-01-01` |
| `modified:date` | Last changed on or after a date | `modified:<2024-06-01` |
| `has:field` | Files with a value: `rating`, `title`, `description`, `tags` | `has:title`, `has:tags` |
| `missing:true` | Path gone; `false` for the rest | `missing:true`, `missing:false` |
| `untagged` | Files with no tags at all | `untagged` |
| `-term` | Excludes a term, whatever form it takes | `-tag:beach`, `-ext:png` |
| `artist:` / `series:` / … | Category filters: `artist`, `character`, `series`, `location`, `person`, `franchise`, `species`, `year`, `meta` | `artist:monet`, `series:aurora` |

## PowerShell quoting

- `#` starts a comment in PowerShell. `tagium tag create neon --color #FF00AA` loses the value to the comment and fails with a missing-value error. Always quote hex colors: `--color "#3B6EA5"`.
- Quote the search query: `tagium search "tag:mountains rating:>=4"`.
- Quote any path containing spaces.

## Safe operating order for agents

1. Orient read-only: `tagium stats --json`, `tagium tag list --json`, `tagium roots list --json`, `tagium search "<query>" --json`.
2. Back up before any destructive step: `tagium backup --output <abs-path>.zip --json`.
3. Destructive set — pass `--yes` only deliberately: `purge-missing`, `restore`, `roots remove`, `tag delete`.
4. Re-verify afterwards with the same read commands you used to orient. Check `embeddedWritesFailed` in the JSON of keyword-rewriting commands.

## Example session

```powershell
tagium roots add "D:\photos\landscapes" --json
tagium scan --json
tagium tag create mountains --color "#3B6EA5" --json
tagium tag assign mountains "D:\photos\landscapes\sunrise.jpg" --json
tagium search "tag:mountains rating:>=4 -ext:png" --json
tagium rate 5 "D:\photos\landscapes\sunrise.jpg" --json
```

## Maintenance

Update this file in the same PR as any CLI change — new/removed command, renamed or added option, changed exit behavior, backup format change. Command syntax mirrors `Tagium.Cli/Program.cs` and `Tagium.Cli/Commands/*.cs`; the DSL table mirrors `SearchSyntaxHelp.cs` (test-enforced). When in doubt, `tagium <command> --help` is ground truth.
