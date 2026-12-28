namespace SharpGpui;

public readonly record struct BoxShadow(
    Point Offset,
    float BlurRadius,
    float SpreadRadius,
    Hsla Color);

public readonly record struct BorderStyle(
    Edges<float> Widths,
    Hsla Color);

public sealed record QuadPrimitive(
    int Order,
    Bounds Bounds,
    Bounds ContentMask,
    Corners<float> CornerRadii,
    Hsla Background,
    Edges<float> BorderWidths,
    Hsla BorderColor);

public sealed record ShadowPrimitive(
    int Order,
    Bounds Bounds,
    Bounds ContentMask,
    Corners<float> CornerRadii,
    BoxShadow Shadow);

public sealed record TextRunPrimitive(
    int Order,
    Point Origin,
    Bounds ContentMask,
    string Text,
    float FontSize,
    string FontFamily,
    FontWeight Weight,
    Hsla Color);

public sealed record ImagePrimitive(
    int Order,
    Bounds Bounds,
    Bounds ContentMask,
    Corners<float> CornerRadii,
    ReadOnlyMemory<byte> EncodedBytes,
    string? SourcePath,
    ObjectFit Fit);

public enum ObjectFit
{
    Contain,
    Cover,
    Fill
}

public enum FontWeight
{
    Thin = 100,
    Light = 300,
    Normal = 400,
    Medium = 500,
    SemiBold = 600,
    Bold = 700,
    ExtraBold = 800
}

/// <summary>
/// Backend-neutral draw scene emitted during GPUI's Paint phase.
/// Any <see cref="IRenderBackend"/> (SkiaSharp, Direct2D, Vulkan, Metal, etc.) renders this scene.
/// </summary>
public sealed class Scene
{
    private int _nextOrder;

    public List<ShadowPrimitive> Shadows { get; } = [];
    public List<QuadPrimitive> Quads { get; } = [];
    public List<TextRunPrimitive> TextRuns { get; } = [];
    public List<ImagePrimitive> Images { get; } = [];

    public int NextOrder() => _nextOrder++;

    public void Clear()
    {
        _nextOrder = 0;
        Shadows.Clear();
        Quads.Clear();
        TextRuns.Clear();
        Images.Clear();
    }

    public void InsertShadow(Bounds bounds, Bounds contentMask, Corners<float> cornerRadii, BoxShadow shadow) =>
        Shadows.Add(new ShadowPrimitive(NextOrder(), bounds, contentMask, cornerRadii, shadow));

    public void InsertQuad(
        Bounds bounds,
        Bounds contentMask,
        Corners<float> cornerRadii,
        Hsla background,
        Edges<float> borderWidths,
        Hsla borderColor) =>
        Quads.Add(new QuadPrimitive(NextOrder(), bounds, contentMask, cornerRadii, background, borderWidths, borderColor));

    public void InsertTextRun(
        Point origin,
        Bounds contentMask,
        string text,
        float fontSize,
        string fontFamily,
        FontWeight weight,
        Hsla color) =>
        TextRuns.Add(new TextRunPrimitive(NextOrder(), origin, contentMask, text, fontSize, fontFamily, weight, color));

    public void InsertImage(
        Bounds bounds,
        Bounds contentMask,
        Corners<float> cornerRadii,
        ReadOnlyMemory<byte> encodedBytes,
        string? sourcePath,
        ObjectFit fit = ObjectFit.Cover) =>
        Images.Add(new ImagePrimitive(NextOrder(), bounds, contentMask, cornerRadii, encodedBytes, sourcePath, fit));
}
