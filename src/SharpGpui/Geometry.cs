namespace SharpGpui;

public readonly record struct Point(float X, float Y)
{
    public static Point Zero => new(0, 0);

    public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
    public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
    public static Point operator *(Point p, float s) => new(p.X * s, p.Y * s);
}

public readonly record struct Size(float Width, float Height)
{
    public static Size Zero => new(0, 0);

    public bool IsEmpty => Width <= 0 || Height <= 0;
}

public readonly record struct Bounds(Point Origin, Size Size)
{
    public float Left => Origin.X;
    public float Top => Origin.Y;
    public float Right => Origin.X + Size.Width;
    public float Bottom => Origin.Y + Size.Height;
    public float Width => Size.Width;
    public float Height => Size.Height;

    public static Bounds Zero => new(Point.Zero, Size.Zero);

    public static Bounds FromXYWH(float x, float y, float width, float height) =>
        new(new Point(x, y), new Size(width, height));

    public bool Contains(Point p) =>
        p.X >= Left && p.X <= Right && p.Y >= Top && p.Y <= Bottom;

    public Bounds Intersect(Bounds other)
    {
        var left = MathF.Max(Left, other.Left);
        var top = MathF.Max(Top, other.Top);
        var right = MathF.Min(Right, other.Right);
        var bottom = MathF.Min(Bottom, other.Bottom);
        return right <= left || bottom <= top
            ? Zero
            : FromXYWH(left, top, right - left, bottom - top);
    }

    public Bounds Inset(Edges<float> edges) =>
        FromXYWH(
            Left + edges.Left,
            Top + edges.Top,
            MathF.Max(0, Width - edges.Left - edges.Right),
            MathF.Max(0, Height - edges.Top - edges.Bottom));

    public Bounds Offset(Point delta) => new(Origin + delta, Size);
}

public readonly record struct Edges<T>(T Top, T Right, T Bottom, T Left) where T : struct
{
    public static Edges<T> All(T value) => new(value, value, value, value);
    public static Edges<T> XY(T horizontal, T vertical) => new(vertical, horizontal, vertical, horizontal);
}

public readonly record struct Corners<T>(T TopLeft, T TopRight, T BottomRight, T BottomLeft) where T : struct
{
    public static Corners<T> All(T value) => new(value, value, value, value);
}

public readonly record struct AvailableSpace(float? Value)
{
    public static AvailableSpace Definite(float pixels) => new(pixels);
    public static AvailableSpace MinContent => new(null);
    public static AvailableSpace MaxContent => new(null);
    public bool IsDefinite => Value.HasValue;
}
