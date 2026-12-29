using SkiaSharp;

namespace SharpGpui.SkiaSharp;

/// <summary>
/// SkiaSharp implementation of <see cref="ITextSystem"/>.
/// </summary>
public sealed class SkiaTextSystem : ITextSystem, IDisposable
{
    private readonly Dictionary<(string Family, FontWeight Weight), SKTypeface> _typefaceCache = [];

    // Creating an SKFont allocates a new scaler context for (typeface, size).
    // Layout measures every text node and painting draws every text run on
    // every frame, so per-call font creation dominated click latency.
    // Fonts are shared for the lifetime of this text system; callers must not
    // dispose instances returned by CreateFont.
    private readonly Dictionary<(string Family, float Size, FontWeight Weight), SKFont> _fontCache = [];

    private readonly Dictionary<(string Text, float Size, string Family, FontWeight Weight), Size> _measureCache = [];

    public Size MeasureText(string text, float fontSize, string fontFamily, FontWeight weight, float? maxWidth = null)
    {
        if (string.IsNullOrEmpty(text))
            return new Size(0, GetLineHeight(fontSize, fontFamily, weight));

        var key = (text, fontSize, fontFamily, weight);
        if (!_measureCache.TryGetValue(key, out var measured))
        {
            var font = CreateFont(fontFamily, fontSize, weight);
            var metrics = font.Metrics;
            var height = MathF.Max(fontSize * 1.25f, metrics.Descent - metrics.Ascent);
            measured = new Size(font.MeasureText(text), height);

            if (_measureCache.Count > 8192)
            {
                _measureCache.Clear();
            }
            _measureCache[key] = measured;
        }

        var width = maxWidth.HasValue && measured.Width > maxWidth.Value
            ? maxWidth.Value
            : measured.Width;
        return new Size(width, measured.Height);
    }

    public float GetLineHeight(float fontSize, string fontFamily, FontWeight weight)
    {
        var font = CreateFont(fontFamily, fontSize, weight);
        var metrics = font.Metrics;
        return MathF.Max(fontSize * 1.25f, metrics.Descent - metrics.Ascent);
    }

    internal SKFont CreateFont(string fontFamily, float fontSize, FontWeight weight)
    {
        var key = (fontFamily, fontSize, weight);
        if (_fontCache.TryGetValue(key, out var cached))
            return cached;

        var typeface = GetTypeface(fontFamily, weight);
        var font = new SKFont(typeface, fontSize)
        {
            Subpixel = true,
            Edging = SKFontEdging.Antialias
        };
        _fontCache[key] = font;
        return font;
    }

    private SKTypeface GetTypeface(string fontFamily, FontWeight weight)
    {
        var key = (fontFamily, weight);
        if (_typefaceCache.TryGetValue(key, out var cached))
            return cached;

        var skWeight = weight switch
        {
            FontWeight.Thin => SKFontStyleWeight.Thin,
            FontWeight.Light => SKFontStyleWeight.Light,
            FontWeight.Normal => SKFontStyleWeight.Normal,
            FontWeight.Medium => SKFontStyleWeight.Medium,
            FontWeight.SemiBold => SKFontStyleWeight.SemiBold,
            FontWeight.Bold => SKFontStyleWeight.Bold,
            FontWeight.ExtraBold => SKFontStyleWeight.ExtraBold,
            _ => SKFontStyleWeight.Normal
        };

        var style = new SKFontStyle(skWeight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
        var typeface = SKTypeface.FromFamilyName(fontFamily, style) ?? SKTypeface.Default;
        _typefaceCache[key] = typeface;
        return typeface;
    }

    public void Dispose()
    {
        foreach (var font in _fontCache.Values)
        {
            font.Dispose();
        }
        _fontCache.Clear();

        foreach (var tf in _typefaceCache.Values)
        {
            tf.Dispose();
        }
        _typefaceCache.Clear();
        _measureCache.Clear();
    }
}

/// <summary>
/// SkiaSharp implementation of <see cref="IRenderBackend"/>.
/// Renders a backend-neutral <see cref="Scene"/> onto an offscreen or GPU-backed Skia surface.
/// </summary>
public sealed class SkiaRenderBackend : IRenderBackend
{
    private readonly SkiaTextSystem _textSystem = new();
    private readonly Dictionary<string, SKImage> _imageCache = [];
    private readonly SKPaint _textPaint = new() { IsAntialias = true };
    private SKSurface? _surface;
    private int _width = 1;
    private int _height = 1;
    private float _scaleFactor = 1f;

