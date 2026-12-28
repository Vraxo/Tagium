using SharpGpui;
using static SharpGpui.Elements;

namespace Tagium.SharpGpui;

/// <summary>
/// Root Tagium desktop shell view implemented with SharpGpui's GPUI-style declarative C# DSL.
/// </summary>
public sealed class TagiumShellView : IRender
{
    private string _activeSection = "Library";
    private bool _darkTheme = true;

    private static readonly string[] NavItems =
    [
        "Library",
        "Folders",
        "Tags",
        "Graph",
        "Duplicates",
        "Stats",
        "Settings"
    ];

    public IElement Render(Window window)
    {
        // Mirrors src/Tagium.Photino.Blazor/wwwroot/css/app.css dark palette
        var bgBase = _darkTheme ? Hsla.FromHex(0x181818) : Hsla.FromHex(0xF6F6F9);
        var bgSidebar = _darkTheme ? Hsla.FromHex(0x202020) : Hsla.FromHex(0xECECF1);
        var bgSurface = _darkTheme ? Hsla.FromHex(0x2D2D2D) : Hsla.FromHex(0xFFFFFF);
        var border = _darkTheme ? Hsla.FromHex(0x383838) : Hsla.FromHex(0xD8D8E0);
        var textPrimary = _darkTheme ? Hsla.FromHex(0xE0E0E0) : Hsla.FromHex(0x18181C);
        var textMuted = _darkTheme ? Hsla.FromHex(0x9E9E9E) : Hsla.FromHex(0x666672);
        var accent = Hsla.FromHex(0x42A5F5);

        window.BackgroundColor = bgBase;
        window.DefaultTextColor = textPrimary;

        return Div()
            .FlexRow()
            .SizeFull()
            .Bg(bgBase)
            .TextColor(textPrimary)
            // Sidebar
            .Child(
                Div()
                    .FlexCol()
                    .W(220)
                    .HFull()
                    .Bg(bgSidebar)
                    .BorderR(1)
                    .BorderColor(border)
                    .P(14)
                    .Gap(6)
                    .Child(
                        Div()
                            .FlexRow()
                            .ItemsCenter()
                            .JustifyBetween()
                            .Px(8)
                            .Py(10)
                            .Child(Div().TextSize(18).FontBold().Child("Tagium"))
                            .Child(
                                Div()
                                    .Px(8)
                                    .Py(4)
                                    .Rounded(6)
                                    .Bg(bgSurface)
                                    .Border(1)
                                    .BorderColor(border)
                                    .TextSize(11)
                                    .TextColor(textMuted)
                                    .CursorPointer()
                                    .OnClick(() => _darkTheme = !_darkTheme)
                                    .Child(_darkTheme ? "Light" : "Dark")))
                    .Children(NavItems.Select(item =>
                    {
                        var isActive = _activeSection == item;
                        return Div()
                            .FlexRow()
                            .ItemsCenter()
                            .Px(10)
                            .Py(8)
                            .Rounded(7)
                            .When(isActive, d => d.Bg(accent.Alpha(0.18f)).TextColor(accent).FontSemiBold())
                            .When(!isActive, d => d.TextColor(textMuted))
                            .CursorPointer()
                            .OnClick(() => _activeSection = item)
                            .Child(item);
                    })))
            // Main workspace
            .Child(
                Div()
                    .FlexCol()
                    .FlexGrow()
                    .HFull()
                    // Top toolbar
                    .Child(
                        Div()
                            .FlexRow()
                            .ItemsCenter()
                            .JustifyBetween()
                            .WFull()
                            .H(52)
                            .Px(20)
                            .Bg(bgSidebar)
                            .BorderB(1)
                            .BorderColor(border)
                            .Child(Div().TextSize(15).FontSemiBold().Child(_activeSection))
                            .Child(
                                Div()
                                    .FlexRow()
                                    .ItemsCenter()
                                    .Gap(8)
                                    .Px(12)
                                    .Py(6)
                                    .W(280)
                                    .Rounded(7)
                                    .Bg(bgSurface)
                                    .Border(1)
                                    .BorderColor(border)
                                    .TextSize(13)
                                    .TextColor(textMuted)
                                    .Child("Search tags, files, ratings...")))
                    // Content area
                    .Child(
                        Div()
                            .FlexCol()
                            .FlexGrow()
                            .WFull()
                            .P(20)
                            .Gap(16)
                            .OverflowScroll()
                            .Child(
                                Div()
                                    .FlexRow()
                                    .Gap(12)
                                    .Child(BuildSummaryCard("Indexed Media", "0 files", bgSurface, border, textMuted))
                                    .Child(BuildSummaryCard("Tags", "0 tags", bgSurface, border, textMuted))
                                    .Child(BuildSummaryCard("Backend", window.PlatformWindow.RenderBackend.Name, bgSurface, border, textMuted)))
                            .Child(
                                Div()
                                    .FlexCol()
                                    .FlexGrow()
                                    .WFull()
                                    .ItemsCenter()
                                    .JustifyCenter()
                                    .Rounded(10)
                                    .Bg(bgSurface)
                                    .Border(1)
                                    .BorderColor(border)
                                    .Gap(8)
                                    .Child(Div().TextSize(16).FontSemiBold().Child("Tagium × SharpGpui"))
                                    .Child(Div().TextSize(13).TextColor(textMuted).Child("Pure C# GPUI-style desktop shell backed by SkiaSharp."))))
                    // Status bar
                    .Child(
                        Div()
                            .FlexRow()
                            .ItemsCenter()
                            .JustifyBetween()
                            .WFull()
                            .H(28)
                            .Px(16)
                            .Bg(bgSidebar)
                            .BorderT(1)
                            .BorderColor(border)
                            .TextSize(11)
                            .TextColor(textMuted)
                            .Child("Ready")
                            .Child($"Render backend: {window.PlatformWindow.RenderBackend.Name}")));
    }

    private static Div BuildSummaryCard(string label, string value, Hsla bg, Hsla border, Hsla textMuted) =>
        Div()
            .FlexCol()
            .FlexGrow()
            .P(16)
            .Gap(4)
            .Rounded(10)
            .Bg(bg)
            .Border(1)
            .BorderColor(border)
            .ShadowSm()
            .Child(Div().TextSize(12).TextColor(textMuted).Child(label))
            .Child(Div().TextSize(20).FontBold().Child(value));
}
