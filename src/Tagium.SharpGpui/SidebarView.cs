using System.Globalization;
using SharpGpui;
using Tagium.Core.Files;
using Tagium.Core.Library;
using Tagium.Core.Settings;
using Tagium.Core.Tags;
using static SharpGpui.Elements;

namespace Tagium.SharpGpui;

/// <summary>
/// Renders the Blazor-compatible left pane and owns sidebar-local UI state.
/// Workspace and library filters are shared through <see cref="ShellNavigationState"/>.
/// </summary>
public sealed class SidebarView
{
    private readonly FileRepository? _filesRepo;
    private readonly Tagium.Core.Settings.SettingsManager? _settingsManager;
    private readonly ShellNavigationState _navigation;

    private IReadOnlyList<LibraryRoot> _roots = [];
    private IReadOnlyList<Tag> _tags = [];
    private List<FolderNode> _folderRoots = [];
    private readonly TextEditingState _tagFilterEditor = new();
    private FocusHandle? _tagSearchFocusHandle;
    private bool _tagSearchOpen;
    private bool _tagSearchFocused;

    public bool IsTagSearchOpen => _tagSearchOpen;
    public bool IsTagSearchFocused => _tagSearchFocused;
    internal FocusHandle? TagSearchFocusHandle => _tagSearchFocusHandle;
    private string TagFilter => _tagFilterEditor.Text;

    public SidebarView(
        FileRepository? filesRepo,
        Tagium.Core.Settings.SettingsManager? settingsManager,
        ShellNavigationState navigation)
    {
        _filesRepo = filesRepo;
        _settingsManager = settingsManager;
        _navigation = navigation;
    }

    public InterfaceStyle ActiveInterfaceStyle => _settingsManager is null
        ? InterfaceStyle.Classic
        : _settingsManager.Current.InterfaceStyle;

    /// <summary>Raised when the sidebar text input takes focus.</summary>
    public event Action? TagSearchActivated;

    public void RefreshData(IReadOnlyList<LibraryRoot> roots, IReadOnlyList<Tag> tags)
    {
        _roots = roots;
        _tags = tags;
        RefreshFolderTree();
    }

    public void ClearTagSearchFocus() => _tagSearchFocused = false;

    public void SetTagSearchFocus(bool focused) => _tagSearchFocused = focused;

    private void NotifyTagSearchActivated() => TagSearchActivated?.Invoke();

    private TagSidebarDisplayMode SidebarTagStyle => _settingsManager is null
        ? TagSidebarDisplayMode.Pill
        : _settingsManager.Current.TagSidebarStyle;

    private InterfaceCornerStyle SidebarCornerStyle => _settingsManager is null
        ? InterfaceCornerStyle.Default
        : _settingsManager.Current.CornerStyle;

    private ComponentDensity SidebarDensity => _settingsManager is null
        ? ComponentDensity.Compact
        : _settingsManager.Current.Density;

    private bool SidebarShowEmojis => _settingsManager is null || _settingsManager.Current.ShowEmojis;

    private float SidebarRadiusSmall => SidebarCornerStyle switch
    {
        InterfaceCornerStyle.Sharp => 0,
        InterfaceCornerStyle.Subtle => 2,
        InterfaceCornerStyle.Rounded => 8,
        _ => 4
    };

    private float SidebarRadiusMedium => SidebarCornerStyle switch
    {
        InterfaceCornerStyle.Sharp => 0,
        InterfaceCornerStyle.Subtle => 4,
        InterfaceCornerStyle.Rounded => 12,
        _ => 6
    };

    private readonly record struct SidebarPalette(
        Hsla Panel,
        Hsla Surface,
        Hsla Background,
        Hsla Border,
        Hsla Text,
        Hsla Muted,
        Hsla Primary,
        Hsla PrimaryTint,
        Hsla Hover,
        Hsla Folder,
        Hsla Warning,
        Hsla OnPrimary);