    public string Name => "SkiaSharp";
    public ITextSystem TextSystem => _textSystem;
    public SKSurface? Surface => _surface;

    public SkiaRenderBackend(int width = 1280, int height = 800, float scaleFactor = 1f)
    {
        Resize(width, height, scaleFactor);
    }

    public void Resize(int width, int height, float scaleFactor)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _scaleFactor = MathF.Max(0.5f, scaleFactor);

        _surface?.Dispose();
        var info = new SKImageInfo(
            (int)MathF.Ceiling(_width * _scaleFactor),
            (int)MathF.Ceiling(_height * _scaleFactor),
            SKColorType.Bgra8888,
            SKAlphaType.Premul);
        _surface = SKSurface.Create(info);
    }

    public void Render(Scene scene, Hsla clearColor)
    {
        if (_surface is null) return;

        var canvas = _surface.Canvas;
        canvas.Save();
        canvas.Scale(_scaleFactor, _scaleFactor);
        canvas.Clear(ToSKColor(clearColor));

        // 1. Shadows
        foreach (var shadow in scene.Shadows.OrderBy(s => s.Order))
        {
            DrawShadow(canvas, shadow);
        }

        // 2. Quads (backgrounds + borders)
        foreach (var quad in scene.Quads.OrderBy(q => q.Order))
        {
            DrawQuad(canvas, quad);
        }

        // 3. Images
        foreach (var img in scene.Images.OrderBy(i => i.Order))
        {
            DrawImage(canvas, img);
        }

        // 4. Text runs
        foreach (var run in scene.TextRuns.OrderBy(t => t.Order))
        {
            DrawTextRun(canvas, run);
        }

        canvas.Restore();
        canvas.Flush();
    }

    public void Present()
    {
        // Hook point for swapchain / window surface blitting in platform host.
    }

    public SKImage? Snapshot() => _surface?.Snapshot();

    private static void DrawShadow(SKCanvas canvas, ShadowPrimitive shadow)
    {
        if (IsFullyClipped(shadow.Bounds, shadow.ContentMask))
            return;

        canvas.Save();
        canvas.ClipRect(ToSKRect(shadow.ContentMask));

        var rect = ToSKRect(shadow.Bounds);
        rect.Offset(shadow.Shadow.Offset.X, shadow.Shadow.Offset.Y);
        if (shadow.Shadow.SpreadRadius != 0f)
            rect.Inflate(shadow.Shadow.SpreadRadius, shadow.Shadow.SpreadRadius);

        using var roundRect = CreateRoundRect(rect, shadow.CornerRadii);
        using var paint = new SKPaint
        {
            Color = ToSKColor(shadow.Shadow.Color),
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            MaskFilter = shadow.Shadow.BlurRadius > 0
                ? SKMaskFilter.CreateBlur(SKBlurStyle.Normal, shadow.Shadow.BlurRadius * 0.5f)
                : null
        };
        canvas.DrawRoundRect(roundRect, paint);
        canvas.Restore();
    }

    private static void DrawQuad(SKCanvas canvas, QuadPrimitive quad)
    {
        if (IsFullyClipped(quad.Bounds, quad.ContentMask))
            return;

        canvas.Save();
        canvas.ClipRect(ToSKRect(quad.ContentMask));

        var rect = ToSKRect(quad.Bounds);
        using var roundRect = CreateRoundRect(rect, quad.CornerRadii);

        if (quad.Background.A > 0f)
        {
            using var fillPaint = new SKPaint
            {
                Color = ToSKColor(quad.Background),
                IsAntialias = true,
                Style = SKPaintStyle.Fill
            };
            canvas.DrawRoundRect(roundRect, fillPaint);
        }

        var bw = quad.BorderWidths;
        if (quad.BorderColor.A > 0f && (bw.Top > 0 || bw.Right > 0 || bw.Bottom > 0 || bw.Left > 0))
        {
            using var borderPaint = new SKPaint
            {
                Color = ToSKColor(quad.BorderColor),
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = MathF.Max(MathF.Max(bw.Top, bw.Bottom), MathF.Max(bw.Left, bw.Right))
            };
            canvas.DrawRoundRect(roundRect, borderPaint);
        }

        canvas.Restore();
    }

