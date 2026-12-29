namespace SharpGpui;

/// <summary>
/// GPUI's Render trait — views implement this to produce a declarative element tree.
/// </summary>
public interface IRender
{
    IElement Render(Window window);
}

/// <summary>
/// Core 3-phase GPUI element contract: RequestLayout -> Prepaint -> Paint.
/// </summary>
public interface IElement
{
    Size RequestLayout(Window window, Size available);
    void Prepaint(
        Window window,
        Bounds bounds,
        Bounds contentMask,
        Hsla inheritedTextColor,
        float inheritedFontSize,
        string inheritedFontFamily,
        FontWeight inheritedFontWeight);
    void Paint(Window window, Scene scene);
}

/// <summary>
/// Static entry points matching GPUI's div(), text(), img() helpers.
/// </summary>
public static class Elements
{
    public static Div Div() => new();
    public static TextElement Text(string content) => new(content);
    public static ImageElement Img(string sourcePath) => new(sourcePath, ReadOnlyMemory<byte>.Empty);
    public static ImageElement Img(ReadOnlyMemory<byte> encodedBytes, string? cacheKey = null) => new(cacheKey, encodedBytes);
}

/// <summary>
/// Pure C# GPUI-style flex container element with fluent styling methods.
/// </summary>
public sealed class Div : IElement
{
    private readonly List<IElement> _children = [];
    private readonly List<Size> _childMeasuredSizes = [];
    private Bounds _bounds;
    private Bounds _contentMask;

    public Style Style { get; } = new();
    public Action? ClickHandler { get; private set; }
    public Action<MouseDownEvent>? MouseDownHandler { get; private set; }
    public Action<MouseMoveEvent>? DragHandler { get; private set; }
    public Action<MouseUpEvent>? DragEndHandler { get; private set; }

    /// <summary>
    /// Stable identity for this element's scroll offset when the element is a
    /// scroll container (<see cref="OverflowMode.Scroll"/>). The offset is
    /// stored in the window keyed by this value, so it persists across frames
    /// even though element instances are rebuilt every render.
    /// </summary>
    public string? ScrollKey { get; internal set; }

    public Div Child(IElement child)
    {
        _children.Add(child);
        return this;
    }

    public Div Child(string text)
    {
        _children.Add(new TextElement(text));
        return this;
    }

    public Div Children(IEnumerable<IElement> children)
    {
        _children.AddRange(children);
        return this;
    }

    public Div When(bool condition, Func<Div, Div> apply) => condition ? apply(this) : this;

    public Div OnClick(Action handler)
    {
        ClickHandler = handler;
        Style.Cursor = CursorStyle.Pointer;
        return this;
    }

    public Div OnMouseDown(Action<MouseDownEvent> handler)
    {
        MouseDownHandler = handler;
        return this;
    }

    /// <summary>
    /// Registers a drag handler: invoked on mouse-move events while the mouse
    /// button is held down starting from a press on this element, until the
    /// button is released (see <see cref="OnDragEnd"/>). The window re-renders
    /// after each drag event so views can track the pointer position.
    /// </summary>
    public Div OnDrag(Action<MouseMoveEvent> handler)
    {
        DragHandler = handler;
        return this;
    }

    public Div OnDragEnd(Action<MouseUpEvent> handler)
    {
        DragEndHandler = handler;
        return this;
    }

