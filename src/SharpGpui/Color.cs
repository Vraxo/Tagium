namespace SharpGpui;

/// <summary>
/// GPUI-style HSLA color representation (hue 0..1, saturation 0..1, lightness 0..1, alpha 0..1).
/// </summary>
public readonly record struct Hsla(float H, float S, float L, float A = 1f)
{
    public static Hsla Transparent => new(0, 0, 0, 0);
    public static Hsla White => new(0, 0, 1, 1);
    public static Hsla Black => new(0, 0, 0, 1);

    public Hsla Alpha(float alpha) => this with { A = Math.Clamp(alpha, 0f, 1f) };

    public Rgba ToRgba()
    {
        if (S <= 0f)
        {
            return new Rgba(L, L, L, A);
        }

        var q = L < 0.5f ? L * (1f + S) : L + S - L * S;
        var p = 2f * L - q;
        return new Rgba(
            HueToRgb(p, q, H + 1f / 3f),
            HueToRgb(p, q, H),
            HueToRgb(p, q, H - 1f / 3f),
            A);
    }

    public static Hsla FromHex(uint rgb, float alpha = 1f) =>
        Rgba.FromHex(rgb, alpha).ToHsla();

    public static Hsla FromRgba(float r, float g, float b, float a = 1f) =>
        new Rgba(r, g, b, a).ToHsla();

    private static float HueToRgb(float p, float q, float t)
    {
        if (t < 0f) t += 1f;
        if (t > 1f) t -= 1f;
        if (t < 1f / 6f) return p + (q - p) * 6f * t;
        if (t < 1f / 2f) return q;
        if (t < 2f / 3f) return p + (q - p) * (2f / 3f - t) * 6f;
        return p;
    }
}

/// <summary>
/// Linear/sRGB floating-point RGBA color (components 0..1).
/// </summary>
public readonly record struct Rgba(float R, float G, float B, float A = 1f)
{
    public static Rgba FromHex(uint rgb, float alpha = 1f) =>
        new(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            alpha);

    public uint ToArgb32()
    {
        var a = (uint)Math.Clamp(MathF.Round(A * 255f), 0, 255);
        var r = (uint)Math.Clamp(MathF.Round(R * 255f), 0, 255);
        var g = (uint)Math.Clamp(MathF.Round(G * 255f), 0, 255);
        var b = (uint)Math.Clamp(MathF.Round(B * 255f), 0, 255);
        return (a << 24) | (r << 16) | (g << 8) | b;
    }

    public Hsla ToHsla()
    {
        var max = MathF.Max(R, MathF.Max(G, B));
        var min = MathF.Min(R, MathF.Min(G, B));
        var l = (max + min) * 0.5f;
        if (MathF.Abs(max - min) < 1e-6f)
        {
            return new Hsla(0f, 0f, l, A);
        }

        var d = max - min;
        var s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
        float h;
        if (MathF.Abs(max - R) < 1e-6f)
            h = (G - B) / d + (G < B ? 6f : 0f);
        else if (MathF.Abs(max - G) < 1e-6f)
            h = (B - R) / d + 2f;
        else
            h = (R - G) / d + 4f;

        return new Hsla(h / 6f, s, l, A);
    }
}
