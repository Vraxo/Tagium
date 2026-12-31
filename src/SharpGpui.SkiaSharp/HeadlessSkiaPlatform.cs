namespace SharpGpui.SkiaSharp;

/// <summary>
/// A SkiaSharp-backed <see cref="IPlatformWindow"/> that runs the full GPUI layout, prepaint,
/// paint, and Skia rasterization pipeline without requiring a native OS window handle.
/// Replace or wrap with a Win32/GLFW/SDL native window host for interactive display.
/// </summary>
public sealed class HeadlessSkiaWindow : ITextInputPlatformWindow
{
    private SkiaRenderBackend? _backend;
    private Size _viewportSize;
    private float _scaleFactor;

    public Size ViewportSize => _viewportSize;
    public float ScaleFactor => _scaleFactor;
    public string Title { get; set; }
    public WindowAppearance Appearance { get; set; }
    public IRenderBackend RenderBackend => Backend;
    public SkiaRenderBackend SkiaBackend => Backend;

    private SkiaRenderBackend Backend => _backend ??= new SkiaRenderBackend(
        (int)_viewportSize.Width,
        (int)_viewportSize.Height,
        _scaleFactor);

    public event Action? FrameRequested;
    public event Action<Size, float>? Resized;
    public event Action<MouseDownEvent>? MouseDown;
    public event Action<MouseUpEvent>? MouseUp;
    public event Action<MouseMoveEvent>? MouseMove;
    public event Action<ScrollWheelEvent>? ScrollWheel;
    public event Action<KeyDownEvent>? KeyDown;
    public event Action<TextInputEvent>? TextInput;
    public event Action<KeyUpEvent>? KeyUp;
    public event Action? Closed;

    public string? ClipboardText { get; set; } = string.Empty;

    public HeadlessSkiaWindow(WindowOptions options, float scaleFactor = 1f)
    {
        Title = options.Title;
        Appearance = options.Appearance;
        _viewportSize = new Size(options.Width, options.Height);
        _scaleFactor = scaleFactor;
    }

    public void RequestFrame() => FrameRequested?.Invoke();

    public void SimulateResize(float width, float height, float scaleFactor = 1f)
    {
        _viewportSize = new Size(width, height);
        _scaleFactor = scaleFactor;
        if (_backend is not null)
        {
            _backend.Resize((int)width, (int)height, scaleFactor);
        }
        Resized?.Invoke(_viewportSize, scaleFactor);
    }

    public void SimulateClick(Point position, MouseButton button = MouseButton.Left)
    {
        MouseDown?.Invoke(new MouseDownEvent(position, button, 1, new Modifiers()));
        MouseUp?.Invoke(new MouseUpEvent(position, button, new Modifiers()));
    }

    public void SimulateMouseMove(Point position) =>
        MouseMove?.Invoke(new MouseMoveEvent(position, null, new Modifiers()));

    public void SimulateScroll(Point position, Point delta) =>
        ScrollWheel?.Invoke(new ScrollWheelEvent(position, delta, new Modifiers()));

    public void SimulateKeyDown(Keystroke keystroke) =>
        KeyDown?.Invoke(new KeyDownEvent(keystroke, false));

    public void SimulateKeyUp(Keystroke keystroke) =>
        KeyUp?.Invoke(new KeyUpEvent(keystroke));

    public void SimulateTextInput(string text, Modifiers modifiers = default) =>
        TextInput?.Invoke(new TextInputEvent(text, modifiers));

    public void Close() => Closed?.Invoke();

    public void Dispose() => _backend?.Dispose();
}

/// <summary>
/// Headless SkiaSharp <see cref="IPlatform"/> implementation.
/// </summary>
public sealed class HeadlessSkiaPlatform : IPlatform
{
    private bool _running;

    public string Name => "HeadlessSkia";

    public IPlatformWindow OpenWindow(WindowOptions options) => new HeadlessSkiaWindow(options);

    public void Run(Action onReady)
    {
        _running = true;
        onReady();
    }

    public void Quit() => _running = false;

    public bool IsRunning => _running;

    public void Dispose() => _running = false;
}