    public Size RequestLayout(Window window, Size available)
    {
        if (Style.Display == DisplayMode.None)
            return Size.Zero;

        var width = ResolveLength(Style.Width, available.Width);
        var height = ResolveLength(Style.Height, available.Height);

        var padH = Style.Padding.Left + Style.Padding.Right;
        var padV = Style.Padding.Top + Style.Padding.Bottom;

        var innerAvailable = new Size(
            MathF.Max(0, (width ?? available.Width) - padH),
            MathF.Max(0, (height ?? available.Height) - padV));

        _childMeasuredSizes.Clear();
        var isRow = Style.FlexDirection is FlexDirection.Row or FlexDirection.RowReverse;
        float mainSum = 0;
        float crossMax = 0;

        for (var i = 0; i < _children.Count; i++)
        {
            var childSize = _children[i].RequestLayout(window, innerAvailable);
            _childMeasuredSizes.Add(childSize);

            if (isRow)
            {
                mainSum += childSize.Width;
                crossMax = MathF.Max(crossMax, childSize.Height);
            }
            else
            {
                mainSum += childSize.Height;
                crossMax = MathF.Max(crossMax, childSize.Width);
            }
        }

        if (_children.Count > 1)
        {
            mainSum += Style.Gap * (_children.Count - 1);
        }

        var measuredW = width ?? ((isRow ? mainSum : crossMax) + padH);
        var measuredH = height ?? ((isRow ? crossMax : mainSum) + padV);

        measuredW = ClampMinMax(measuredW, Style.MinWidth, Style.MaxWidth, available.Width);
        measuredH = ClampMinMax(measuredH, Style.MinHeight, Style.MaxHeight, available.Height);

        return new Size(measuredW, measuredH);
    }

    public void Prepaint(
        Window window,
        Bounds bounds,
        Bounds contentMask,
        Hsla inheritedTextColor,
        float inheritedFontSize,
        string inheritedFontFamily,
        FontWeight inheritedFontWeight)
    {
        _bounds = bounds;
        _contentMask = contentMask;

        if (Style.Display == DisplayMode.None)
            return;

        if (ClickHandler is not null || MouseDownHandler is not null || DragHandler is not null || DragEndHandler is not null || ScrollKey is not null)
        {
            window.InsertHitbox(bounds, contentMask, Style.Cursor, MouseDownHandler, ClickHandler, DragHandler, DragEndHandler, ScrollKey);
        }

        var childMask = Style.Overflow is OverflowMode.Hidden or OverflowMode.Scroll
            ? contentMask.Intersect(bounds)
            : contentMask;

        var inner = bounds.Inset(Style.Padding);
        var textColor = Style.TextColor ?? inheritedTextColor;
        var fontSize = Style.FontSize ?? inheritedFontSize;
        var fontFamily = Style.FontFamily ?? inheritedFontFamily;
        var fontWeight = Style.FontWeight ?? inheritedFontWeight;

        if (_children.Count == 0)
            return;

        var isRow = Style.FlexDirection is FlexDirection.Row or FlexDirection.RowReverse;
        var totalGap = _children.Count > 1 ? Style.Gap * (_children.Count - 1) : 0f;
        var mainTotal = isRow ? inner.Width : inner.Height;
        var crossTotal = isRow ? inner.Height : inner.Width;

        float fixedMain = 0;
        float totalGrow = 0;
        for (var i = 0; i < _children.Count; i++)
        {
            var grow = _children[i] is Div cd ? cd.Style.FlexGrow : 0f;
            if (grow > 0f)
                totalGrow += grow;
            else
                fixedMain += isRow ? _childMeasuredSizes[i].Width : _childMeasuredSizes[i].Height;
        }

        var remaining = MathF.Max(0, mainTotal - fixedMain - totalGap);

        var childMains = new float[_children.Count];
        float usedMain = 0;
        for (var i = 0; i < _children.Count; i++)
        {
            var grow = _children[i] is Div cd ? cd.Style.FlexGrow : 0f;
            var mainSize = grow > 0f && totalGrow > 0f
                ? remaining * (grow / totalGrow)
                : (isRow ? _childMeasuredSizes[i].Width : _childMeasuredSizes[i].Height);
            childMains[i] = mainSize;
            usedMain += mainSize;
        }
        usedMain += totalGap;

        var freeMain = MathF.Max(0, mainTotal - usedMain);
        var cursorMain = Style.JustifyContent switch
        {
            JustifyContent.Center => freeMain * 0.5f,
            JustifyContent.End => freeMain,
            JustifyContent.SpaceAround => freeMain / (_children.Count * 2f),
            JustifyContent.SpaceEvenly => freeMain / (_children.Count + 1f),
            _ => 0f
        };

        var extraGap = Style.JustifyContent switch
        {
            JustifyContent.SpaceBetween when _children.Count > 1 => freeMain / (_children.Count - 1f),
            JustifyContent.SpaceAround when _children.Count > 0 => freeMain / _children.Count,
            JustifyContent.SpaceEvenly => freeMain / (_children.Count + 1f),
            _ => 0f
        };

        var scrollOffset = ResolveScrollOffset(window, usedMain, inner, isRow);

        for (var i = 0; i < _children.Count; i++)
        {
            var childMain = childMains[i];
            var measuredCross = isRow ? _childMeasuredSizes[i].Height : _childMeasuredSizes[i].Width;
            var childCross = Style.AlignItems == AlignItems.Stretch ? crossTotal : measuredCross;

            var crossOffset = Style.AlignItems switch
            {
                AlignItems.Center => (crossTotal - childCross) * 0.5f,
                AlignItems.End => crossTotal - childCross,
                _ => 0f
            };

            var childBounds = isRow
                ? Bounds.FromXYWH(inner.Left + cursorMain - scrollOffset.X, inner.Top + crossOffset, childMain, childCross)
                : Bounds.FromXYWH(inner.Left + crossOffset, inner.Top + cursorMain - scrollOffset.Y, childCross, childMain);

            _children[i].Prepaint(window, childBounds, childMask, textColor, fontSize, fontFamily, fontWeight);
            cursorMain += childMain + Style.Gap + extraGap;
        }
    }