    private void DrawImage(SKCanvas canvas, ImagePrimitive img)
    {
        // Skip before resolving/decoding so below-the-fold thumbnails in
        // scroll containers cost nothing until they scroll into view.
        if (IsFullyClipped(img.Bounds, img.ContentMask))
            return;

        var skImage = ResolveImage(img);
        if (skImage is null) return;

        canvas.Save();
        canvas.ClipRect(ToSKRect(img.ContentMask));
        using var roundRect = CreateRoundRect(ToSKRect(img.Bounds), img.CornerRadii);
        canvas.ClipRoundRect(roundRect, SKClipOperation.Intersect, true);

        var dest = ToSKRect(img.Bounds);
        canvas.DrawImage(skImage, dest);
        canvas.Restore();
    }

    private void DrawTextRun(SKCanvas canvas, TextRunPrimitive run)
    {
        // Text runs carry no bounds; cull by origin point against the mask.
        if (!run.ContentMask.Size.IsEmpty && !run.ContentMask.Contains(run.Origin))
            return;

        canvas.Save();
        canvas.ClipRect(ToSKRect(run.ContentMask));

        var font = _textSystem.CreateFont(run.FontFamily, run.FontSize, run.Weight);
        _textPaint.Color = ToSKColor(run.Color);

        var baselineY = run.Origin.Y - font.Metrics.Ascent;
        canvas.DrawText(run.Text, run.Origin.X, baselineY, SKTextAlign.Left, font, _textPaint);
        canvas.Restore();
    }

    private static bool IsFullyClipped(Bounds bounds, Bounds contentMask) =>
        !contentMask.Size.IsEmpty && bounds.Intersect(contentMask).Size.IsEmpty;

    private SKImage? ResolveImage(ImagePrimitive img)
    {
        if (img.SourcePath is not null && _imageCache.TryGetValue(img.SourcePath, out var cached))
            return cached;

        SKImage? decoded = null;
        if (!img.EncodedBytes.IsEmpty)
        {
            decoded = SKImage.FromEncodedData(img.EncodedBytes.Span);
        }
        else if (img.SourcePath is not null && File.Exists(img.SourcePath))
        {
            using var data = SKData.Create(img.SourcePath);
            if (data is not null)
                decoded = SKImage.FromEncodedData(data);
        }

        if (decoded is not null)
        {
            // Cache a downscaled copy: drawing a full-resolution photo scaled
            // down to a thumbnail on every frame (CPU canvas) dominated
            // per-frame cost. Largest display size in consumers is the
            // ~300px inspector preview (x2 DPI = ~600 device px).
            var scaled = DownscaleForCache(decoded, MaxCachedImageDimension);
            if (!ReferenceEquals(scaled, decoded))
            {
                decoded.Dispose();
                decoded = scaled;
            }
        }

        if (decoded is not null && img.SourcePath is not null)
            _imageCache[img.SourcePath] = decoded;

        return decoded;
    }

    private const int MaxCachedImageDimension = 768;

    private static SKImage DownscaleForCache(SKImage image, int maxDimension)
    {
        int largest = Math.Max(image.Width, image.Height);
        if (largest <= maxDimension)
            return image;

        float scale = maxDimension / (float)largest;
        int width = Math.Max(1, (int)MathF.Round(image.Width * scale));
        int height = Math.Max(1, (int)MathF.Round(image.Height * scale));

        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.DrawImage(image, new SKRect(0, 0, width, height));
        }
        return SKImage.FromBitmap(bitmap);
    }

    private static SKRect ToSKRect(Bounds b) => new(b.Left, b.Top, b.Right, b.Bottom);

    private static SKRoundRect CreateRoundRect(SKRect rect, Corners<float> radii)
    {
        var rr = new SKRoundRect();
        rr.SetRectRadii(rect, [
            new SKPoint(radii.TopLeft, radii.TopLeft),
            new SKPoint(radii.TopRight, radii.TopRight),
            new SKPoint(radii.BottomRight, radii.BottomRight),
            new SKPoint(radii.BottomLeft, radii.BottomLeft)
        ]);
        return rr;
    }

    private static SKColor ToSKColor(Hsla hsla)
    {
        var rgba = hsla.ToRgba();
        return new SKColor(
            (byte)Math.Clamp(MathF.Round(rgba.R * 255f), 0, 255),
            (byte)Math.Clamp(MathF.Round(rgba.G * 255f), 0, 255),
            (byte)Math.Clamp(MathF.Round(rgba.B * 255f), 0, 255),
            (byte)Math.Clamp(MathF.Round(rgba.A * 255f), 0, 255));
    }

    public void Dispose()
    {
        foreach (var img in _imageCache.Values)
        {
            img.Dispose();
        }
        _imageCache.Clear();
        _textPaint.Dispose();
        _surface?.Dispose();
        _textSystem.Dispose();
    }
}
