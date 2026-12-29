using SharpGpui;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Settings;
using Tagium.Core.Tags;
using static SharpGpui.Elements;

namespace Tagium.SharpGpui;

/// <summary>
/// Root Tagium desktop shell view mirroring src/Tagium.Photino.Blazor/AppShell/MainLayout.razor
/// in layout, dimensions, exact color palette from wwwroot/css/app.css, and live Tagium.Core data.
/// </summary>
public sealed class TagiumShellView : IRender
{
    private readonly LibraryRootRepository? _rootsRepo;
    private readonly FileRepository? _filesRepo;
    private readonly TagRepository? _tagsRepo;
    private readonly FileTagRepository? _fileTagsRepo;
    private readonly Tagium.Core.Settings.SettingsManager? _settingsManager;

    private List<LibraryRoot> _roots = [];
    private List<FileEntry> _allFiles = [];
    private List<Tag> _tags = [];
    private List<List<FileEntry>> _duplicateGroups = [];
    private List<ExtensionStat> _extensionStats = [];
    private FileStats? _stats;
    private FileEntry? _selectedFile;

    private string _activeSection = "All Media";
    private string? _activeFolderPath;
    private Guid? _activeTagId;
    private string _searchQuery = "";
    private bool _searchFocused;
    private string _viewMode = "Grid";
    private bool _darkTheme = true;

    // Panel widths mirror the Blazor settings defaults (Settings.cs):
    // LeftSidebarWidth = 250, RightSidebarWidth = 320. Dragging a splitter
    // updates these and persists them back through SettingsManager, like
    // layout.js + SaveLeftSidebarWidth/SaveRightSidebarWidth in Blazor.
    private float _sidebarWidth = 250;
    private float _inspectorWidth = 320;
    private float _viewportWidth;
    private string? _activeSplitter;

    private const float SplitterWidth = 7;

    private static readonly string[] QuickViews =
    [
        "All Media",
        "Images",
        "Videos",
        "Unrated",
        "Untagged"
    ];

    private static readonly string[] BottomNav =
    [
        "Tag Graph",
        "Duplicates",
        "Library Stats",
        "Settings"
    ];

    public TagiumShellView(
        LibraryRootRepository? rootsRepo = null,
        FileRepository? filesRepo = null,
        TagRepository? tagsRepo = null,
        FileTagRepository? fileTagsRepo = null,
        Tagium.Core.Settings.SettingsManager? settingsManager = null)
    {
        _rootsRepo = rootsRepo;
        _filesRepo = filesRepo;
        _tagsRepo = tagsRepo;
        _fileTagsRepo = fileTagsRepo;
        _settingsManager = settingsManager;

        if (settingsManager is not null)
        {
            _sidebarWidth = settingsManager.Current.LeftSidebarWidth;
            _inspectorWidth = settingsManager.Current.RightSidebarWidth;
        }

        RefreshLibraryData();
    }

    public void RefreshLibraryData()
    {
        try
        {
            _roots = _rootsRepo?.GetAll() ?? [];
            _allFiles = _filesRepo?.GetFilesWithTags(SortBy.Name, SortDirection.Asc) ?? [];
            _tags = _tagsRepo?.GetAll() ?? [];
            // Duplicate groups and library-wide stats are expensive full-library
            // aggregates; load them lazily when their views are first opened
            // instead of blocking startup (window creation) on them.
            _toolDataLoaded = false;
            if (_selectedFile is not null)
            {
                _selectedFile = _allFiles.FirstOrDefault(f => f.Id == _selectedFile.Id);
            }
        }
        catch
        {
            // Keep UI responsive if library DB is not initialized yet.
            _roots = [];
            _allFiles = [];
            _tags = [];
            _duplicateGroups = [];
            _extensionStats = [];
            _stats = null;
            _toolDataLoaded = false;
        }
    }

    private bool _toolDataLoaded;

    private void EnsureToolDataLoaded()
    {
        if (_toolDataLoaded)
        {
            return;
        }

        // Mark first so a failing query does not retry on every frame.
        _toolDataLoaded = true;
        try
        {
            _duplicateGroups = _filesRepo?.GetDuplicateGroups() ?? [];
            _extensionStats = _filesRepo?.GetExtensionStats() ?? [];
            _stats = _filesRepo?.GetFileStats();
        }
        catch
        {
            _duplicateGroups = [];
            _extensionStats = [];
            _stats = null;
        }
    }

    public void HandleKeyDown(Window window, KeyDownEvent evt)
    {
        if (!_searchFocused) return;

        var key = evt.Keystroke.Key;
        if (key == "Escape")
        {
            _searchQuery = "";
            _searchFocused = false;
            window.Refresh();
            return;
        }
        if (key == "Backspace")
        {
            if (_searchQuery.Length > 0)
            {
                _searchQuery = _searchQuery[..^1];
                window.Refresh();
            }
            return;
        }
        if (key == "Space")
        {
            _searchQuery += " ";
            window.Refresh();
            return;
        }
        if (key.Length == 1)
        {
            var ch = evt.Keystroke.Modifiers.Shift ? key : key.ToLowerInvariant();
            _searchQuery += ch;
            window.Refresh();
        }
    }

