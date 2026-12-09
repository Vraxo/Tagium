# Tagium backlog

Living checklist for follow-up work. `[x]` = shipped, `[ ]` = open, `[~]` = in progress.
Each item names the evidence that motivated it so it can be re-verified later.

---

## 1. UI leftovers & theme guardrails — shipped

- [x] **`--font-size-lg` was undefined.** `Files/StatsModal.razor.css` asked for it, so `font-size` silently inherited. Now declared in `app.css` and documented in `design.md`.
- [x] **`--breakpoint-sm` was a dead token.** Custom properties are not valid inside `@media`, so the token could never be used. Removed; the real breakpoints (shell 900px, tag manager 760px) are documented instead.
- [x] **`TagIcon` colour-dot edge was invisible on light themes.** The original translucent white ring disappeared on Classic Light. A solid `--text-muted` ring fixed that but looked pale around coloured dots; the edge is now a thin mix of the tag colour and `--text-muted`, with a tag-colour fallback.
- [x] **Contrast math extracted.** `src/Tagium.Core/Theming/ColorContrast.cs` (WCAG luminance + ratio + readable-ink picker); `TagColorContrast` is now a thin tag-specific wrapper over it.
- [x] **Theme guardrail tests** (`tests/Tagium.Core.Tests/Theming/ShippedThemeTests.cs`):
  - `app.css :root` defines every contract token;
  - each shipped theme defines *exactly* the contract token set (catches missing **and** typo'd names);
  - text pairs clear WCAG AA per theme and for the `:root` fallback palette.
  These are the regressions that slipped through before: the missing `--surface-hover` and Monokai's 3.79:1 muted text.

---

## 2. Keyboard & screen-reader pass — shipped (first slice)

Evidence: file cards were `<div @onclick>`, list rows `<tr @onclick>`, sidebar tag items `<div @onclick>` — no `tabindex`, no `role`, no `aria-selected`, and the app had no `:focus-visible` rule at all.

- [x] `:focus-visible` ring in `app.css` (`2px var(--primary-color)`, offset 2px) + documented in `design.md` §5.
- [x] `FileGrid`: `role="listbox"`/`option`, `aria-selected`, `aria-label`, roving tabindex, Enter/Space/Escape/arrows.
- [x] `FileListView`: table `role="grid"`, rows `role="row"` + `aria-selected`, cells `role="gridcell"`, same key contract.
- [x] `TagSidebar` + `FolderSidebar`: filters are `role="button"`, focusable, `aria-current`, Enter/Space activate.
- [x] `wwwroot/js/libraryNav.js`: geometry-based arrow/Home/End focus movement shared by both views (works for auto-fill grid and single-column list).
- [x] `grid.js` no longer owns arrows/Enter — that moved into Blazor, so keys are not handled twice. Marquee colours now come from the theme instead of hardcoded blue.
- [x] `ModalHost`: `role="dialog"` + `aria-modal` + `aria-labelledby`, focus moves into the dialog on open, Escape closes, close button labelled; the component now actually implements `IDisposable` so its event handlers unsubscribe.
- [x] `aria-label` added to the remaining icon-only buttons (toolbar view/view-options/settings, files-view toolbar, folder expand, pagination prev/next, rating stars, modal close) plus `aria-expanded`/`aria-current` on toggles.

Still open in this area:

- [x] Focus **trap** inside `ModalHost` and restore focus to the opener on close — `wwwroot/js/modalFocus.js` captures the opener before the dialog re-renders, traps `Tab`/`Shift+Tab` at the first/last focusable element (capture-phase listener, so Blazor keeps owning Escape), and restores focus after the dialog leaves the DOM. `ModalHost` is now `IAsyncDisposable` so the listener cannot outlive the host.
- [ ] Verify the tab order end-to-end in the running app — CI can only prove it compiles.
- [ ] Screen-reader pass with a real AT (Narrator/NVDA) over the grid, list and tag sidebar.
- [x] Announce selection changes and filtered counts with a polite live region — `AppShell/LibraryAnnouncer` keeps a single mounted `role="status"` region, debounced 400 ms so arrow-key repeats collapse into one sentence, silent when only paging or a re-render changed. Wording lives in `src/Tagium.Core/Files/LibraryAnnouncement` with tests in `tests/Tagium.Core.Tests/Files/LibraryAnnouncementTests.cs`.
- [x] Folder tree is now a real `role="tree"`: `role="treeitem"` rows with `aria-level`/`aria-expanded`/`aria-selected`, children in `role="group"` inside their parent, a roving tabindex instead of every row being a tab stop, and the chevron demoted to a mouse-only `aria-hidden` affordance. Up/Down/Left/Right/Home/End are handled in Blazor via `src/Tagium.Core/Library/FolderTreeNavigation` (unit-tested), and `libraryNav.js` gained `focusItem` plus a suppression match on `.folder-node`.

## 3. Multi-select model — shipped

Evidence: `AppState.SelectFile(id, multiSelect, rangeSelect)` accepted `rangeSelect` and ignored it. Both views were already passing `e.ShiftKey` into it, so Shift+click silently behaved like a plain click and the gesture simply did nothing.

- [x] `src/Tagium.Core/Files/SelectionRange.Between` — inclusive span between anchor and target in display order, direction-agnostic, empty when either endpoint is not in the list. Tested in `tests/Tagium.Core.Tests/Files/SelectionRangeTests.cs`.
- [x] `AppState` keeps a `_selectionAnchor`: plain click, Ctrl+click and plain arrow movement move it; Shift+click and Shift+arrow extend from it and leave it where it is, so repeated shift gestures grow from the original row.
- [x] The span is scoped to the current page in display order — exactly what the grid and list render — so a stale anchor cannot select rows the user cannot see. An anchor that left the page falls back to a plain click.
- [x] The anchor is dropped by search/folder/missing-only changes, `SetSelection` (Ctrl+A) and `ClearSelection`, so a range never starts from a filtered-away row.
- [x] Keyboard parity: `Shift`+arrows / `Home` / `End` reach the same code path as Shift+click.

Still open:

- [ ] Ctrl+Shift+click unions with the existing selection but cannot subtract it — there is no "deselect this range" gesture.
- [ ] Marquee drag-select and Ctrl+A bypass the anchor; both land on `SetSelection`, which clears it.
- [ ] No automated coverage of the anchor itself (it lives in `AppState`, in the UI project, which has no test project). Only the range maths is covered.

---

## 4. Theme authoring & validation

Evidence: themes can only be added by dropping JSON into AppData — Settings mentions the folder but offers no "open folder" or "reload", and `ThemeService` reports parse failures through `Console.WriteLine` only. A partial theme renders with invisible default fallbacks and no explanation.

- [ ] Settings → **Open themes folder** + **Reload themes** buttons.
- [ ] Surface `ThemeService` load errors in the UI instead of the console.
- [ ] Validate on load: malformed values, unknown token names, missing contract tokens (reuse the `RequiredTokens` list from `ShippedThemeTests`).
- [ ] Contrast badge per theme in the theme list, computed with `ColorContrast` (warn where pairs fall below AA).

---

## 5. Polish backlog

- [x] **Tag chips passed colours as inline style strings.** Every tag-coloured surface now sends `--tag-color` (and `--tag-on-color` for the `TagColorContrast` ink) as custom properties and its own CSS decides where they land: `TagSidebar` pills, `TagInspectorPanel` pills, the `FileListView` tag pill, the `TagManagerView` colour circle and palette swatches, and the `TagIcon` dot. No `background-color:`/`border-color:`/`color:` strings left in any `.razor`.
- [x] **Media letterbox backgrounds were hardcoded.** `--media-bg` is now a required token: `#000000` in the default palette, Monokai and Nordic Frost (unchanged rendering), `#E0E0E0` in Classic Light so media is not boxed in black on a light theme. `FileGrid`/`FileListView` thumbnails and the `SingleFileInspector` preview read it, and `ShippedThemeTests` guards the icon-on-matte pair at the non-text 3:1 floor.
- [x] **`TagManagerView` `.color-circle`** was ringed with `var(--border-color)` and vanished on Classic Light. It now shares the thin, tag-tinted `TagIcon` edge, reducing the pale ring while keeping extreme colours more distinguishable from similar backgrounds.
- [x] **Monokai `--danger-hover`** was 4.11:1 against `--text-on-danger`. Lightened to `#ff7a9c` (5.75:1), and the test's hover allowance was deleted: every text pair now has to hold 4.5:1, hover states included, since all four palettes clear it anyway (lowest is 5.04).
- [ ] Consider deriving the `--primary-tint` / `--surface-hover` alphas per theme from a shared formula instead of hand-tuned rgba values.

---

## 6. Recent searches — shipped

Evidence: the query language (`tag:`, `rating:`, `size:`, `ext:`, `added:`, `modified:`, `has:`, `missing:`, `untagged`, `-`) is the only way to filter, and the search box forgot everything the moment a query was cleared — so long queries were retyped from scratch.

- [x] `src/Tagium.Core/Search/SearchHistory` owns the rules and is unit-tested (`SearchHistoryTests`): newest first, case-insensitive dedupe, a shorter prefix is collapsed when its longer query arrives ("pho" then "photos" leaves one entry), blank never enters, capped at 10.
- [x] `Settings.RecentSearches` persists across restarts, with `SettingsManager.RecordRecentSearch` skipping the file write when nothing moved.
- [x] `SearchInput` shows the history on focus, filtered by whatever is already typed, and applies a suggestion on click. Real buttons in a labelled group, so Tab reaches them; Escape closes the list without changing the query.
- [x] A query is recorded when it is confirmed — Enter, leaving the box, or picking a suggestion — not on every keystroke, so live search does not fill the list with prefixes.

Still open:

- [ ] No way to remove a single entry from the history (only the 10-entry cap prunes it).
- [ ] Arrow keys inside the box do not move into the list; Tab does.

---

## 7. In-app query help — shipped

Evidence: the query language existed only in the README. Nothing in the window said that `rating:>=4`, `size:>5mb`, `has:title` or `-tag:x` were possible, so the only discoverable search was a bare word.

- [x] `src/Tagium.Core/Search/SearchSyntaxHelp` holds the reference as data: twelve rows of syntax, meaning and real example queries, rendered by the search box.
- [x] `SearchSyntaxHelpTests` tests the docs against the compiler rather than trusting them: every example must compile into a filter, every `key:value` example must reach a field clause instead of the raw-tag fallback, and every key in `SearchQueryCompiler.CategoryKeys` must be mentioned. Documentation can no longer drift silently.
- [x] `SearchInput` gained a `?` toggle inside the box (`aria-expanded`, Escape closes, never open at the same time as the history list).

Still open:

- [ ] No localisation and no per-surface tailoring; the same twelve rows show on both search boxes.
- [ ] Keyboard users must Tab to the toggle; there is no shortcut to open the reference.

---

## 8. Embedded write-back goes through one queue — shipped

Evidence: every tag or rating edit did `_ = _tagSyncService.SyncMetadataToFileAsync(fileId)` in a
loop (`LibraryFileMetadataEditor`, `TagAssignmentUndoCommand`, `RatingUndoCommand`), so batch-tagging
N files started N tasks that each blocked a thread-pool thread on the single lock inside the
`-stay_open` ExifTool daemon. `WriteMetadataAsync` returns `false` when a write does not land and
`SyncMetadataToFileAsync` discarded it, so a whole selection could fail to reach the files with
nothing in the UI. The queue with progress and cancellation (`QueueTagMetadataSync`) existed, but
only tag rename used it — and the status bar label said "for renamed tag" whatever happened.

- [x] `src/Tagium.Core/Metadata/FileSyncQueue` owns ordering, de-duplication, cancellation and counting;
  performing a write is injected, so the queue is testable without ExifTool, SQLite or files
  (`tests/Tagium.Core.Tests/Metadata/FileSyncQueueTests`): strictly one write in flight, queue order kept,
  a false or throwing write counted as a failure without stranding the rest of the batch, a file
  re-edited while its write is in flight written again, `CancelPending` dropping only what has not
  been handed to ExifTool yet.
- [x] `TagMetadataSyncService` runs that queue on one worker and exposes `EnqueueFileUpdates` (edits,
  undos) and `EnqueueTagUpdate` (renames, deletes). `SyncMetadataToFileAsync` is gone, so no caller
  can fire an unawaited write any more. Without ExifTool nothing is queued and nothing is reported.
- [x] Failures are logged through Serilog per file and per batch, and raised as `TagSyncFailed`,
  which `MainLayout` turns into an error toast — the catalog is authoritative either way, but the
  user is no longer left believing the file was rewritten.
- [x] Batch edits show progress: the status bar now covers every write-back, labelled by what caused
  it (`FileSyncBatch`) instead of always claiming a rename.
- [x] `DeleteTag` writes back too, symmetric with rename: the files carrying a deleted tag kept the
  old name embedded in `Subject`/`Keywords` forever before this.

Still open:

- [ ] A failed batch is reported as a count, not as the list of files; there is no "retry these".
- [ ] `CancelPending` has no caller in the app yet — no UI to abandon a running write-back.
- [ ] The write is still all-or-nothing per file: `-Subject= -Keywords= -Title= -Description=
      -Rating=` clears fields the catalog does not know about, so any write rewrites the whole set.

---

## Constraints worth remembering

- This sandbox has **no .NET SDK**, so nothing can be compiled locally — CI (`build-and-test` on PRs to `main`) is the only compile gate. Always open a PR rather than pushing straight to `main`.
- Run logs live on `results-receiver.actions.githubusercontent.com`, which is **not reachable from this sandbox** (`gh run view --log` dies with EOF). CI therefore publishes what a blind agent needs: a `::notice::` annotation with the pass/fail totals, `::error::` annotations with the failing lines, and a `test-results` artifact. Read them with `gh api repos/Vraxo/Tagium/check-runs/<job-id>/annotations` — the job id comes from `gh api repos/Vraxo/Tagium/actions/runs/<run-id>/jobs`.
- `gh pr edit` fails in this repo (`Projects (classic)` GraphQL deprecation). Patch PR bodies with `gh api --method PATCH repos/Vraxo/Tagium/pulls/<n> -f body="$(cat body.md)"`.
- Existing installs keep their theme files: shipped themes refresh only when their `"Version"` rises (`ThemeService.SyncDefaultThemesFromShippingDir`). Bump the version in a shipped theme JSON whenever its palette changes.
