namespace SharpGpui;

/// <summary>
/// Visual and interaction metrics for a scrollbar attached to a scroll container.
/// Bounds are expressed in the window's logical coordinate space.
/// </summary>
public readonly record struct ScrollbarMetrics(
    Bounds Track,
    Bounds Thumb,
    bool IsVertical,
    float ContentSize,
    float ViewportSize,
    float MaxOffset,
    float Offset);

/// <summary>
/// Describes the themed appearance of a scroll container's scrollbars.
/// Null colors inherit the container/window theme.
/// </summary>
public sealed record ScrollbarStyle(
    float Width = 12f,
    Hsla? TrackColor = null,
    Hsla? ThumbColor = null,
    Hsla? HoverColor = null,
    Hsla? ActiveColor = null,
    float ThumbBorder = 3f,
    float ThumbRadius = 4f);
