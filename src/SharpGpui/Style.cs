namespace SharpGpui;

public enum DisplayMode { Flex, Block, None }
public enum FlexDirection { Row, Column, RowReverse, ColumnReverse }
public enum AlignItems { Start, End, Center, Stretch }
public enum JustifyContent { Start, End, Center, SpaceBetween, SpaceAround, SpaceEvenly }
public enum OverflowMode { Visible, Hidden, Scroll }
public enum CursorStyle { Default, Pointer, Text, NotAllowed, ColResize }

public readonly record struct Length(float Value, LengthUnit Unit)
{
    public static Length Auto => new(0, LengthUnit.Auto);
    public static Length Px(float value) => new(value, LengthUnit.Pixels);
    public static Length Percent(float value) => new(value, LengthUnit.Percent);
    public static Length Full => Percent(100);
    public bool IsAuto => Unit == LengthUnit.Auto;
}

public enum LengthUnit { Auto, Pixels, Percent }

/// <summary>
/// GPUI-style mutable style bag populated via fluent extension methods on elements.
/// </summary>
public sealed class Style
{
    public DisplayMode Display { get; set; } = DisplayMode.Flex;
    public FlexDirection FlexDirection { get; set; } = FlexDirection.Row;
    public AlignItems AlignItems { get; set; } = AlignItems.Stretch;
    public JustifyContent JustifyContent { get; set; } = JustifyContent.Start;
    public OverflowMode Overflow { get; set; } = OverflowMode.Visible;
    public CursorStyle Cursor { get; set; } = CursorStyle.Default;
    public ScrollbarStyle? Scrollbar { get; set; }

    public float FlexGrow { get; set; }
    public float FlexShrink { get; set; } = 1f;
    public float Gap { get; set; }

    public Length Width { get; set; } = Length.Auto;
    public Length Height { get; set; } = Length.Auto;
    public Length MinWidth { get; set; } = Length.Auto;
    public Length MinHeight { get; set; } = Length.Auto;
    public Length MaxWidth { get; set; } = Length.Auto;
    public Length MaxHeight { get; set; } = Length.Auto;

    public Edges<float> Padding { get; set; } = Edges<float>.All(0);
    public Edges<float> Margin { get; set; } = Edges<float>.All(0);
    public Edges<float> BorderWidths { get; set; } = Edges<float>.All(0);
    public Corners<float> CornerRadii { get; set; } = Corners<float>.All(0);

    public Hsla? Background { get; set; }
    public Hsla? BorderColor { get; set; }
    public Hsla? TextColor { get; set; }
    public float? FontSize { get; set; }
    public string? FontFamily { get; set; }
    public FontWeight? FontWeight { get; set; }
    public BoxShadow? Shadow { get; set; }

    public bool FlexWrap { get; set; }
}
