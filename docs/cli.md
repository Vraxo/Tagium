# Tagium CLI

Teaching doc for an AI agent driving `tagium`. Human version: README → Command Line.
If this and `tagium --help` disagree, trust the binary; fix this file in the same PR as the CLI change.

## Invocation

- `tagium.exe`; from source: `dotnet run --project Tagium.Cli -- <args>`
- Data: `%LOCALAPPDATA%\Tagium`, shared with the desktop app (`library.db`, `cache.db`, `settings.json`, `tagium-cli.log`)
- Safe with app running: reads, exports
- App closed: writes (`scan`, `purge-missing`, `restore`, keyword rewrites)
- Log: `tagium-cli.log` in the data dir (daily rolling, 7 files)

## Contract

- `--json`: every command except `export`. Pretty-printed camelCase stdout
- Abort paths print JSON too (`{"cancelled": true}`). Branch on exit code, never on output shape
- Exit codes: `0` ok · `1` failure · `2` confirmation declined (incl. non-interactive without `--yes`) · negative = usage error
- Non-interactive (stdin redirected or `CI=true`/`CI=1`): destructive commands need `--yes` — `purge-missing`, `restore`, `tag delete`, `roots remove` — or the prompt blocks forever
- `<tag>` = exact name or full id; aliases rejected
- `<root>` = full path (case-insensitive) or full id
- Files must be in the catalog, else `Files not in the catalog; run tagium scan first`
- Keyword-rewriting commands exit `0` even when writes fail, reporting `embeddedWritesFailed` (catalog is authoritative); `>0` means partial success — check the log

## Commands

```
scan [--json] | integrity [--json] | purge-missing [--yes] [--json]
thumbnails [--json] | duplicates [--json] | stats [--json]
backup [--output <path>] [--json]      # zip of library.db + cache.db + settings.json
restore [--yes] [--json] <file>        # overwrites current data files; backup first
export <json|csv> [--output <path>]    # no --json; output IS the format
search "<query>" [--limit N] [--json] [--folder <path>]
file <path> [--json]

tag list [--json]
tag create <name> [--color <hex>] [--emoji <emoji>] [--json]
tag edit <tag> [--color <hex>] [--emoji <emoji>] [--clear-emoji] [--json]
tag rename <tag> <new-name> [--json]                   # rewrites embedded keywords
tag delete <tag> [--yes] [--json]                      # asks first
tag assign <tag> <file> [<file> ...] [--json]          # rewrites embedded keywords
tag unassign <tag> <file> [<file> ...] [--json]

alias add <tag> <alias> [--json]
alias remove <tag> <alias> [--json]
alias list <tag> [--json]

roots list [--json]
roots add <path> [--json]
roots remove <root> [--yes] [--json]                   # asks first; files untouched
roots enable <root> [--json] | roots disable <root> [--json]

rate <1-5|none> <file> [<file> ...] [--json]           # rewrites embedded keywords
```

Notes:
- export: JSON has per-tag `aliases` arrays; CSV adds a trailing `TagAliases` column (JSON object name→aliases)
- `search --folder <path>`: direct children, non-recursive; this path is not the DSL
- `-o` = `--output`, `-y` = `--yes`, `-n` = `--limit`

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

1. Orient read-only: `stats`, `tag list`, `roots list`, `search`
2. `backup` before anything destructive
3. `--yes` only when deliberate
4. Re-verify; check `embeddedWritesFailed` after keyword rewrites
