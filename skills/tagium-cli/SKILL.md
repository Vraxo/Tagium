---
name: tagium-cli
description: Operate the Tagium command-line interface to scan and manage a local media catalog, search files, manage tags and roots, export data, and perform backups or restores. Use when an agent needs to inspect or modify a Tagium library through its CLI.
---

# Tagium CLI

Use this skill when operating a Tagium library through the command line.

## Workflow

1. Read [the CLI reference](references/cli.md) before invoking commands. It defines executable discovery, arguments, output, exit codes, side effects, and edge cases.
2. Locate the installed CLI using the invocation options in the reference. If available, check `tagium --help`; the installed binary is authoritative when help and documentation disagree.
3. Start with read-only orientation: `stats`, `tag list`, `root list`, or `search`.
4. Before destructive operations, create a backup and confirm the requested change. In non-interactive execution, destructive commands require `--yes`; never add it unless the action is explicitly intended.
5. Execute the smallest appropriate operation. Use `--json` for machine-readable output except with `export`.
6. Check the process exit code. For keyword-rewriting commands, also inspect `embeddedWritesFailed` and the CLI log; exit code 0 does not guarantee every embedded write succeeded.
7. Verify the resulting catalog state with a read-only command.

## Safety Rules

- Do not run writes while the Tagium desktop app is open. Reads and exports are safe while it is running.
- Back up before restore or other destructive changes. Restore overwrites current data files.
- Treat Tagium's catalog as authoritative. Files must be scanned into the catalog before file-level operations.
- Resolve tags by exact name or full ID, and roots by full path or full ID. Aliases are not valid tag identifiers.
- Do not infer success from JSON shape. Branch on exit code and inspect command-specific partial-failure fields.
- Quote paths containing spaces and quote hexadecimal color values in PowerShell.

## Reference

Load [references/cli.md](references/cli.md) for the complete command list, search DSL, invocation variants, output contract, and operational details. This reference mirrors `docs/cli.md`; keep the two files synchronized when CLI behavior changes.
