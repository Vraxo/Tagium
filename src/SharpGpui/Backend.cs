namespace SharpGpui;

public enum WindowAppearance
{
    Light,
    Dark
}

public sealed record WindowOptions(
    string Title = "SharpGpui Window",
    float Width = 1280,
    float Height = 800,
    float MinWidth = 400,
    float MinHeight = 300,
    bool Centered = true,
    bool Resizable = true,
    WindowAppearance Appearance = WindowAppearance.Dark);

public readonly record struct Modifiers(
    bool Control = false,
    bool Shift = false,
    bool Alt = false,
    bool Platform = false);

public enum MouseButton
{
    Left,
    Right,
    Middle
}

public sealed record MouseDownEvent(Point Position, MouseButton Button, int ClickCount, Modifiers Modifiers);
public sealed record MouseUpEvent(Point Position, MouseButton Button, Modifiers Modifiers);
public sealed record MouseMoveEvent(Point Position, MouseButton? PressedButton, Modifiers Modifiers);
public sealed record ScrollWheelEvent(Point Position, Point Delta, Modifiers Modifiers);
public sealed record Keystroke(string Key, Modifiers Modifiers);
public sealed record KeyDownEvent(Keystroke Keystroke, bool IsHeld);
public sealed record KeyUpEvent(Keystroke Keystroke);
public sealed record TextInputEvent(string Text, Modifiers Modifiers);

/// <summary>
/// Backend-neutral clipboard access for text editing shortcuts.
/// </summary>
public interface ITextClipboard
{
    string? ClipboardText { get; set; }
}

/// <summary>
/// Backend-neutral text measurement and shaping contract.
/// </summary>
public interface ITextSystem
{
    Size MeasureText(string text, float fontSize, string fontFamily, FontWeight weight, float? maxWidth = null);
    float GetLineHeight(float fontSize, string fontFamily, FontWeight weight);
}

/// <summary>
/// Backend-neutral GPU/2D rendering contract.
/// Swap out SkiaSharp for Direct2D, Vulkan, Metal, or OpenGL by implementing this interface.
/// </summary>
public interface IRenderBackend : IDisposable
{
    string Name { get; }
    ITextSystem TextSystem { get; }

    void Resize(int width, int height, float scaleFactor);
    void Render(Scene scene, Hsla clearColor);
    void Present();
}

/// <summary>
/// Backend-neutral platform window contract.
/// </summary>
public interface IPlatformWindow : IDisposable
{
    Size ViewportSize { get; }
    float ScaleFactor { get; }
    string Title { get; set; }
    WindowAppearance Appearance { get; set; }
    IRenderBackend RenderBackend { get; }

    event Action? FrameRequested;
    event Action<Size, float>? Resized;
    event Action<MouseDownEvent>? MouseDown;
    event Action<MouseUpEvent>? MouseUp;
    event Action<MouseMoveEvent>? MouseMove;
    event Action<ScrollWheelEvent>? ScrollWheel;
    event Action<KeyDownEvent>? KeyDown;
    event Action? Closed;

    void RequestFrame();
    void Close();
}

/// <summary>
/// Optional text-input contract implemented by windows that can deliver character input,
/// key-up notifications, and clipboard contents. Keeping this separate preserves compatibility
/// with existing render-only platform window implementations.
/// </summary>
public interface ITextInputPlatformWindow : IPlatformWindow, ITextClipboard
{
    event Action<TextInputEvent>? TextInput;
    event Action<KeyUpEvent>? KeyUp;
}

/// <summary>
/// Backend-neutral platform entry point (creates windows, drives event loop).
/// </summary>
public interface IPlatform : IDisposable
{
    string Name { get; }
    IPlatformWindow OpenWindow(WindowOptions options);
    void Run(Action onReady);
    void Quit();
}