    private Point ResolveScrollOffset(Window window, float contentMainSize, Bounds inner, bool isRow)
    {
        if (Style.Overflow != OverflowMode.Scroll || ScrollKey is null)
        {
            return Point.Zero;
        }

        var maxOffset = isRow
            ? new Point(Math.Max(0, contentMainSize - inner.Width), 0)
            : new Point(0, Math.Max(0, contentMainSize - inner.Height));
        return window.RegisterScrollExtent(ScrollKey, maxOffset);
    }

    public void Paint(Window window, Scene scene)
    {
        if (Style.Display == DisplayMode.None)
            return;

        if (Style.Shadow.HasValue)
        {
            scene.InsertShadow(_bounds, _contentMask, Style.CornerRadii, Style.Shadow.Value);
        }

        var hasBg = Style.Background.HasValue && Style.Background.Value.A > 0f;
        var hasBorder = Style.BorderColor.HasValue &&
                        (Style.BorderWidths.Top > 0 || Style.BorderWidths.Right > 0 ||
                         Style.BorderWidths.Bottom > 0 || Style.BorderWidths.Left > 0);

        if (hasBg || hasBorder)
        {
            scene.InsertQuad(
                _bounds,
                _contentMask,
                Style.CornerRadii,
                Style.Background ?? Hsla.Transparent,
                Style.BorderWidths,
                Style.BorderColor ?? Hsla.Transparent);
        }

        foreach (var child in _children)
        {
            child.Paint(window, scene);
        }
    }

    private static float? ResolveLength(Length length, float parentSize) => length.Unit switch
    {
        LengthUnit.Pixels => length.Value,
        LengthUnit.Percent => parentSize * (length.Value / 100f),
        _ => null
    };

    private static float ClampMinMax(float value, Length min, Length max, float parentSize)
    {
        var minVal = ResolveLength(min, parentSize);
        if (minVal.HasValue) value = MathF.Max(value, minVal.Value);
        var maxVal = ResolveLength(max, parentSize);
        if (maxVal.HasValue) value = MathF.Min(value, maxVal.Value);
        return value;
    }
}

/// <summary>
/// GPUI-style text run element measured via the backend's <see cref="ITextSystem"/>.
/// </summary>
public sealed class TextElement : IElement
{
    private readonly string _text;
    private Bounds _bounds;
    private Bounds _contentMask;
    private Hsla _color;
    private float _fontSize;
    private string _fontFamily = "Segoe UI";
    private FontWeight _weight;

    public TextElement(string text) => _text = text;

    public Size RequestLayout(Window window, Size available) =>
        window.TextSystem.MeasureText(_text, window.DefaultFontSize, window.DefaultFontFamily, FontWeight.Normal, available.Width);

