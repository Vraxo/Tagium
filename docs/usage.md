# Usage Reference

This page collects the detailed search syntax and keyboard shortcuts for Tagium.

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