    private List<FileEntry> GetFilteredFiles()
    {
        IEnumerable<FileEntry> query = _activeSection switch
        {
            "Images" => _allFiles.Where(f => SupportedFormats.GetKind(Path.GetExtension(f.Path)) == MediaKind.Image),
            "Videos" => _allFiles.Where(f => SupportedFormats.GetKind(Path.GetExtension(f.Path)) == MediaKind.Video),
            "Unrated" => _allFiles.Where(f => f.Rating is null or 0),
            "Untagged" => _allFiles.Where(f => f.Tags.Count == 0),
            _ => _allFiles
        };

        if (!string.IsNullOrEmpty(_activeFolderPath))
        {
            query = query.Where(f => f.Path.StartsWith(_activeFolderPath, StringComparison.OrdinalIgnoreCase));
        }

        if (_activeTagId.HasValue)
        {
            var tagId = _activeTagId.Value;
            query = query.Where(f => f.Tags.Any(t => t.Id == tagId));
        }

        if (!string.IsNullOrWhiteSpace(_searchQuery))
        {
            var term = _searchQuery.Trim();
            query = query.Where(f =>
                f.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                f.Path.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                f.Tags.Any(t => t.Name.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        return query.ToList();
    }

    public IElement Render(Window window)
    {
        // Mirrors src/Tagium.Photino.Blazor/wwwroot/css/app.css
        var bgColor = _darkTheme ? Hsla.FromHex(0x181818) : Hsla.FromHex(0xF6F6F9);
        var panelBg = _darkTheme ? Hsla.FromHex(0x202020) : Hsla.FromHex(0xECECF1);
        var surfaceBg = _darkTheme ? Hsla.FromHex(0x2D2D2D) : Hsla.FromHex(0xFFFFFF);
        var mediaBg = _darkTheme ? Hsla.FromHex(0x000000) : Hsla.FromHex(0xE8E8EE);
        var borderColor = _darkTheme ? Hsla.FromHex(0x383838) : Hsla.FromHex(0xD8D8E0);
        var textColor = _darkTheme ? Hsla.FromHex(0xE0E0E0) : Hsla.FromHex(0x18181C);
        var textMuted = _darkTheme ? Hsla.FromHex(0x9E9E9E) : Hsla.FromHex(0x666672);
        var primary = Hsla.FromHex(0x42A5F5);
        var primaryTint = primary.Alpha(0.22f);

        window.BackgroundColor = bgColor;
        window.DefaultTextColor = textColor;
        window.Appearance = _darkTheme ? WindowAppearance.Dark : WindowAppearance.Light;

        var filtered = GetFilteredFiles();

        _viewportWidth = window.ViewportSize.Width;
        if (_viewportWidth > 0)
        {
            _sidebarWidth = Math.Clamp(_sidebarWidth, 150, MaxPanelWidth(left: true, _inspectorWidth));
            _inspectorWidth = Math.Clamp(_inspectorWidth, 200, MaxPanelWidth(left: false, _sidebarWidth));
        }

        return Div()
            .FlexRow()
            .SizeFull()
            .Bg(bgColor)
            .TextColor(textColor)
            .OverflowHidden()
            // 1. Left sidebar-panel (resizable, --panel-bg)
            .Child(BuildSidebar(panelBg, surfaceBg, borderColor, textMuted, primary, primaryTint))
            .Child(BuildSplitter(left: true, borderColor, primary))
            // 2. Center content-panel (flex: 1, --bg-color)
            .Child(BuildContentPanel(window, filtered, bgColor, panelBg, surfaceBg, mediaBg, borderColor, textMuted, primary, primaryTint))
            .Child(BuildSplitter(left: false, borderColor, primary))
            // 3. Right inspector-panel (resizable, --panel-bg)
            .Child(BuildInspectorPanel(panelBg, surfaceBg, mediaBg, borderColor, textMuted, primary, primaryTint));
    }

    // Mirrors the Blazor splitter (MainLayout .splitter + layout.js): a 1px
    // divider line with a wider invisible drag target (7px here vs. ±3px
    // ::before in Blazor), primary-color while dragging (Blazor :hover/.active).
    private Div BuildSplitter(bool left, Hsla borderColor, Hsla primary)
    {
        var isActive = _activeSplitter == (left ? "left" : "right");
        return Div()
            .FlexRow()
            .W(SplitterWidth)
            .HFull()
            .JustifyCenter()
            .CursorColResize()
            .OnDrag(evt => ApplySplitterDrag(left, evt.Position.X))
            .OnDragEnd(_ =>
            {
                _activeSplitter = null;
                PersistPanelWidths();
            })
            .Child(Div().W(1).HFull().Bg(isActive ? primary : borderColor));
    }

    private void ApplySplitterDrag(bool left, float mouseX)
    {
        _activeSplitter = left ? "left" : "right";
        if (_viewportWidth <= 0)
        {
            return;
        }

        if (left)
        {
            _sidebarWidth = Math.Clamp(mouseX, 150, MaxPanelWidth(left: true, _inspectorWidth));
        }
        else
        {
            _inspectorWidth = Math.Clamp(_viewportWidth - mouseX, 200, MaxPanelWidth(left: false, _sidebarWidth));
        }
    }

    // Mirrors getMaximumWidth() in Blazor's wwwroot/js/layout.js.
    private float MaxPanelWidth(bool left, float otherPanelWidth)
    {
        var vw = _viewportWidth;
        if (vw <= 0)
        {
            return left ? 420 : 600;
        }

        var compact = vw <= 900;
        var minCenterWidth = compact ? 240 : 320;
        var share = compact ? 0.24f : left ? 0.30f : 0.35f;
        var panelLimit = left ? 420f : 600f;
        var availableWidth = vw - minCenterWidth - otherPanelWidth - (2 * SplitterWidth);
        return Math.Max(left ? 150f : 200f, Math.Min(panelLimit, Math.Min(vw * share, availableWidth)));
    }

    private void PersistPanelWidths()
    {
        _settingsManager?.Update(settings =>
        {
            settings.LeftSidebarWidth = (int)Math.Round(_sidebarWidth);
            settings.RightSidebarWidth = (int)Math.Round(_inspectorWidth);
        });
    }

    private Div BuildSidebar(
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint) =>
        Div()
            .FlexCol()
            .W(_sidebarWidth)
            .MinW(150)
            .HFull()
            .Bg(panelBg)
            .BorderR(1)
            .BorderColor(borderColor)
            .P(12)
            .Gap(4)
            .OverflowHidden()
            // Brand / header
            .Child(
                Div()
                    .FlexRow()
                    .ItemsCenter()
                    .JustifyBetween()
                    .Px(4)
                    .Py(6)
                    .Child(Div().TextSize(15).FontBold().Child("Tagium"))
                    .Child(
                        Div()
                            .Px(8)
                            .Py(3)
                            .Rounded(5)
                            .Bg(surfaceBg)
                            .Border(1)
                            .BorderColor(borderColor)
                            .TextSize(11)
                            .TextColor(textMuted)
                            .CursorPointer()
                            .OnClick(() => _darkTheme = !_darkTheme)
                            .Child(_darkTheme ? "Light" : "Dark")))
            // Library section
            .Child(
                Div()
                    .Px(6)
                    .Py(6)
                    .TextSize(11)
                    .FontSemiBold()
                    .TextColor(textMuted)
                    .Child("LIBRARY"))
            .Children(QuickViews.Select(item => BuildNavRow(item, textMuted, primary, primaryTint)))
            // Folders section
            .Child(
                Div()
                    .Px(6)
                    .Py(8)
                    .TextSize(11)
                    .FontSemiBold()
                    .TextColor(textMuted)
                    .Child($"FOLDERS ({_roots.Count})"))
            .When(_roots.Count == 0, d => d.Child(
                Div()
                    .Px(8)
                    .Py(6)
                    .TextSize(12)
                    .TextColor(textMuted)
                    .Child("No folders added")))
            .When(_roots.Count > 0, d => d.Children(_roots.Take(8).Select(root =>
            {
                var isActive = string.Equals(_activeFolderPath, root.Path, StringComparison.OrdinalIgnoreCase);
                return Div()
                    .Px(8)
                    .Py(5)
                    .Rounded(5)
                    .TextSize(12)
                    .When(isActive, r => r.Bg(primaryTint).TextColor(primary).FontSemiBold())
                    .When(!isActive, r => r.TextColor(textMuted))
                    .CursorPointer()
                    .OnClick(() => _activeFolderPath = isActive ? null : root.Path)
                    .Child(Path.GetFileName(root.Path.TrimEnd(Path.DirectorySeparatorChar)) is { Length: > 0 } name
                        ? name
                        : root.Path);
            })))
            // Tags summary + interactive filter list
            .Child(
                Div()
                    .Px(6)
                    .Py(8)
                    .TextSize(11)
                    .FontSemiBold()
                    .TextColor(textMuted)
                    .Child($"TAGS ({_tags.Count})"))
            .When(_tags.Count > 0, d => d.Children(_tags.Take(8).Select(tag =>
            {
                var isActive = _activeTagId == tag.Id;
                return Div()
                    .Px(8)
                    .Py(4)
                    .Rounded(5)
                    .TextSize(12)
                    .When(isActive, r => r.Bg(primaryTint).TextColor(primary).FontSemiBold())
                    .When(!isActive, r => r.TextColor(textMuted))
                    .CursorPointer()
                    .OnClick(() => _activeTagId = isActive ? null : tag.Id)
                    .Child($"# {tag.Name}");
            })))
            // Spacer
            .Child(Div().FlexGrow())
            // Tools / bottom nav
            .Child(
                Div()
                    .BorderT(1)
                    .BorderColor(borderColor)
                    .Py(6)
                    .FlexCol()
                    .Gap(2)
                    .Children(BottomNav.Select(item => BuildNavRow(item, textMuted, primary, primaryTint))));

    private Div BuildNavRow(string label, Hsla textMuted, Hsla primary, Hsla primaryTint)
    {
        var isActive = _activeSection == label;
        return Div()
            .FlexRow()
            .ItemsCenter()
            .Px(8)
            .Py(6)
            .Rounded(6)
            .TextSize(13)
            .When(isActive, d => d.Bg(primaryTint).TextColor(primary).FontSemiBold())
            .When(!isActive, d => d.TextColor(textMuted))
            .CursorPointer()
            .OnClick(() => _activeSection = label)
            .Child(label);
    }

    private Div BuildContentPanel(
        Window window,
        List<FileEntry> filtered,
        Hsla bgColor,
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla mediaBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint) =>
        Div()
            .FlexCol()
            .FlexGrow()
            .MinW(320)
            .HFull()
            .Bg(bgColor)
            .OverflowHidden()
            // AppToolbar (38px height from app.css --toolbar-height)
            .Child(
                Div()
                    .FlexRow()
                    .ItemsCenter()
                    .JustifyBetween()
                    .WFull()
                    .H(38)
                    .Px(12)
                    .Bg(panelBg)
                    .BorderB(1)
                    .BorderColor(borderColor)
                    .Gap(8)
                    .Child(
                        Div()
                            .FlexRow()
                            .ItemsCenter()
                            .Px(10)
                            .Py(4)
                            .W(260)
                            .Rounded(5)
                            .Bg(surfaceBg)
                            .Border(1)
                            .When(_searchFocused, d => d.BorderColor(primary))
                            .When(!_searchFocused, d => d.BorderColor(borderColor))
                            .TextSize(12)
                            .When(string.IsNullOrEmpty(_searchQuery), d => d.TextColor(textMuted))
                            .CursorPointer()
                            .OnClick(() => _searchFocused = true)
                            .Child(string.IsNullOrEmpty(_searchQuery)
                                ? (_searchFocused ? "|" : "Search tags, files, ratings...")
                                : (_searchFocused ? $"{_searchQuery}|" : _searchQuery)))
                    .Child(
                        Div()
                            .FlexRow()
                            .ItemsCenter()
                            .Gap(4)
                            .Child(BuildToolbarToggle("Grid", surfaceBg, borderColor, textMuted, primary, primaryTint))
                            .Child(BuildToolbarToggle("List", surfaceBg, borderColor, textMuted, primary, primaryTint))))
            // view-container
            .Child(BuildViewContainer(filtered, panelBg, surfaceBg, mediaBg, borderColor, textMuted, primary, primaryTint))
            // StatusBar (26px)
            .Child(
                Div()
                    .FlexRow()
                    .ItemsCenter()
                    .JustifyBetween()
                    .WFull()
                    .H(26)
                    .Px(12)
                    .Bg(panelBg)
                    .BorderT(1)
                    .BorderColor(borderColor)
                    .TextSize(11)
                    .TextColor(textMuted)
                    .Child(StatusText(filtered))
                    .Child($"SharpGpui · {window.PlatformWindow.RenderBackend.Name}"));

    private string StatusText(List<FileEntry> filtered) => _activeSection switch
    {
        "Duplicates" => $"{_duplicateGroups.Count} duplicate group(s)",
        "Library Stats" => _stats is null ? "No stats available" : $"{_stats.TotalFiles} files | {_stats.PresentFiles} present",
        "Tag Graph" => $"{_tags.Count} tags",
        "Settings" => $"{_roots.Count} library root(s)",
        _ => $"{filtered.Count} items"
    };

    private Div BuildViewContainer(
        List<FileEntry> filtered,
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla mediaBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint) => _activeSection switch
    {
        "Duplicates" => BuildDuplicatesView(surfaceBg, borderColor, textMuted, primary, primaryTint),
        "Library Stats" => BuildStatsView(panelBg, surfaceBg, borderColor, textMuted, primary, primaryTint),
        "Tag Graph" => BuildTagGraphView(surfaceBg, borderColor, textMuted, primary, primaryTint),
        "Settings" => BuildSettingsView(panelBg, surfaceBg, borderColor, textMuted, primary, primaryTint),
        _ => filtered.Count == 0
            ? BuildEmptyView(textMuted)
            : _viewMode == "Grid"
                ? BuildGridView(filtered, surfaceBg, mediaBg, borderColor, textMuted, primary, primaryTint)
                : BuildListView(filtered, surfaceBg, mediaBg, borderColor, textMuted, primary, primaryTint)
    };

    private Div BuildEmptyView(Hsla textMuted) =>
        Div()
            .FlexCol()
            .FlexGrow()
            .WFull()
            .ItemsCenter()
            .JustifyCenter()
            .Gap(8)
            .P(24)
            .OverflowScroll()
            .ScrollKey("library")
            .Child(Div().TextSize(16).FontSemiBold().Child(_activeSection))
            .Child(
                Div()
                    .TextSize(13)
                    .TextColor(textMuted)
                    .Child($"Showing {_viewMode.ToLowerInvariant()} view — add library folders in Settings to index media."));

    private Div BuildGridView(
        List<FileEntry> filtered,
        Hsla surfaceBg,
        Hsla mediaBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var view = Div().FlexCol().FlexGrow().WFull().Gap(10).P(12).OverflowScroll().ScrollKey("library");
        var files = filtered.Take(48).ToList();
        for (var i = 0; i < files.Count; i += 4)
        {
            view.Child(
                Div()
                    .FlexRow()
                    .Gap(10)
                    .WFull()
                    .Children(files.Skip(i).Take(4).Select(file =>
                        BuildFileTile(file, surfaceBg, mediaBg, borderColor, textMuted, primary, primaryTint))));
        }
        return view;
    }

    private Div BuildFileTile(
        FileEntry file,
        Hsla surfaceBg,
        Hsla mediaBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var isSelected = _selectedFile?.Id == file.Id;
        Div preview;
        if (IsImageFile(file))
        {
            var img = Img(file.Path);
            img.Style.Width = Length.Px(174);
            img.Style.Height = Length.Px(110);
            preview = Div().WFull().H(110).Bg(mediaBg).Child(img);
        }
        else
        {
            preview = Div()
                .FlexCol()
                .WFull()
                .H(110)
                .Bg(mediaBg)
                .ItemsCenter()
                .JustifyCenter()
                .TextSize(12)
                .FontSemiBold()
                .TextColor(textMuted)
                .Child(KindLabel(file));
        }

        return Div()
            .FlexCol()
            .W(176)
            .Rounded(6)
            .Border(1)
            .When(isSelected, d => d.Bg(primaryTint).BorderColor(primary))
            .When(!isSelected, d => d.Bg(surfaceBg).BorderColor(borderColor))
            .OverflowHidden()
            .CursorPointer()
            .OnClick(() => _selectedFile = file)
            .Child(preview)
            .Child(
                Div()
                    .FlexCol()
                    .WFull()
                    .Px(8)
                    .Py(6)
                    .Gap(2)
                    .Child(Div().TextSize(12).FontSemiBold().Child(Truncate(file.Name, 26)))
                    .Child(Div().TextSize(11).TextColor(textMuted).Child(
                        file.Rating is > 0
                            ? $"{FormatSize(file.Size)} | Rating {file.Rating}/5"
                            : FormatSize(file.Size))));
    }

    private Div BuildListView(
        List<FileEntry> filtered,
        Hsla surfaceBg,
        Hsla mediaBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint) =>
        Div()
            .FlexCol()
            .FlexGrow()
            .WFull()
            .Gap(6)
            .P(12)
            .OverflowScroll()
            .ScrollKey("library")
            .Children(filtered.Take(40).Select(file =>
                BuildFileRow(file, surfaceBg, mediaBg, borderColor, textMuted, primary, primaryTint)));

    private Div BuildFileRow(
        FileEntry file,
        Hsla surfaceBg,
        Hsla mediaBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var isSelected = _selectedFile?.Id == file.Id;
        Div thumb;
        if (IsImageFile(file))
        {
            var img = Img(file.Path);
            img.Style.Width = Length.Px(56);
            img.Style.Height = Length.Px(40);
            thumb = Div().W(56).H(40).Rounded(4).Bg(mediaBg).OverflowHidden().Child(img);
        }
        else
        {
            thumb = Div()
                .FlexCol()
                .W(56)
                .H(40)
                .Rounded(4)
                .Bg(mediaBg)
                .ItemsCenter()
                .JustifyCenter()
                .TextSize(10)
                .FontSemiBold()
                .TextColor(textMuted)
                .Child(KindLabel(file));
        }

        var subtitle = $"{FormatSize(file.Size)} | {file.Tags.Count} tag(s)";
        if (file.Rating is > 0)
        {
            subtitle += $" | Rating {file.Rating}/5";
        }

        return Div()
            .FlexRow()
            .ItemsCenter()
            .WFull()
            .Px(10)
            .Py(6)
            .Gap(10)
            .Rounded(6)
            .Border(1)
            .When(isSelected, d => d.Bg(primaryTint).BorderColor(primary))
            .When(!isSelected, d => d.Bg(surfaceBg).BorderColor(borderColor))
            .CursorPointer()
            .OnClick(() => _selectedFile = file)
            .Child(thumb)
            .Child(
                Div()
                    .FlexCol()
                    .FlexGrow()
                    .Gap(2)
                    .Child(Div().TextSize(13).Child(Truncate(file.Name, 64)))
                    .Child(Div().TextSize(11).TextColor(textMuted).Child(subtitle)));
    }

    private Div BuildDuplicatesView(
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        EnsureToolDataLoaded();
        var view = Div().FlexCol().FlexGrow().WFull().Gap(10).P(12).OverflowScroll().ScrollKey("duplicates");
        var totalFiles = _duplicateGroups.Sum(g => g.Count);
        view.Child(Div().TextSize(13).TextColor(textMuted).Child(
            $"{_duplicateGroups.Count} duplicate group(s), {totalFiles} file(s) total:"));

        if (_duplicateGroups.Count == 0)
        {
            view.Child(Div().TextSize(13).TextColor(textMuted).Child("No duplicate groups found."));
            return view;
        }

        foreach (var group in _duplicateGroups.Take(20))
        {
            var card = Div()
                .FlexCol()
                .WFull()
                .Gap(4)
                .P(10)
                .Rounded(6)
                .Bg(surfaceBg)
                .Border(1)
                .BorderColor(borderColor);
            foreach (var file in group)
            {
                var captured = file;
                card.Child(
                    Div()
                        .FlexRow()
                        .ItemsCenter()
                        .JustifyBetween()
                        .WFull()
                        .Px(8)
                        .Py(5)
                        .Rounded(4)
                        .TextSize(12)
                        .CursorPointer()
                        .OnClick(() =>
                        {
                            _selectedFile = captured;
                            _activeSection = "All Media";
                        })
                        .Child(Div().Child(Truncate(captured.Name, 56)))
                        .Child(Div().TextSize(11).TextColor(textMuted).Child(FormatSize(captured.Size))));
            }
            view.Child(card);
        }
        return view;
    }

    private Div BuildStatsView(
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        EnsureToolDataLoaded();
        var view = Div().FlexCol().FlexGrow().WFull().Gap(12).P(12).OverflowScroll().ScrollKey("stats");
        view.Child(
            Div()
                .FlexRow()
                .ItemsCenter()
                .JustifyBetween()
                .WFull()
                .Child(Div().TextSize(16).FontSemiBold().Child("Library Stats"))
                .Child(
                    Div()
                        .Px(8)
                        .Py(3)
                        .Rounded(5)
                        .Bg(surfaceBg)
                        .Border(1)
                        .BorderColor(borderColor)
                        .TextSize(11)
                        .TextColor(textMuted)
                        .CursorPointer()
                        .OnClick(() => RefreshLibraryData())
                        .Child("Refresh")));

        if (_stats is null)
        {
            view.Child(Div().TextSize(13).TextColor(textMuted).Child("No stats available."));
            return view;
        }

        var cards = new List<(string Value, string Label)>
        {
            (_stats.TotalFiles.ToString(), "Total files"),
            (_stats.PresentFiles.ToString(), "Present"),
            (_stats.MissingFiles.ToString(), "Missing"),
            (FormatSize(_stats.TotalSizeBytes), "Total size"),
            (_stats.HashedFiles.ToString(), "Content-hashed"),
            (_stats.DuplicateGroups.ToString(), $"Duplicate groups ({_stats.DuplicateFiles} files)"),
            (_tags.Count.ToString(), "Tags"),
            (_roots.Count.ToString(), "Library roots")
        };

        foreach (var row in cards.Chunk(3))
        {
            view.Child(
                Div()
                    .FlexRow()
                    .Gap(10)
                    .WFull()
                    .Children(row.Select(card => BuildStatCard(card.Value, card.Label, surfaceBg, borderColor, textMuted))));
        }

        view.Child(Div().TextSize(14).FontSemiBold().Py(4).Child("Files by extension"));
        foreach (var ext in _extensionStats.Take(30))
        {
            view.Child(
                Div()
                    .FlexRow()
                    .ItemsCenter()
                    .JustifyBetween()
                    .WFull()
                    .Px(4)
                    .Py(6)
                    .BorderB(1)
                    .BorderColor(borderColor)
                    .TextSize(12)
                    .Child(Div().FontSemiBold().Child(string.IsNullOrEmpty(ext.Extension) ? "(none)" : ext.Extension))
                    .Child(Div().TextColor(textMuted).Child($"{ext.FileCount} files | {FormatSize(ext.SizeBytes)}")));
        }
        return view;
    }

    private static Div BuildStatCard(string value, string label, Hsla surfaceBg, Hsla borderColor, Hsla textMuted) =>
        Div()
            .FlexCol()
            .W(190)
            .P(12)
            .Gap(2)
            .Rounded(6)
            .Bg(surfaceBg)
            .Border(1)
            .BorderColor(borderColor)
            .Child(Div().TextSize(18).FontBold().Child(value))
            .Child(Div().TextSize(11).TextColor(textMuted).Child(label));

    private Div BuildTagGraphView(
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var view = Div().FlexCol().FlexGrow().WFull().Gap(6).P(12).OverflowScroll().ScrollKey("tag-graph");
        view.Child(Div().TextSize(16).FontSemiBold().Child("Tag Graph"));
        view.Child(Div().TextSize(12).TextColor(textMuted).Child(
            $"{_tags.Count} tag(s) — click a tag to filter the library."));

        if (_tags.Count == 0)
        {
            view.Child(Div().TextSize(13).TextColor(textMuted).Child("No tags yet."));
            return view;
        }

        foreach (var tag in _tags.OrderByDescending(t => t.FileCount).Take(60))
        {
            var captured = tag;
            var isActive = _activeTagId == tag.Id;
            view.Child(
                Div()
                    .FlexRow()
                    .ItemsCenter()
                    .JustifyBetween()
                    .WFull()
                    .Px(10)
                    .Py(7)
                    .Rounded(6)
                    .Border(1)
                    .TextSize(13)
                    .When(isActive, d => d.Bg(primaryTint).BorderColor(primary).TextColor(primary).FontSemiBold())
                    .When(!isActive, d => d.Bg(surfaceBg).BorderColor(borderColor))
                    .CursorPointer()
                    .OnClick(() =>
                    {
                        _activeTagId = _activeTagId == captured.Id ? null : captured.Id;
                        _activeSection = "All Media";
                    })
                    .Child(Div().Child(tag.Category is { Length: > 0 } cat ? $"# {tag.Name}  ({cat})" : $"# {tag.Name}"))
                    .Child(Div().TextSize(11).TextColor(textMuted).Child($"{tag.FileCount} file(s)")));
        }
        return view;
    }

    private Div BuildSettingsView(
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var view = Div().FlexCol().FlexGrow().WFull().Gap(12).P(12).OverflowScroll().ScrollKey("settings");
        view.Child(Div().TextSize(16).FontSemiBold().Child("Settings"));

        // Appearance
        view.Child(
            Div()
                .FlexCol()
                .WFull()
                .Gap(8)
                .P(12)
                .Rounded(6)
                .Bg(surfaceBg)
                .Border(1)
                .BorderColor(borderColor)
                .Child(Div().TextSize(11).FontSemiBold().TextColor(textMuted).Child("APPEARANCE"))
                .Child(
                    Div()
                        .FlexRow()
                        .Gap(6)
                        .Child(BuildSettingsToggle("Dark", _darkTheme, surfaceBg, borderColor, textMuted, primary, primaryTint, () => _darkTheme = true))
                        .Child(BuildSettingsToggle("Light", !_darkTheme, surfaceBg, borderColor, textMuted, primary, primaryTint, () => _darkTheme = false))));

        // Library roots
        var rootsCard = Div()
            .FlexCol()
            .WFull()
            .Gap(6)
            .P(12)
            .Rounded(6)
            .Bg(surfaceBg)
            .Border(1)
            .BorderColor(borderColor)
            .Child(Div().TextSize(11).FontSemiBold().TextColor(textMuted).Child($"LIBRARY ROOTS ({_roots.Count})"));
        if (_roots.Count == 0)
        {
            rootsCard.Child(Div().TextSize(12).TextColor(textMuted).Child(
                "No folders added. Add library folders from the Blazor app's Settings."));
        }
        else
        {
            foreach (var root in _roots)
            {
                var rootPath = root.Path;
                var count = _allFiles.Count(f => f.Path.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase));
                rootsCard.Child(
                    Div()
                        .FlexRow()
                        .ItemsCenter()
                        .JustifyBetween()
                        .WFull()
                        .TextSize(12)
                        .Child(Div().Child(rootPath))
                        .Child(Div().TextSize(11).TextColor(textMuted).Child($"{count} file(s)")));
            }
        }
        view.Child(rootsCard);

        // Refresh
        view.Child(
            Div()
                .FlexRow()
                .Gap(6)
                .Child(
                    Div()
                        .Px(10)
                        .Py(4)
                        .Rounded(5)
                        .Bg(primaryTint)
                        .Border(1)
                        .BorderColor(primary)
                        .TextSize(12)
                        .TextColor(primary)
                        .FontSemiBold()
                        .CursorPointer()
                        .OnClick(() => RefreshLibraryData())
                        .Child("Refresh library")));
        return view;
    }

    private Div BuildSettingsToggle(
        string label,
        bool active,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint,
        Action onClick) =>
        Div()
            .Px(10)
            .Py(4)
            .Rounded(5)
            .TextSize(12)
            .Border(1)
            .When(active, d => d.Bg(primaryTint).BorderColor(primary).TextColor(primary).FontSemiBold())
            .When(!active, d => d.Bg(surfaceBg).BorderColor(borderColor).TextColor(textMuted))
            .CursorPointer()
            .OnClick(onClick)
            .Child(label);

    private IElement BuildPreviewContent(Hsla textMuted)
    {
        if (_selectedFile is not null && IsImageFile(_selectedFile))
        {
            var img = Img(_selectedFile.Path);
            img.Style.Width = Length.Px(Math.Max(50f, _inspectorWidth - 26f));
            img.Style.Height = Length.Px(180);
            return img;
        }

        return Div()
            .TextSize(12)
            .TextColor(textMuted)
            .Child(_selectedFile is null ? "No file selected" : Path.GetFileName(_selectedFile.Path));
    }

    private Div BuildFileTagsSection(
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var section = Div()
            .FlexCol()
            .WFull()
            .Gap(6)
            .Child(Div().TextSize(11).FontSemiBold().TextColor(textMuted).Child("TAGS"));

        var selected = _selectedFile;
        if (selected is null)
        {
            return section.Child(Div().TextSize(12).TextColor(textMuted).Child("Select a media file to view its tags."));
        }

        if (selected.Tags.Count == 0)
        {
            section.Child(Div().TextSize(12).TextColor(textMuted).Child("No tags"));
        }
        else
        {
            foreach (var row in selected.Tags.Chunk(3))
            {
                section.Child(
                    Div()
                        .FlexRow()
                        .Gap(4)
                        .WFull()
                        .Children(row.Select(tag =>
                        {
                            var captured = tag;
                            return Div()
                                .Px(8)
                                .Py(3)
                                .Rounded(4)
                                .Bg(primaryTint)
                                .TextSize(11)
                                .TextColor(primary)
                                .FontSemiBold()
                                .CursorPointer()
                                .OnClick(() =>
                                {
                                    _fileTagsRepo?.RemoveTagFromFile(selected.Id, captured.Id);
                                    selected.Tags.RemoveAll(t => t.Id == captured.Id);
                                })
                                .Child($"{tag.Name} x");
                        })));
            }
        }

        var available = _tags.Where(t => selected.Tags.All(s => s.Id != t.Id)).Take(6).ToList();
        if (available.Count > 0)
        {
            section.Child(Div().TextSize(11).FontSemiBold().TextColor(textMuted).Py(2).Child("ADD TAG"));
            foreach (var row in available.Chunk(3))
            {
                section.Child(
                    Div()
                        .FlexRow()
                        .Gap(4)
                        .WFull()
                        .Children(row.Select(tag =>
                        {
                            var captured = tag;
                            return Div()
                                .Px(8)
                                .Py(3)
                                .Rounded(4)
                                .Bg(surfaceBg)
                                .Border(1)
                                .BorderColor(borderColor)
                                .TextSize(11)
                                .TextColor(textMuted)
                                .CursorPointer()
                                .OnClick(() =>
                                {
                                    _fileTagsRepo?.AddTagToFile(selected.Id, captured.Id);
                                    selected.Tags.Add(captured);
                                })
                                .Child($"+ {tag.Name}");
                        })));
            }
        }

        return section;
    }

    private static bool IsImageFile(FileEntry file) =>
        SupportedFormats.GetKind(Path.GetExtension(file.Path)) == MediaKind.Image;

    private static string KindLabel(FileEntry file) =>
        SupportedFormats.GetKind(Path.GetExtension(file.Path)) switch
        {
            MediaKind.Image => "IMAGE",
            MediaKind.Video => "VIDEO",
            _ => "FILE"
        };

    private static string Truncate(string text, int maxChars) =>
        text.Length <= maxChars ? text : $"{text[..(maxChars - 1)]}...";

    private Div BuildToolbarToggle(
        string mode,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var active = _viewMode == mode;
        return Div()
            .Px(8)
            .Py(3)
            .Rounded(5)
            .TextSize(11)
            .Border(1)
            .When(active, d => d.Bg(primaryTint).BorderColor(primary).TextColor(primary).FontSemiBold())
            .When(!active, d => d.Bg(surfaceBg).BorderColor(borderColor).TextColor(textMuted))
            .CursorPointer()
            .OnClick(() => _viewMode = mode)
            .Child(mode);
    }

    private Div BuildInspectorPanel(
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla mediaBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint) =>
        Div()
            .FlexCol()
            .W(_inspectorWidth)
            .MinW(200)
            .HFull()
            .Bg(panelBg)
            .OverflowHidden()
            // Inspector header (matches 38px toolbar height)
            .Child(
                Div()
                    .FlexRow()
                    .ItemsCenter()
                    .WFull()
                    .H(38)
                    .Px(12)
                    .BorderB(1)
                    .BorderColor(borderColor)
                    .TextSize(13)
                    .FontSemiBold()
                    .Child("Inspector"))
            // Body
            .Child(
                Div()
                    .FlexCol()
                    .FlexGrow()
                    .WFull()
                    .P(12)
                    .Gap(12)
                    // Preview matte (--media-bg)
                    .Child(
                        Div()
                            .FlexCol()
                            .WFull()
                            .H(180)
                            .Rounded(6)
                            .Bg(mediaBg)
                            .Border(1)
                            .BorderColor(borderColor)
                            .ItemsCenter()
                            .JustifyCenter()
                            .TextSize(12)
                            .TextColor(textMuted)
                            .Child(BuildPreviewContent(textMuted)))
                    // Metadata card
                    .Child(
                        Div()
                            .FlexCol()
                            .WFull()
                            .P(12)
                            .Gap(6)
                            .Rounded(6)
                            .Bg(surfaceBg)
                            .Border(1)
                            .BorderColor(borderColor)
                            .Child(Div().TextSize(11).FontSemiBold().TextColor(textMuted).Child("DETAILS"))
                            .When(_selectedFile is null, d => d.Child(
                                Div().TextSize(12).TextColor(textMuted).Child("Select a media file to view properties, rating, and tags.")))
                            .When(_selectedFile is not null, d => d
                                .Child(Div().TextSize(12).FontSemiBold().Child(Path.GetFileName(_selectedFile!.Path)))
                                .Child(Div().TextSize(11).TextColor(textMuted).Child(FormatSize(_selectedFile.Size)))
                                .Child(
                                    Div()
                                        .FlexRow()
                                        .Gap(4)
                                        .Children(Enumerable.Range(1, 5).Select(star =>
                                        {
                                            var filled = (_selectedFile.Rating ?? 0) >= star;
                                            return Div()
                                                .Px(6)
                                                .Py(2)
                                                .Rounded(4)
                                                .TextSize(11)
                                                .When(filled, b => b.Bg(primaryTint).TextColor(primary).FontBold())
                                                .When(!filled, b => b.Bg(panelBg).TextColor(textMuted))
                                                .CursorPointer()
                                                .OnClick(() =>
                                                {
                                                    var next = _selectedFile.Rating == star ? (int?)null : star;
                                                    _filesRepo?.SetRating(_selectedFile.Id, next);
                                                    _selectedFile.Rating = next;
                                                })
                                                .Child(star.ToString());
                                        })))
                                .Child(BuildFileTagsSection(panelBg, surfaceBg, borderColor, textMuted, primary, primaryTint)))));

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024d:0.0} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024d * 1024d):0.0} MB";
        return $"{bytes / (1024d * 1024d * 1024d):0.0} GB";
    }
}