    public void Prepaint(
        Window window,
        Bounds bounds,
        Bounds contentMask,
        Hsla inheritedTextColor,
        float inheritedFontSize,
        string inheritedFontFamily,
        FontWeight inheritedFontWeight)
    {
        _bounds = bounds;
        _contentMask = contentMask;
        _color = inheritedTextColor;
        _fontSize = inheritedFontSize;
        _fontFamily = inheritedFontFamily;
        _weight = inheritedFontWeight;
    }

    public void Paint(Window window, Scene scene)
    {
        if (string.IsNullOrEmpty(_text)) return;
        scene.InsertTextRun(_bounds.Origin, _contentMask, _text, _fontSize, _fontFamily, _weight, _color);
    }
}

/// <summary>
/// GPUI-style image element rendered by the active <see cref="IRenderBackend"/>.
/// </summary>
public sealed class ImageElement : IElement
{
    private readonly string? _sourcePath;
    private readonly ReadOnlyMemory<byte> _encodedBytes;
    private Bounds _bounds;
    private Bounds _contentMask;

    public Style Style { get; } = new();
    public ObjectFit Fit { get; set; } = ObjectFit.Cover;

    public ImageElement(string? sourcePath, ReadOnlyMemory<byte> encodedBytes)
    {
        _sourcePath = sourcePath;
        _encodedBytes = encodedBytes;
    }

    public Size RequestLayout(Window window, Size available)
    {
        var w = Style.Width.Unit == LengthUnit.Pixels ? Style.Width.Value : available.Width;
        var h = Style.Height.Unit == LengthUnit.Pixels ? Style.Height.Value : available.Height;
        return new Size(w, h);
    }

    public void Prepaint(
        Window window,
        Bounds bounds,
        Bounds contentMask,
        Hsla inheritedTextColor,
        float inheritedFontSize,
        string inheritedFontFamily,
        FontWeight inheritedFontWeight)
    {
        _bounds = bounds;
        _contentMask = contentMask;
    }

    public void Paint(Window window, Scene scene)
    {
        scene.InsertImage(_bounds, _contentMask, Style.CornerRadii, _encodedBytes, _sourcePath, Fit);
    }
}

/// <summary>
/// Fluent Tailwind/GPUI-style extension methods for styling <see cref="Div"/> elements.
/// </summary>
public static class DivExtensions
{
    public static Div Flex(this Div d) { d.Style.Display = DisplayMode.Flex; return d; }
    public static Div FlexRow(this Div d) { d.Style.Display = DisplayMode.Flex; d.Style.FlexDirection = FlexDirection.Row; return d; }
    public static Div FlexCol(this Div d) { d.Style.Display = DisplayMode.Flex; d.Style.FlexDirection = FlexDirection.Column; return d; }
    public static Div FlexGrow(this Div d, float value = 1f) { d.Style.FlexGrow = value; return d; }
    public static Div FlexShrink(this Div d, float value = 0f) { d.Style.FlexShrink = value; return d; }
    public static Div ItemsCenter(this Div d) { d.Style.AlignItems = AlignItems.Center; return d; }
    public static Div ItemsStart(this Div d) { d.Style.AlignItems = AlignItems.Start; return d; }
    public static Div ItemsEnd(this Div d) { d.Style.AlignItems = AlignItems.End; return d; }
    public static Div JustifyCenter(this Div d) { d.Style.JustifyContent = JustifyContent.Center; return d; }
    public static Div JustifyBetween(this Div d) { d.Style.JustifyContent = JustifyContent.SpaceBetween; return d; }
    public static Div JustifyEnd(this Div d) { d.Style.JustifyContent = JustifyContent.End; return d; }
    public static Div Gap(this Div d, float px) { d.Style.Gap = px; return d; }

    public static Div W(this Div d, float px) { d.Style.Width = Length.Px(px); return d; }
    public static Div H(this Div d, float px) { d.Style.Height = Length.Px(px); return d; }
    public static Div WFull(this Div d) { d.Style.Width = Length.Full; return d; }
    public static Div HFull(this Div d) { d.Style.Height = Length.Full; return d; }
    public static Div SizeFull(this Div d) { d.Style.Width = Length.Full; d.Style.Height = Length.Full; return d; }
    public static Div MinW(this Div d, float px) { d.Style.MinWidth = Length.Px(px); return d; }
    public static Div MinH(this Div d, float px) { d.Style.MinHeight = Length.Px(px); return d; }