    /// <summary>
    /// Recreates the enabled, non-nested root list used by FolderSidebar. Expansion
    /// state and already-loaded children survive a library refresh, as they do in Blazor.
    /// </summary>
    private void RefreshFolderTree()
    {
        var roots = _roots
            .Where(root => root.IsEnabled)
            .OrderBy(root => root.Path.Length)
            .ToList();
        var pruned = new List<LibraryRoot>();

        foreach (var root in roots)
        {
            var isNested = pruned.Any(parent =>
                root.Path.StartsWith(parent.Path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(root.Path, parent.Path, StringComparison.OrdinalIgnoreCase));
            if (!isNested)
            {
                pruned.Add(root);
            }
        }

        var previous = _folderRoots;
        _folderRoots = pruned.Select(root =>
        {
            var existing = previous.FirstOrDefault(node =>
                string.Equals(node.Path, root.Path, StringComparison.OrdinalIgnoreCase));
            return new FolderNode
            {
                Path = root.Path,
                Name = GetFolderName(root.Path),
                IsExpanded = existing?.IsExpanded ?? false,
                Children = existing?.Children ?? [],
                ChildrenLoaded = existing?.ChildrenLoaded ?? false
            };
        }).ToList();
    }

    private static string GetFolderName(string path)
    {
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? path : name;
    }

    private void ToggleFolder(FolderNode node)
    {
        var canExpand = node.Children.Count > 0 || !node.ChildrenLoaded;
        if (!node.IsExpanded && !canExpand)
        {
            return;
        }

        node.IsExpanded = !node.IsExpanded;
        if (node.IsExpanded && !node.ChildrenLoaded)
        {
            LoadFolderChildren(node);
        }
    }

    private void LoadFolderChildren(FolderNode node)
    {
        try
        {
            List<string> paths = _filesRepo?.GetSubfolders(node.Path) ?? [];
            node.Children = paths.Select(path => new FolderNode
            {
                Path = path,
                Name = GetFolderName(path)
            }).ToList();
            node.ChildrenLoaded = true;
        }
        catch
        {
            // Leave the node unloaded so a later expansion can retry, matching
            // FolderSidebar's behavior when the library is temporarily unavailable.
            node.ChildrenLoaded = false;
        }
    }

    private void SwitchView(AppView view)
    {
        _tagSearchFocused = false;
        _navigation.SwitchView(view);
    }

    private void ShowAllFiles()
    {
        _tagSearchFocused = false;
        _navigation.ShowAllFiles();
    }

    private void ShowMissingFiles()
    {
        _tagSearchFocused = false;
        _navigation.ShowMissingFiles();
    }

    private void SelectFolder(FolderNode node)
    {
        _tagSearchFocused = false;
        _navigation.SelectFolder(node);
    }

    private void SelectTag(Tag tag)
    {
        _tagSearchFocused = false;
        _navigation.SelectTag(tag);
    }

    private IReadOnlyList<Tag> FilteredSidebarTags => string.IsNullOrWhiteSpace(TagFilter)
        ? _tags
        : TagOrdering.ByShortestName(_tags.Where(tag =>
            tag.Name.Contains(TagFilter.Trim(), StringComparison.OrdinalIgnoreCase)));

    /// <summary>Handles navigation, selection, deletion, clipboard, and undo shortcuts.</summary>
    public bool HandleTagSearchKeyDown(Window window, KeyDownEvent evt)
    {
        if (!_tagSearchFocused)
        {
            return false;
        }

        if (evt.Keystroke.Key == "Escape")
        {
            _tagSearchOpen = false;
            _tagSearchFocused = false;
            _tagFilterEditor.Reset("");
            window.Focus(null);
            window.Refresh();
            return true;
        }

        // Tab is focus navigation owned by ShellView, not text insertion.
        if (evt.Keystroke.Key == "Tab")
        {
            return false;
        }

        var result = _tagFilterEditor.HandleKeyDown(evt, window.PlatformWindow as ITextClipboard);
        if (result == TextEditKeyResult.NotHandled && window.PlatformWindow is not ITextInputPlatformWindow)
        {
            var key = evt.Keystroke.Key;
            var legacyText = key == "Space"
                ? " "
                : key.Length == 1 ? evt.Keystroke.Modifiers.Shift ? key : key.ToLowerInvariant() : null;
            _tagFilterEditor.InsertText(legacyText);
        }
        window.Refresh();
        // Keep the sidebar input modal to the keyboard while it has focus, as before.
        return true;
    }

    public bool HandleTagSearchTextInput(Window window, TextInputEvent evt)
    {
        if (!_tagSearchFocused)
        {
            return false;
        }

        if ((evt.Modifiers.Control || evt.Modifiers.Platform) && !evt.Modifiers.Alt)
        {
            return true;
        }

        _tagFilterEditor.InsertText(evt.Text);
        window.Refresh();
        return true;
    }

    public void FocusTagSearch(Window window)
    {
        _tagSearchOpen = true;
        _tagSearchFocused = true;
        _tagSearchFocusHandle ??= window.NewFocusHandle();
        window.Focus(_tagSearchFocusHandle);
        NotifyTagSearchActivated();
        window.Refresh();
    }

    private void ToggleTagSearch(Window? window)
    {
        _tagSearchOpen = !_tagSearchOpen;
        _tagSearchFocused = _tagSearchOpen;
        if (_tagSearchOpen)
        {
            if (window is not null)
            {
                _tagSearchFocusHandle ??= window.NewFocusHandle();
                window.Focus(_tagSearchFocusHandle);
            }
            NotifyTagSearchActivated();
        }
        else
        {
            _tagFilterEditor.Reset("");
            if (window is not null && _tagSearchFocusHandle is not null && window.IsFocused(_tagSearchFocusHandle))
            {
                window.Focus(null);
            }
        }
        window?.Refresh();
    }

    private void ClearTagFilter(Window? window)
    {
        _tagFilterEditor.Reset("");
        _tagSearchFocused = true;
        if (window is not null)
        {
            _tagSearchFocusHandle ??= window.NewFocusHandle();
            window.Focus(_tagSearchFocusHandle);
        }
        NotifyTagSearchActivated();
        window?.Refresh();
    }

    public Div Render(
        float sidebarWidth,
        bool darkTheme,
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla bgColor,
        Hsla borderColor,
        Hsla textColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint,
        Window? window = null)
    {
        var palette = new SidebarPalette(
            Panel: panelBg,
            Surface: surfaceBg,
            Background: bgColor,
            Border: borderColor,
            Text: textColor,
            Muted: textMuted,
            Primary: primary,
            PrimaryTint: primaryTint,
            Hover: darkTheme ? Hsla.White.Alpha(0.07f) : Hsla.Black.Alpha(0.06f),
            Folder: darkTheme ? Hsla.FromHex(0xFFCA28) : Hsla.FromHex(0xE65100),
            Warning: darkTheme ? Hsla.FromHex(0xFF9800) : Hsla.FromHex(0xF57C00),
            OnPrimary: darkTheme ? Hsla.FromHex(0x121212) : Hsla.White);
        var style = ActiveInterfaceStyle;

        var sidebar = Div()
            .FlexCol()
            .W(sidebarWidth)
            .MinW(150)
            .HFull()
            .Bg(panelBg)
            .TextColor(textColor)
            .OverflowHidden();

        // Fluent paints its own divider on the panel in addition to the splitter.
        if (style == InterfaceStyle.Windows11)
        {
            sidebar.BorderR(1).BorderColor(borderColor.Alpha(0.82f));
        }

        if (style != InterfaceStyle.Classic)
        {
            sidebar.Child(BuildPrimaryNavigation(style, palette));
        }

        sidebar.Child(_navigation.CurrentView == AppView.Folders
            ? BuildFolderSidebar(style, palette, window)
            : BuildTagSidebar(style, palette, window));
        return sidebar;
    }

    private Div BuildPrimaryNavigation(InterfaceStyle style, SidebarPalette c)
    {
        var windows = style == InterfaceStyle.Windows11;
        var layer1 = FluentLayer1(c);
        var nav = Div()
            .FlexCol()
            .WFull()
            .Bg(windows ? layer1 : c.Panel);

        if (windows)
        {
            nav.PL(8).PR(8).PT(16).PB(14)
                .Gap(2)
                .BorderB(1)
                .BorderColor(c.Border.Alpha(0.82f));
        }
        else
        {
            nav.PL(10).PR(10).PT(20);
        }

        var heading = Div()
            .WFull()
            .FontSemiBold()
            .TextColor(c.Muted)
            .Child("Library");
        if (windows)
        {
            heading.H(26).PL(12).PR(12).PB(10).TextSize(12);
        }
        else
        {
            heading.H(19).PL(8).PR(8).PB(6).TextSize(11);
        }
        nav.Child(heading);

        nav.Child(BuildPrimaryNavRow(
            style, AppView.Files, "Files", color => BuildFilesIcon(color, 15), c));
        nav.Child(BuildPrimaryNavRow(
            style, AppView.Folders, "Folders", color => BuildFolderIcon(color, 15), c));
        nav.Child(BuildPrimaryNavRow(
            style, AppView.Tags, "Tags", color => BuildTagsIcon(color, 15), c));
        return nav;
    }

    private Div BuildPrimaryNavRow(
        InterfaceStyle style,
        AppView view,
        string label,
        Func<Hsla, Div> iconFactory,
        SidebarPalette c)
    {
        var windows = style == InterfaceStyle.Windows11;
        var active = _navigation.CurrentView == view;
        var iconColor = style == InterfaceStyle.MacOS
            ? c.Folder
            : active ? c.Primary : c.Muted;
        var row = Div()
            .FlexRow()
            .ItemsCenter()
            .WFull()
            .H(windows ? 40 : 28)
            .Rounded(windows ? 4 : SidebarRadiusMedium)
            .OnClick(() => SwitchView(view));

        if (active)
        {
            row.Bg(windows ? Mix(c.Primary, 0.12f, FluentLayer1(c), 0.88f) : c.Hover);
        }

        if (windows)
        {
            // The active indicator is an inset 3px bar, not a border around the row.
            row.Child(Div()
                .W(3)
                .H(20)
                .Rounded(2)
                .Bg(active ? c.Primary : Hsla.Transparent));
            var content = Div()
                .FlexRow()
                .ItemsCenter()
                .FlexGrow()
                .HFull()
                .Gap(12)
                .PL(9)
                .PR(12);
            content.Child(BuildIconSlot(iconFactory(iconColor), 15));
            content.Child(Div()
                .FlexGrow()
                .OverflowHidden()
                .TextSize(14)
                .TextColor(c.Text)
                .When(active, d => d.FontSemiBold())
                .Child(label));
            row.Child(content);
        }
        else
        {
            row.Gap(8).PL(8).PR(8).TextSize(12).TextColor(c.Text);
            row.Child(Div().W(16).ItemsCenter().JustifyCenter().Child(iconFactory(iconColor)));
            row.Child(Div().FlexGrow().OverflowHidden().Child(label));
        }
        return row;
    }

    private Div BuildTagSidebar(InterfaceStyle style, SidebarPalette c, Window? window)
    {
        var header = BuildSidebarHeader(
            style == InterfaceStyle.Classic ? "Tags" : "Filters",
            style,
            c,
            withTagSearch: true,
            window: window);
        var list = Div()
            .FlexCol()
            .FlexGrow()
            .WFull()
            .OverflowScroll()
            .ScrollKey("tag-sidebar-list");
        SetListPadding(list, style, c);

        var allFilesActive = _navigation.CurrentView == AppView.Files
            && string.IsNullOrEmpty(_navigation.SearchQuery)
            && _navigation.ActiveTagId is null
            && !_navigation.MissingOnly;
        list.Child(BuildSystemRow(
            "All Files",
            color => BuildFolderIcon(color, 14),
            allFilesActive,
            ShowAllFiles,
            style,
            c));
        list.Child(BuildSystemRow(
            "Missing Files",
            color => BuildWarningIcon(color, 14),
            _navigation.CurrentView == AppView.Files && _navigation.MissingOnly,
            ShowMissingFiles,
            style,
            c,
            warning: true));

        list.Child(style == InterfaceStyle.Classic
            ? BuildClassicDivider(c)
            : BuildTagsSectionLabel(style, c));

        var filteredTags = FilteredSidebarTags;
        foreach (var tag in filteredTags)
        {
            list.Child(BuildTagRow(tag, style, c));
        }

        if (!string.IsNullOrWhiteSpace(TagFilter) && filteredTags.Count == 0)
        {
            list.Child(Div()
                .FlexRow()
                .WFull()
                .H(31)
                .ItemsCenter()
                .JustifyCenter()
                .Px(12)
                .TextSize(11)
                .TextColor(c.Muted)
                .Child("No matching tags."));
        }

        return Div()
            .FlexCol()
            .FlexGrow()
            .WFull()
            .Bg(c.Panel)
            .TextColor(c.Text)
            .Child(header)
            .Child(list);
    }

    private Div BuildFolderSidebar(InterfaceStyle style, SidebarPalette c, Window? window)
    {
        var root = Div()
            .FlexCol()
            .FlexGrow()
            .WFull()
            .Bg(c.Panel)
            .TextColor(c.Text)
            .Child(BuildSidebarHeader("Folders", style, c, withTagSearch: false, window: window));
        var list = Div()
            .FlexCol()
            .FlexGrow()
            .WFull()
            .OverflowScroll()
            .ScrollKey("folder-sidebar-list");
        SetListPadding(list, style, c);

        if (_folderRoots.Count == 0)
        {
            list.Child(Div()
                .FlexRow()
                .WFull()
                .P(16)
                .ItemsCenter()
                .JustifyCenter()
                .TextSize(12)
                .TextColor(c.Muted)
                .Child("No managed folders. Add one in settings."));
        }
        else
        {
            foreach (var node in _folderRoots)
            {
                list.Child(BuildFolderNode(node, 1, style, c));
            }
        }

        return root.Child(list);
    }

    private Div BuildSidebarHeader(
        string title,
        InterfaceStyle style,
        SidebarPalette c,
        bool withTagSearch,
        Window? window)
    {
        var classic = style == InterfaceStyle.Classic;
        var windows = style == InterfaceStyle.Windows11;
        var header = Div().FlexCol().WFull().Bg(c.Panel);
        if (classic)
        {
            header.PL(16).PR(16).PT(12).PB(12).BorderB(1).BorderColor(c.Border);
        }
        else if (windows)
        {
            header.PL(16).PR(16).PT(18).PB(10);
        }
        else
        {
            header.PL(16).PR(16).PT(19).PB(5);
        }

        var displayTitle = classic ? title.ToUpperInvariant() : title;
        var titleSize = windows ? 15 : classic ? 11 : 12;
        var titleColor = classic || style == InterfaceStyle.MacOS ? c.Muted : c.Text;

        if (!withTagSearch)
        {
            var label = Div()
                .WFull()
                .H(windows ? 22 : classic ? 14 : 15)
                .TextSize(titleSize)
                .FontSemiBold()
                .TextColor(titleColor)
                .Child(displayTitle);
            return header.Child(label);
        }

        var row = Div()
            .FlexRow()
            .ItemsCenter()
            .JustifyBetween()
            .WFull()
            .H(26);
        row.Child(Div()
            .TextSize(titleSize)
            .FontSemiBold()
            .TextColor(titleColor)
            .Child(displayTitle));
        row.Child(BuildTagSearchToggle(style, c, window));
        header.Child(row);

        if (_tagSearchOpen)
        {
            header.Child(Div().H(8));
            header.Child(BuildTagSearchInput(style, c, window));
        }
        return header;
    }

    private Div BuildTagSearchToggle(InterfaceStyle style, SidebarPalette c, Window? window)
    {
        var open = _tagSearchOpen;
        return Div()
            .FlexRow()
            .W(26)
            .H(26)
            .ItemsCenter()
            .JustifyCenter()
            .Rounded(SidebarRadiusSmall)
            .Border(1)
            .BorderColor(open ? c.Border : Hsla.Transparent)
            .When(open, d => d.Bg(c.Surface).TextColor(c.Text))
            .When(!open, d => d.TextColor(c.Muted))
            .OnClick(() => ToggleTagSearch(window))
            .Child(open ? "×" : "⌕");
    }

    private Div BuildTagSearchInput(InterfaceStyle style, SidebarPalette c, Window? window)
    {
        var windows = style == InterfaceStyle.Windows11;
        var mac = style == InterfaceStyle.MacOS;
        var height = windows ? 32 : mac ? 30 : 26;
        var fontSize = windows ? 14 : 12;
        var input = Div()
            .FlexRow()
            .ItemsCenter()
            .WFull()
            .H(height)
            .Rounded(windows ? 4 : mac ? SidebarRadiusMedium : SidebarRadiusSmall)
            .Border(1)
            .BorderColor(_tagSearchFocused ? c.Primary : c.Border)
            .Bg(_tagSearchFocused
                ? c.Surface
                : windows ? FluentLayer2(c) : mac ? c.Surface : c.Background)
            .PL(9)
            .PR(4)
            .CursorPointer();

        if (window is not null)
        {
            _tagSearchFocusHandle ??= window.NewFocusHandle();
            input.Focusable(_tagSearchFocusHandle);
        }
        input.OnMouseDown(evt =>
        {
            if (window is not null)
            {
                MoveTagSearchCaret(window, evt.Position, input, evt.Modifiers.Shift, fontSize);
            }
        });
        input.OnDrag(evt =>
        {
            if (window is not null)
            {
                MoveTagSearchCaret(window, evt.Position, input, true, fontSize);
            }
        });
        input.OnClick(() =>
        {
            _tagSearchFocused = true;
            if (window is not null)
            {
                _tagSearchFocusHandle ??= window.NewFocusHandle();
                window.Focus(_tagSearchFocusHandle);
            }
            NotifyTagSearchActivated();
        });

        input.Child(Div()
            .W(10)
            .ItemsCenter()
            .JustifyCenter()
            .TextSize(fontSize)
            .TextColor(c.Muted)
            .Child("⌕"));
        input.Child(Div().W(9));

        var hasFilter = TagFilter.Length > 0;
        input.Child(TextInputRenderer.Render(
            _tagFilterEditor,
            _tagSearchFocused,
            "Filter tags...",
            c.Text,
            c.Muted,
            c.Primary.Alpha(0.25f),
            c.Primary,
            fontSize).FlexGrow());
        input.Child(Div().W(4));

        var clear = Div()
            .FlexRow()
            .W(22)
            .H(22)
            .ItemsCenter()
            .JustifyCenter()
            .Rounded(SidebarRadiusSmall)
            .TextSize(14)
            .TextColor(c.Muted)
            .Child("×");
        if (hasFilter)
        {
            clear.OnClick(() => ClearTagFilter(window));
        }
        input.Child(clear);
        return input;
    }

    private void MoveTagSearchCaret(
        Window window,
        Point position,
        Div input,
        bool extendSelection,
        float fontSize)
    {
        // Padding + search icon + its gap place the editable text 28px from the left edge.
        var caret = TextInputRenderer.CaretPositionAt(
            window,
            _tagFilterEditor,
            position.X - input.Bounds.Left - 28,
            fontSize);
        _tagFilterEditor.SetCaret(caret, extendSelection);
        window.Refresh();
    }

    private static void SetListPadding(Div list, InterfaceStyle style, SidebarPalette c)
    {
        list.Scrollbars(
            width: style == InterfaceStyle.MacOS ? 10 : 12,
            trackColor: style == InterfaceStyle.Windows11 ? Hsla.Transparent : c.Panel,
            thumbColor: style == InterfaceStyle.Windows11 ? c.Muted.Alpha(0.72f) : c.Border,
            hoverColor: c.Muted,
            activeColor: c.Primary,
            thumbBorder: 3,
            thumbRadius: style == InterfaceStyle.Windows11 ? 999 : style == InterfaceStyle.MacOS ? 10 : 4);

        if (style == InterfaceStyle.Windows11)
        {
            list.PL(8).PR(8).PT(4).PB(12);
        }
        else if (style == InterfaceStyle.MacOS)
        {
            list.PL(10).PR(10).PT(4).PB(16);
        }
        else
        {
            list.P(8);
        }
    }

    private static Div BuildClassicDivider(SidebarPalette c) =>
        Div().WFull().Py(8).Child(Div().WFull().H(1).Bg(c.Border));

    private static Div BuildTagsSectionLabel(InterfaceStyle style, SidebarPalette c)
    {
        var windows = style == InterfaceStyle.Windows11;
        return Div()
            .WFull()
            .H(windows ? 37 : 35)
            .PL(windows ? 12 : 8)
            .PR(windows ? 12 : 8)
            .PT(windows ? 14 : 16)
            .PB(6)
            .TextSize(windows ? 12 : 11)
            .FontSemiBold()
            .TextColor(c.Muted)
            .Child("Tags");
    }

    private Div BuildSystemRow(
        string label,
        Func<Hsla, Div> iconFactory,
        bool active,
        Action action,
        InterfaceStyle style,
        SidebarPalette c,
        bool warning = false)
    {
        var windows = style == InterfaceStyle.Windows11;
        var mac = style == InterfaceStyle.MacOS;
        var fontSize = windows ? 14 : 12;
        var activeText = style == InterfaceStyle.Classic ? c.OnPrimary : c.Text;
        var row = Div()
            .FlexRow()
            .ItemsCenter()
            .WFull()
            .H(windows ? 36 : mac ? 28 : 18)
            .Rounded(SidebarRadiusSmall)
            .Px(8)
            .TextSize(fontSize)
            .TextColor(active ? activeText : c.Text)
            .OnClick(action);

        if (style != InterfaceStyle.Classic)
        {
            row.Border(1).BorderColor(active ? c.Primary.Alpha(0.24f) : Hsla.Transparent);
        }
        if (active)
        {
            row.Bg(style == InterfaceStyle.Classic
                ? c.Primary
                : mac ? c.Hover : Mix(c.Primary, 0.14f, FluentLayer1(c), 0.86f));
        }

        var iconColor = active && !mac
            ? activeText
            : warning ? c.Warning : c.Folder;
        row.Child(BuildIconSlot(iconFactory(iconColor), fontSize));
        row.Child(Div().W(6));
        row.Child(Div().FlexGrow().OverflowHidden().Child(label));
        return WithBottomMargin(row, windows || !mac ? 2 : 3);
    }

    private Div BuildTagRow(Tag tag, InterfaceStyle style, SidebarPalette c)
    {
        var windows = style == InterfaceStyle.Windows11;
        var mac = style == InterfaceStyle.MacOS;
        var minimal = SidebarTagStyle == TagSidebarDisplayMode.MinimalCircle;
        var fontSize = windows ? 14 : 12;
        var active = _navigation.CurrentView == AppView.Files
            && !_navigation.MissingOnly
            && _navigation.SearchQuery.Equals($"tag:{tag.Name}", StringComparison.OrdinalIgnoreCase);
        var tagColor = ParseCssColor(tag.ColorHex, c.Muted);
        var tagInk = ParseCssColor(TagColorContrast.GetTextColor(tag.ColorHex), Hsla.White);
        var activeText = minimal ? c.OnPrimary : tagInk;
        var row = Div()
            .FlexRow()
            .ItemsCenter()
            .WFull()
            .H(windows ? 36 : mac ? 28 : minimal ? 18 : 20)
            .Rounded(SidebarRadiusSmall)
            .Px(8)
            .Py(3)
            .TextSize(fontSize)
            .TextColor(active ? activeText : c.Text)
            .OnClick(() => SelectTag(tag));

        if (!minimal)
        {
            row.Border(1).BorderColor(active ? tagColor : tagColor.Alpha(0.85f));
        }
        if (active)
        {
            row.Bg(minimal ? c.Primary : tagColor);
        }

        var showColor = minimal || style != InterfaceStyle.Classic;
        row.Child(BuildTagIcon(tag, fontSize, showColor, tagColor, active ? activeText : c.Text));
        row.Child(Div().W(6));
        row.Child(Div()
            .FlexGrow()
            .MinW(0)
            .OverflowHidden()
            .Child(tag.Name));
        row.Child(Div()
            .TextSize(windows ? 12 : fontSize * 0.8f)
            .TextColor(active ? activeText : c.Muted)
            .Child(tag.FileCount.ToString(CultureInfo.InvariantCulture)));

        var bottomMargin = windows ? 2 : mac ? 3 : minimal ? 2 : 3;
        return WithBottomMargin(row, bottomMargin);
    }

    private Div BuildTagIcon(
        Tag tag,
        float fontSize,
        bool showColor,
        Hsla tagColor,
        Hsla textColor)
    {
        var slot = Div()
            .W(fontSize * 1.2f)
            .H(fontSize * 1.2f)
            .ItemsCenter()
            .JustifyCenter()
            .TextColor(textColor);
        if (SidebarShowEmojis && !string.IsNullOrWhiteSpace(tag.Emoji))
        {
            slot.Child(Div().TextSize(fontSize * 1.1f).Child(tag.Emoji));
        }
        else if (showColor)
        {
            slot.Child(Div().W(8).H(8).Rounded(4).Bg(tagColor));
        }
        return slot;
    }

    private Div BuildFolderNode(FolderNode node, int level, InterfaceStyle style, SidebarPalette c)
    {
        var windows = style == InterfaceStyle.Windows11;
        var mac = style == InterfaceStyle.MacOS;
        var selected = string.Equals(_navigation.ActiveFolderPath, node.Path, StringComparison.OrdinalIgnoreCase);
        var expandable = node.IsExpanded || node.Children.Count > 0 || !node.ChildrenLoaded;
        var fontSize = windows ? 14 : 12;
        var comfortable = SidebarDensity == ComponentDensity.Comfortable;
        var height = windows ? 36 : mac ? comfortable ? 30 : 28 : comfortable ? 30 : 24;
        var activeText = mac ? c.Text : style == InterfaceStyle.Classic ? c.OnPrimary : c.Text;
        var row = Div()
            .FlexRow()
            .ItemsCenter()
            .WFull()
            .H(height)
            .Rounded(SidebarRadiusSmall)
            .TextSize(fontSize)
            .TextColor(selected ? activeText : c.Text)
            .OnClick(() => SelectFolder(node));
        row.Style.Padding = new Edges<float>(0, 0, 0, 8 + ((level - 1) * 12));

        if (style != InterfaceStyle.Classic)
        {
            row.Border(1).BorderColor(selected ? c.Primary.Alpha(0.24f) : Hsla.Transparent);
        }
        if (selected)
        {
            row.Bg(style == InterfaceStyle.Classic
                ? c.Primary
                : mac ? c.Hover : Mix(c.Primary, 0.14f, FluentLayer1(c), 0.86f));
        }

        var iconColor = selected && !mac ? activeText : c.Folder;
        var expandColor = selected && !mac ? activeText : c.Muted;
        var expand = Div()
            .FlexRow()
            .W(16)
            .H(16)
            .ItemsCenter()
            .JustifyCenter()
            .TextSize(fontSize * 0.8f)
            .TextColor(expandColor);
        if (expandable)
        {
            expand.Child(node.IsExpanded ? "⌄" : "›").OnClick(() => ToggleFolder(node));
        }
        row.Child(expand);
        row.Child(Div().W(4));
        row.Child(BuildFolderIcon(iconColor, 14));
        row.Child(Div().W(8));
        row.Child(Div().FlexGrow().MinW(0).OverflowHidden().Child(node.Name));

        var container = Div().FlexCol().WFull();
        var rowWrapper = Div().FlexCol().WFull();
        if (!mac)
        {
            // FolderSidebar gives rows horizontal margins; the tree group itself does not.
            rowWrapper.PL(8).PR(8);
        }
        rowWrapper.Child(row);
        container.Child(rowWrapper);
        var bottomMargin = windows ? 2 : mac ? comfortable ? 4 : 3 : comfortable ? 4 : 2;
        container.Child(Div().H(bottomMargin));

        if (node.IsExpanded)
        {
            foreach (var child in node.Children)
            {
                container.Child(BuildFolderNode(child, level + 1, style, c));
            }
        }
        return container;
    }

    private static Div WithBottomMargin(Div row, float margin) =>
        Div().FlexCol().WFull().Child(row).Child(Div().H(margin));

    private static Div BuildIconSlot(Div icon, float fontSize) =>
        Div()
            .W(fontSize * 1.2f)
            .H(fontSize * 1.2f)
            .ItemsCenter()
            .JustifyCenter()
            .Child(icon);

    private static Div BuildFolderIcon(Hsla color, float size)
    {
        var icon = Div().FlexCol().W(size).H(size * 0.85f).OverflowHidden();
        icon.Child(Div().W(size * 0.45f).H(MathF.Max(2, size * 0.16f)).Bg(color).Rounded(1));
        icon.Child(Div().WFull().FlexGrow().Bg(color).Rounded(1));
        return icon;
    }

    private static Div BuildFilesIcon(Hsla color, float size)
    {
        var icon = Div()
            .W(size)
            .H(size * 0.85f)
            .Border(1)
            .BorderColor(color)
            .Rounded(1);
        icon.Child(Div()
            .FlexRow()
            .WFull()
            .HFull()
            .ItemsCenter()
            .JustifyEnd()
            .Px(2)
            .Py(2)
            .Child(Div().W(3).H(3).Rounded(2).Bg(color)));
        return icon;
    }

    private static Div BuildTagsIcon(Hsla color, float size) =>
        Div()
            .W(size)
            .H(size)
            .ItemsCenter()
            .JustifyCenter()
            .TextSize(size)
            .TextColor(color)
            .Child("◆");

    private static Div BuildWarningIcon(Hsla color, float size) =>
        Div()
            .W(size)
            .H(size)
            .ItemsCenter()
            .JustifyCenter()
            .TextSize(size)
            .TextColor(color)
            .Child("⚠");

    private static Hsla FluentLayer1(SidebarPalette c) => Mix(c.Panel, 0.88f, c.Text, 0.12f);

    private static Hsla FluentLayer2(SidebarPalette c) => Mix(c.Panel, 0.78f, c.Text, 0.22f);

    private static Hsla Mix(Hsla first, float firstWeight, Hsla second, float secondWeight)
    {
        var a = first.ToRgba();
        var b = second.ToRgba();
        var total = firstWeight + secondWeight;
        return Hsla.FromRgba(
            (a.R * firstWeight + b.R * secondWeight) / total,
            (a.G * firstWeight + b.G * secondWeight) / total,
            (a.B * firstWeight + b.B * secondWeight) / total,
            (a.A * firstWeight + b.A * secondWeight) / total);
    }

    private static Hsla ParseCssColor(string? value, Hsla fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var hex = value.Trim().TrimStart('#');
        if (hex.Length == 3)
        {
            hex = $"{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}";
        }
        if (hex.Length != 6 ||
            !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            return fallback;
        }
        return Hsla.FromHex(rgb);
    }
}
