using SharpGpui;
using Tagium.Core.Files;
using Tagium.Core.Settings;
using static SharpGpui.Elements;

namespace Tagium.SharpGpui;

/// <summary>
/// Toolbar commands and the optional GPUI tools menu. Workspace navigation is
/// delegated to <see cref="ShellNavigationState"/>.
/// </summary>
public sealed class ToolbarView
{
    private readonly Tagium.Core.Settings.SettingsManager? _settingsManager;
    private readonly ShellNavigationState _navigation;
    private bool _showToolsMenu;
    private bool _leftSidebarCollapsed;

    public ToolbarView(
        Tagium.Core.Settings.SettingsManager? settingsManager,
        ShellNavigationState navigation)
    {
        _settingsManager = settingsManager;
        _navigation = navigation;
        if (settingsManager is not null)
        {
            _leftSidebarCollapsed = settingsManager.Current.LeftSidebarCollapsed;
        }
    }

    public bool IsLeftSidebarCollapsed => _settingsManager is null
        ? _leftSidebarCollapsed
        : _settingsManager.Current.LeftSidebarCollapsed;

    public bool IsToolsMenuOpen => _showToolsMenu;
    public string ViewMode { get; private set; } = "Grid";

    private InterfaceCornerStyle CornerStyle => _settingsManager is null
        ? InterfaceCornerStyle.Default
        : _settingsManager.Current.CornerStyle;

    private float RadiusSmall => CornerStyle switch
    {
        InterfaceCornerStyle.Sharp => 0,
        InterfaceCornerStyle.Subtle => 2,
        InterfaceCornerStyle.Rounded => 8,
        _ => 4
    };

    private float RadiusMedium => CornerStyle switch
    {
        InterfaceCornerStyle.Sharp => 0,
        InterfaceCornerStyle.Subtle => 4,
        InterfaceCornerStyle.Rounded => 12,
        _ => 6
    };

    public Div BuildClassicWorkspaceSwitcher(
        Hsla bgColor,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textColor,
        Hsla textMuted)
    {
        var switcher = Div()
            .FlexRow()
            .ItemsCenter()
            .Gap(2)
            .P(2)
            .Bg(bgColor)
            .Border(1)
            .BorderColor(borderColor)
            .Rounded(RadiusMedium);
        switcher.Child(BuildWorkspaceButton(AppView.Files, "Files", surfaceBg, borderColor, textColor, textMuted));
        switcher.Child(BuildWorkspaceButton(AppView.Folders, "Folders", surfaceBg, borderColor, textColor, textMuted));
        switcher.Child(BuildWorkspaceButton(AppView.Tags, "Tags", surfaceBg, borderColor, textColor, textMuted));
        return switcher;
    }

    private Div BuildWorkspaceButton(
        AppView view,
        string label,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textColor,
        Hsla textMuted)
    {
        var active = _navigation.CurrentView == view;
        return Div()
            .FlexRow()
            .ItemsCenter()
            .Px(12)
            .Py(3)
            .Rounded(RadiusSmall)
            .TextSize(11)
            .FontMedium()
            .TextColor(active ? textColor : textMuted)
            .When(active, d => d.Bg(surfaceBg).Border(1).BorderColor(borderColor))
            .OnClick(() => _navigation.SwitchView(view))
            .Child(label);
    }

    public Div BuildLeftSidebarToggle(
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        return Div()
            .FlexRow()
            .W(28)
            .H(28)
            .ItemsCenter()
            .JustifyCenter()
            .Rounded(RadiusSmall)
            .Border(1)
            .BorderColor(IsLeftSidebarCollapsed ? borderColor : Hsla.Transparent)
            .When(IsLeftSidebarCollapsed, d => d.Bg(primaryTint).TextColor(primary))
            .When(!IsLeftSidebarCollapsed, d => d.TextColor(textMuted))
            .OnClick(ToggleLeftSidebar)
            .Child("☰");
    }

    private void ToggleLeftSidebar()
    {
        if (_settingsManager is null)
        {
            _leftSidebarCollapsed = !_leftSidebarCollapsed;
            return;
        }
        _settingsManager.Update(settings => settings.LeftSidebarCollapsed = !settings.LeftSidebarCollapsed);
    }

    public Div BuildViewModeToggle(
        string mode,
        Hsla surfaceBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var active = ViewMode == mode;
        return Div()
            .Px(8)
            .Py(3)
            .Rounded(RadiusSmall)
            .TextSize(11)
            .Border(1)
            .When(active, d => d.Bg(primaryTint).BorderColor(primary).TextColor(primary).FontSemiBold())
            .When(!active, d => d.Bg(surfaceBg).BorderColor(borderColor).TextColor(textMuted))
            .CursorPointer()
            .OnClick(() => ViewMode = mode)
            .Child(mode);
    }

    public Div BuildToolsToggle(
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint) =>
        Div()
            .FlexRow()
            .ItemsCenter()
            .Px(8)
            .Py(3)
            .Rounded(RadiusSmall)
            .Border(1)
            .BorderColor(_showToolsMenu ? borderColor : Hsla.Transparent)
            .TextSize(11)
            .When(_showToolsMenu, d => d.Bg(primaryTint).TextColor(primary))
            .When(!_showToolsMenu, d => d.TextColor(textMuted))
            .OnClick(() => _showToolsMenu = !_showToolsMenu)
            .Child("Tools");

    public Div BuildToolsMenu(
        Hsla panelBg,
        Hsla borderColor,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var menu = Div()
            .FlexCol()
            .WFull()
            .P(4)
            .Gap(4)
            .Bg(panelBg)
            .BorderB(1)
            .BorderColor(borderColor);
        string[] quickViews = ["All Media", "Images", "Videos", "Unrated", "Untagged"];
        string[] tools = ["Tag Graph", "Duplicates", "Library Stats", "Settings"];
        menu.Child(Div()
            .FlexRow()
            .Gap(4)
            .Children(quickViews.Select(label => BuildToolButton(label, textMuted, primary, primaryTint))));
        menu.Child(Div()
            .FlexRow()
            .Gap(4)
            .Children(tools.Select(label => BuildToolButton(label, textMuted, primary, primaryTint))));
        return menu;
    }

    private Div BuildToolButton(
        string label,
        Hsla textMuted,
        Hsla primary,
        Hsla primaryTint)
    {
        var active = _navigation.ActiveSection == label;
        return Div()
            .FlexRow()
            .ItemsCenter()
            .Px(8)
            .Py(4)
            .Rounded(RadiusSmall)
            .TextSize(11)
            .When(active, d => d.Bg(primaryTint).TextColor(primary))
            .When(!active, d => d.TextColor(textMuted))
            .OnClick(() =>
            {
                _showToolsMenu = false;
                var isQuickView = label is "All Media" or "Images" or "Videos" or "Unrated" or "Untagged";
                _navigation.SetActiveSection(
                    label,
                    label == "Tag Graph" ? AppView.Tags : AppView.Files,
                    resetFilters: isQuickView);
            })
            .Child(label);
    }
}