    public static Div P(this Div d, float px) { d.Style.Padding = Edges<float>.All(px); return d; }
    public static Div Px(this Div d, float px) { var p = d.Style.Padding; d.Style.Padding = p with { Left = px, Right = px }; return d; }
    public static Div Py(this Div d, float px) { var p = d.Style.Padding; d.Style.Padding = p with { Top = px, Bottom = px }; return d; }
    public static Div PL(this Div d, float px) { var p = d.Style.Padding; d.Style.Padding = p with { Left = px }; return d; }
    public static Div PR(this Div d, float px) { var p = d.Style.Padding; d.Style.Padding = p with { Right = px }; return d; }
    public static Div PT(this Div d, float px) { var p = d.Style.Padding; d.Style.Padding = p with { Top = px }; return d; }
    public static Div PB(this Div d, float px) { var p = d.Style.Padding; d.Style.Padding = p with { Bottom = px }; return d; }

    public static Div Bg(this Div d, Hsla color) { d.Style.Background = color; return d; }
    public static Div Bg(this Div d, uint hex, float alpha = 1f) { d.Style.Background = Hsla.FromHex(hex, alpha); return d; }
    public static Div TextColor(this Div d, Hsla color) { d.Style.TextColor = color; return d; }
    public static Div TextColor(this Div d, uint hex, float alpha = 1f) { d.Style.TextColor = Hsla.FromHex(hex, alpha); return d; }
    public static Div TextSize(this Div d, float px) { d.Style.FontSize = px; return d; }
    public static Div FontFamily(this Div d, string family) { d.Style.FontFamily = family; return d; }
    public static Div FontBold(this Div d) { d.Style.FontWeight = FontWeight.Bold; return d; }
    public static Div FontSemiBold(this Div d) { d.Style.FontWeight = FontWeight.SemiBold; return d; }
    public static Div FontMedium(this Div d) { d.Style.FontWeight = FontWeight.Medium; return d; }

    public static Div Rounded(this Div d, float px) { d.Style.CornerRadii = Corners<float>.All(px); return d; }
    public static Div Border(this Div d, float px = 1f) { d.Style.BorderWidths = Edges<float>.All(px); return d; }
    public static Div BorderR(this Div d, float px = 1f) { var b = d.Style.BorderWidths; d.Style.BorderWidths = b with { Right = px }; return d; }
    public static Div BorderB(this Div d, float px = 1f) { var b = d.Style.BorderWidths; d.Style.BorderWidths = b with { Bottom = px }; return d; }
    public static Div BorderT(this Div d, float px = 1f) { var b = d.Style.BorderWidths; d.Style.BorderWidths = b with { Top = px }; return d; }
    public static Div BorderColor(this Div d, Hsla color) { d.Style.BorderColor = color; return d; }
    public static Div BorderColor(this Div d, uint hex, float alpha = 1f) { d.Style.BorderColor = Hsla.FromHex(hex, alpha); return d; }

    public static Div ShadowSm(this Div d) { d.Style.Shadow = new BoxShadow(new Point(0, 1), 3f, 0f, Hsla.Black.Alpha(0.25f)); return d; }
    public static Div ShadowMd(this Div d) { d.Style.Shadow = new BoxShadow(new Point(0, 4), 10f, 0f, Hsla.Black.Alpha(0.32f)); return d; }
    public static Div OverflowHidden(this Div d) { d.Style.Overflow = OverflowMode.Hidden; return d; }
    public static Div OverflowScroll(this Div d) { d.Style.Overflow = OverflowMode.Scroll; return d; }
    public static Div ScrollKey(this Div d, string key) { d.ScrollKey = key; return d; }
    public static Div CursorPointer(this Div d) { d.Style.Cursor = CursorStyle.Pointer; return d; }
    public static Div CursorColResize(this Div d) { d.Style.Cursor = CursorStyle.ColResize; return d; }
}
