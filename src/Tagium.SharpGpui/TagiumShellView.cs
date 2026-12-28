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

    private List<LibraryRoot> _roots = [];
    private List<FileEntry> _allFiles = [];
    private List<Tag> _tags = [];
    private FileEntry? _selectedFile;

    private string _activeSection = "All Media";
    private string? _activeFolderPath;
    private Guid? _activeTagId;
    private string _searchQuery = "";
    private bool _searchFocused;
    private string _viewMode = "Grid";
    private bool _darkTheme = true;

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
        TagRepository? tagsRepo = null)
    {
        _rootsRepo = rootsRepo;
        _filesRepo = filesRepo;
        _tagsRepo = tagsRepo;
        RefreshLibraryData();
    }

    public void RefreshLibraryData()
    {
        try
        {
            _roots = _rootsRepo?.GetAll() ?? [];
            _allFiles = _filesRepo?.GetFilesWithTags(SortBy.Name, SortDirection.Asc) ?? [];
            _tags = _tagsRepo?.GetAll() ?? [];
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

        var filtered = GetFilteredFiles();

        return Div()
            .FlexRow()
            .SizeFull()
            .Bg(bgColor)
            .TextColor(textColor)
            .OverflowHidden()
            // 1. Left sidebar-panel (220px, --panel-bg)
            .Child(BuildSidebar(panelBg, surfaceBg, borderColor, textMuted, primary, primaryTint))
            // 2. Center content-panel (flex: 1, --bg-color)
            .Child(BuildContentPanel(window, filtered, bgColor, panelBg, surfaceBg, borderColor, textMuted, primary, primaryTint))
            // 3. Right inspector-panel (320px, --panel-bg)
            .Child(BuildInspectorPanel(panelBg, surfaceBg, mediaBg, borderColor, textMuted, primary, primaryTint));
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
            .W(220)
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
            .Child(
                filtered.Count == 0
                    ? Div()
                        .FlexCol()
                        .FlexGrow()
                        .WFull()
                        .ItemsCenter()
                        .JustifyCenter()
                        .Gap(8)
                        .P(24)
                        .OverflowScroll()
                        .Child(Div().TextSize(16).FontSemiBold().Child(_activeSection))
                        .Child(
                            Div()
                                .TextSize(13)
                                .TextColor(textMuted)
                                .Child($"Showing {_viewMode.ToLowerInvariant()} view — add library folders in Settings to index media."))
                    : Div()
                        .FlexCol()
                        .FlexGrow()
                        .WFull()
                        .Gap(6)
                        .P(12)
                        .OverflowScroll()
                        .Children(filtered.Take(40).Select(file =>
                        {
                            var isSelected = _selectedFile?.Id == file.Id;
                            return Div()
                                .FlexRow()
                                .ItemsCenter()
                                .JustifyBetween()
                                .WFull()
                                .Px(12)
                                .Py(8)
                                .Rounded(6)
                                .Border(1)
                                .When(isSelected, d => d.Bg(primaryTint).BorderColor(primary))
                                .When(!isSelected, d => d.Bg(surfaceBg).BorderColor(borderColor))
                                .CursorPointer()
                                .OnClick(() => _selectedFile = file)
                                .Child(Div().TextSize(13).Child(Path.GetFileName(file.Path)))
                                .Child(Div().TextSize(11).TextColor(textMuted).Child(FormatSize(file.Size)));
                        })))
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
                    .Child($"{filtered.Count} items")
                    .Child($"SharpGpui · {window.PlatformWindow.RenderBackend.Name}"));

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
            .W(320)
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
                            .Child(_selectedFile is null ? "No file selected" : Path.GetFileName(_selectedFile.Path)))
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
                                        }))))));

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024d:0.0} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024d * 1024d):0.0} MB";
        return $"{bytes / (1024d * 1024d * 1024d):0.0} GB";
    }
}
