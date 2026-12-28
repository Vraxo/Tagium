using SharpGpui;
using static SharpGpui.Elements;

namespace Tagium.SharpGpui;

/// <summary>
/// Root Tagium desktop shell view mirroring src/Tagium.Photino.Blazor/AppShell/MainLayout.razor
/// in layout, dimensions, and exact color palette from wwwroot/css/app.css.
/// </summary>
public sealed class TagiumShellView : IRender
{
    private string _activeSection = "All Media";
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

        return Div()
            .FlexRow()
            .SizeFull()
            .Bg(bgColor)
            .TextColor(textColor)
            .OverflowHidden()
            // 1. Left sidebar-panel (220px, --panel-bg)
            .Child(BuildSidebar(panelBg, surfaceBg, borderColor, textMuted, primary, primaryTint))
            // 2. Center content-panel (flex: 1, --bg-color)
            .Child(BuildContentPanel(window, bgColor, panelBg, surfaceBg, borderColor, textMuted, primary, primaryTint))
            // 3. Right inspector-panel (320px, --panel-bg)
            .Child(BuildInspectorPanel(panelBg, surfaceBg, mediaBg, borderColor, textMuted));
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
                    .Child("FOLDERS"))
            .Child(
                Div()
                    .Px(8)
                    .Py(6)
                    .TextSize(12)
                    .TextColor(textMuted)
                    .Child("No folders added"))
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
                            .BorderColor(borderColor)
                            .TextSize(12)
                            .TextColor(textMuted)
                            .Child("Search tags, files, ratings..."))
                    .Child(
                        Div()
                            .FlexRow()
                            .ItemsCenter()
                            .Gap(4)
                            .Child(BuildToolbarToggle("Grid", surfaceBg, borderColor, textMuted, primary, primaryTint))
                            .Child(BuildToolbarToggle("List", surfaceBg, borderColor, textMuted, primary, primaryTint))))
            // view-container
            .Child(
                Div()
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
                            .Child($"Showing {_viewMode.ToLowerInvariant()} view — add library folders in Settings to index media.")))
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
                    .Child("0 items")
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

    private static Div BuildInspectorPanel(
        Hsla panelBg,
        Hsla surfaceBg,
        Hsla mediaBg,
        Hsla borderColor,
        Hsla textMuted) =>
        Div()
            .FlexCol()
            .W(320)
            .MinW(200)
            .HFull()
            .Bg(panelBg)
            .BorderR(0)
            .P(0)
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
                            .Child("No file selected"))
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
                            .Child(Div().TextSize(12).TextColor(textMuted).Child("Select a media file to view properties, rating, and tags."))));
}
