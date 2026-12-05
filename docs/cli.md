# Tagium CLI

Teaching doc for an AI agent driving `tagium`. Human version: README → Command Line.
If this and `tagium --help` disagree, trust the binary; fix this file in the same PR as the CLI change.

## Invocation

- Scoop standalone package: `tagium <args>` (shim to `tagium-cli.exe`)
- Scoop framework-dependent package: `tagium-fdd <args>` (same CLI, requires the .NET 11 Runtime)
- Manual release archive: `tagium-cli.exe <args>` from the folder containing `Tagium.exe`
- Releases through 2026.12.4 put the CLI at `cli\tagium.exe` instead; check the archive you have
- From source: `dotnet run --project Tagium.Cli -- <args>`
- Older GUI-only release archives do not contain the CLI.
- Data: `%LOCALAPPDATA%\Tagium`, shared with the desktop app (`library.db`, `cache.db`, `settings.json`, `tagium-cli.log`)
- Safe with app running: reads, exports
- App closed: writes (`scan`, `purge-missing`, `restore`, keyword rewrites)
- Log: `tagium-cli.log` in the data dir (daily rolling, 7 files)

## Contract

- `--json`: every command except `export`; add it to any command for machine output. Pretty-printed camelCase stdout
- Abort paths print JSON too (`{"cancelled": true}`). Branch on exit code, never on output shape
- Exit codes: `0` ok · `1` failure · `2` confirmation declined (incl. non-interactive without `--yes`) · negative = usage error
- Non-interactive (stdin redirected or `CI=true`/`CI=1`): destructive commands need `--yes` — `purge-missing`, `restore`, `tag delete`, `root remove` — or the prompt blocks forever
- `<tag>` = exact name or full id; aliases rejected
- `<root>` = full path (case-insensitive) or full id
- Files must be in the catalog, else `Files not in the catalog; run tagium scan first`
- Keyword-rewriting commands exit `0` even when writes fail, reporting `embeddedWritesFailed` (catalog is authoritative); `>0` means partial success — check the log

## Commands

All commands take `--json`, except `export` (output *is* the format).

- `scan` · `integrity` · `thumbnails` · `duplicates` · `stats`
- `file <path>`
- `purge-missing [--yes]` — asks first
- `backup [-o <path>]` — zip of `library.db` + `cache.db` + `settings.json`
- `restore [--yes] <file>` — overwrites current data files; back up first
- `export <json|csv> [-o <path>]`
  - JSON output: per-tag `aliases` arrays; CSV adds a trailing `TagAliases` column (JSON object name→aliases)
- `search "<query>" [-n N] [--folder <path>]`
  - `--folder`: direct children, non-recursive — this path is not the DSL
- `tag`
  - `list`
  - `create <name> [--color <hex>] [--emoji <emoji>]`
  - `edit <tag> [--color <hex>] [--emoji <emoji>] [--clear-emoji]`
  - `rename <tag> <new-name>` — rewrites embedded keywords
  - `delete <tag> [--yes]` — asks first
  - `assign <tag> <file>…` — rewrites embedded keywords
  - `unassign <tag> <file>…`
  - `alias`
    - `add <tag> <alias>`
    - `remove <tag> <alias>`
    - `list <tag>` — aliases match in search and `tag:` queries
  - Legacy top-level `alias …` still works (same subcommands) but is hidden from help; use `tag alias …`
- `root`
  - `list` · `enable <root>` · `disable <root>`
  - `add <path>`
  - `remove <root> [--yes]` — asks first; files untouched
- `rate <1-5|none> <file>…` — rewrites embedded keywords

Shell shorthands: `-o` = `--output`, `-y` = `--yes`, `-n` = `--limit`.

## Search DSL (`tagium search`)

Terms AND-combined; prefix `-` excludes.

| Syntax | Meaning | Example |
| :--- | :--- | :--- |
| `beach` | name, path, tag names/aliases | `beach` |
| `tag:text` | tag or alias containing text | `tag:beach` |
| `rating:n` | `>` `>=` `<` `<=` allowed | `rating:>=4` |
| `size:n` | bytes; `kb`/`mb`/`gb` | `size:>5mb` |
| `ext:mp4` | extension | `ext:jpg` |
| `added:` / `modified:` | on or after date; operator allowed | `added:2024-06-01` |
| `has:` | `rating` `title` `description` `tags` | `has:title` |
| `missing:true\|false` | path gone / present | `missing:true` |
| `untagged` | no tags | `untagged` |
| `-term` | exclude, any form | `-ext:png` |
| `artist:` `series:` … | `artist` `character` `series` `location` `person` `franchise` `species` `year` `meta` | `artist:monet` |

Mirrors `Tagium.Core/Search/SearchSyntaxHelp.cs` (tests compile every example there).

## Shell gotchas

- PowerShell: `#` starts a comment — always quote hex: `--color "#3B6EA5"`
- Quote queries: `tagium search "tag:mountains rating:>=4"`
- Quote paths with spaces

## Operating order

1. Orient read-only: `stats`, `tag list`, `root list`, `search`
2. `backup` before anything destructive
3. `--yes` only when deliberate
4. Re-verify; check `embeddedWritesFailed` after keyword rewrites
