using System.Runtime.InteropServices;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using SkiaSharp;
using GpuiMouseButton = SharpGpui.MouseButton;
using GpuiWindowOptions = SharpGpui.WindowOptions;
using SilkMouseButton = Silk.NET.Input.MouseButton;
using SilkWindow = Silk.NET.Windowing.Window;
using SilkWindowOptions = Silk.NET.Windowing.WindowOptions;
using SilkGlfw = Silk.NET.GLFW;
using SilkGlfwWindowing = Silk.NET.Windowing.Glfw.GlfwWindowing;

namespace SharpGpui.SkiaSharp;

/// <summary>
/// Silk.NET-backed <see cref="IPlatformWindow"/> that displays a <see cref="SkiaRenderBackend"/>
/// surface in a real native OS window with live mouse, scroll, keyboard, and resize events.
/// </summary>
public sealed class SilkNetSkiaWindow : ITextInputPlatformWindow
{
    private const int ScaleToMonitorHint = 0x0002200C;

    private readonly IWindow _window;
    private readonly SkiaRenderBackend _backend;
    private IInputContext? _input;
    private GL? _gl;
    private uint _texture;
    private int _textureWidth;
    private int _textureHeight;
    private uint _vao;
    private uint _vbo;
    private uint _program;
    private volatile bool _needsRedraw = true;
    private bool _disposed;
    private Size _viewportSize;
    private float _scaleFactor = 1f;
    private float _dpiScale = 1f;
    private float? _reportedDpiScale;

    public Size ViewportSize => _viewportSize;
    public float ScaleFactor => _scaleFactor;
    public string Title
    {
        get => _window.Title;
        set => _window.Title = value;
    }
    private WindowAppearance _appearance;

    public WindowAppearance Appearance
    {
        get => _appearance;
        set
        {
            if (_appearance == value)
                return;
            _appearance = value;
            ApplyWindowsTitleBar();
        }
    }
    public IRenderBackend RenderBackend => _backend;
    public SkiaRenderBackend SkiaBackend => _backend;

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

    public string? ClipboardText
    {
        get => PrimaryKeyboard?.ClipboardText;
        set
        {
            if (PrimaryKeyboard is { } keyboard)
            {
                keyboard.ClipboardText = value ?? string.Empty;
            }
        }
    }

    private IKeyboard? PrimaryKeyboard => _input?.Keyboards.FirstOrDefault();

    public SilkNetSkiaWindow(GpuiWindowOptions options)
    {
        _appearance = options.Appearance;
        _viewportSize = new Size(options.Width, options.Height);
        _backend = new SkiaRenderBackend((int)options.Width, (int)options.Height, 1f);

        if (OperatingSystem.IsWindows())
        {
            // GLFW 3.4 (bundled with Silk.NET 2.22.0) supports this hint.
            // Its Win32 backend scales the client area when the monitor DPI
            // changes, keeping GPUI's logical size consistent with Blazor.
            SilkGlfwWindowing.Use();
            SilkGlfw.GlfwProvider.GLFW.Value.WindowHint(
                (SilkGlfw.WindowHintInt)ScaleToMonitorHint,
                1);
        }

        var silkOptions = SilkWindowOptions.Default with
        {
            Title = options.Title,
            Size = new Vector2D<int>((int)MathF.Max(1, options.Width), (int)MathF.Max(1, options.Height)),
            VSync = true,
            WindowBorder = options.Resizable ? WindowBorder.Resizable : WindowBorder.Fixed,
            API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.Default, new APIVersion(3, 3))
        };

        _window = SilkWindow.Create(silkOptions);
        _window.Load += OnLoad;
        _window.Render += OnRender;
        _window.Resize += OnResize;
        _window.FramebufferResize += OnFramebufferResize;
        _window.Closing += OnClosing;
    }

    public void Run() => _window.Run();

    public void RequestFrame() => _needsRedraw = true;

    public void Close() => _window.Close();

    private void OnLoad()
    {
        _gl = GL.GetApi(_window);
        InitializeGlPipeline(_gl);

        _scaleFactor = ComputeScaleFactor();
        _viewportSize = GetLogicalViewportSize(_window.Size);
        _backend.Resize((int)_viewportSize.Width, (int)_viewportSize.Height, _scaleFactor);
        ReportWindowScale();

        _input = _window.CreateInput();
        foreach (var mouse in _input.Mice)
        {
            mouse.MouseDown += (m, btn) =>
                MouseDown?.Invoke(new MouseDownEvent(
                    ToLogicalPoint(new Point(m.Position.X, m.Position.Y)),
                    MapMouseButton(btn),
                    1,
                    CurrentModifiers()));

            mouse.MouseUp += (m, btn) =>
                MouseUp?.Invoke(new MouseUpEvent(
                    ToLogicalPoint(new Point(m.Position.X, m.Position.Y)),
                    MapMouseButton(btn),
                    CurrentModifiers()));

            mouse.MouseMove += (_, pos) =>
                MouseMove?.Invoke(new MouseMoveEvent(ToLogicalPoint(new Point(pos.X, pos.Y)), null, CurrentModifiers()));

            mouse.Scroll += (m, wheel) =>
                ScrollWheel?.Invoke(new ScrollWheelEvent(
                    ToLogicalPoint(new Point(m.Position.X, m.Position.Y)),
                    new Point(wheel.X, wheel.Y),
                    CurrentModifiers()));
        }

        foreach (var keyboard in _input.Keyboards)
        {
            keyboard.KeyDown += (_, key, _) =>
                KeyDown?.Invoke(new KeyDownEvent(new Keystroke(key.ToString(), CurrentModifiers()), false));
            keyboard.KeyUp += (_, key, _) =>
                KeyUp?.Invoke(new KeyUpEvent(new Keystroke(key.ToString(), CurrentModifiers())));
            keyboard.KeyChar += (_, character) =>
                TextInput?.Invoke(new TextInputEvent(character.ToString(), CurrentModifiers()));
        }

        _needsRedraw = true;

        // Windows: Mica backdrop + immersive dark/light title bar following
        // the app appearance, like the Blazor app. No-op elsewhere.
        ApplyWindowsTitleBar();
    }

    private void ApplyWindowsTitleBar()
    {
        var hwnd = WindowsMicaBackdrop.ResolveCurrentProcessWindowHandle(_window.Title);
        _ = WindowsMicaBackdrop.TryApply(hwnd);
        _ = WindowsMicaBackdrop.SetImmersiveDarkMode(hwnd, _appearance == WindowAppearance.Dark);
    }

    private void OnRender(double deltaSeconds)
    {
        if (_gl is null || _disposed)
            return;

        if (_needsRedraw)
        {
            _needsRedraw = false;
            FrameRequested?.Invoke();
            UploadSurfaceToTexture(_gl);
        }

        var fb = _window.FramebufferSize;
        _gl.Viewport(0, 0, (uint)Math.Max(1, fb.X), (uint)Math.Max(1, fb.Y));
        if (Appearance == WindowAppearance.Dark)
            _gl.ClearColor(0x18 / 255f, 0x18 / 255f, 0x18 / 255f, 1f);
        else
            _gl.ClearColor(0xF6 / 255f, 0xF6 / 255f, 0xF9 / 255f, 1f);
        _gl.Clear(ClearBufferMask.ColorBufferBit);

        _gl.UseProgram(_program);
        _gl.ActiveTexture(TextureUnit.Texture0);
        _gl.BindTexture(TextureTarget.Texture2D, _texture);
        _gl.BindVertexArray(_vao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 6);
    }

    private void OnResize(Vector2D<int> newSize)
    {
        _scaleFactor = ComputeScaleFactor();
        _viewportSize = GetLogicalViewportSize(newSize);
        ReportWindowScale();
        Resized?.Invoke(_viewportSize, _scaleFactor);
        _needsRedraw = true;
    }

    private void OnFramebufferResize(Vector2D<int> newFbSize)
    {
        _scaleFactor = ComputeScaleFactor();
        _viewportSize = GetLogicalViewportSize(_window.Size);
        ReportWindowScale();
        Resized?.Invoke(_viewportSize, _scaleFactor);
        _needsRedraw = true;
    }

    private void OnClosing()
    {
        Closed?.Invoke();
    }

    private float ComputeScaleFactor()
    {
        var windowWidth = Math.Max(1, _window.Size.X);
        var framebufferWidth = Math.Max(1, _window.FramebufferSize.X);
        var framebufferScale = (float)framebufferWidth / windowWidth;

        if (!OperatingSystem.IsWindows())
        {
            _dpiScale = 1f;
            return MathF.Max(1f, framebufferScale);
        }

        // With GLFW_SCALE_TO_MONITOR, Size and FramebufferSize are physical
        // pixels. Content scale converts them to the logical CSS-pixel space
        // used by GPUI; it is not an additional font-size multiplier.
        _dpiScale = GetWindowsContentScale();
        return MathF.Max(0.5f, framebufferScale * _dpiScale);
    }

    private Size GetLogicalViewportSize(Vector2D<int> nativeSize)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new Size(MathF.Max(1, nativeSize.X), MathF.Max(1, nativeSize.Y));
        }

        var scale = MathF.Max(0.5f, _dpiScale);
        return new Size(
            MathF.Max(1, nativeSize.X / scale),
            MathF.Max(1, nativeSize.Y / scale));
    }

    private Point ToLogicalPoint(Point point)
    {
        if (!OperatingSystem.IsWindows())
        {
            return point;
        }

        var scale = MathF.Max(0.5f, _dpiScale);
        return new Point(point.X / scale, point.Y / scale);
    }

    private unsafe float GetWindowsContentScale()
    {
        var glfw = SilkGlfwWindowing.GetExistingApi(_window);
        var handle = SilkGlfwWindowing.GetHandle(_window);
        if (glfw is not null && handle != null)
        {
            var monitor = glfw.GetWindowMonitor(handle);
            if (monitor != null)
            {
                glfw.GetMonitorContentScale(monitor, out var xScale, out var yScale);
                // Windows display scaling is uniform; use x and retain y as a
                // fallback for a backend that only reports one axis.
                var scale = xScale > 0 ? xScale : yScale;
                if (scale > 0)
                {
                    return scale;
                }
            }
        }

        // Fallback for a native window that does not expose GLFW handle data.
        if (_window.Native?.Win32 is { } nativeWindow && nativeWindow.Hwnd != IntPtr.Zero)
        {
            try
            {
                var dpi = GetDpiForWindow(nativeWindow.Hwnd);
                return dpi > 0 ? dpi / 96f : 1f;
            }
            catch (EntryPointNotFoundException)
            {
                // GetDpiForWindow is unavailable before Windows 10 1607.
            }
        }

        return 1f;
    }

    private void ReportWindowScale()
    {
        if (!OperatingSystem.IsWindows() || _reportedDpiScale == _dpiScale)
        {
            return;
        }

        _reportedDpiScale = _dpiScale;
        Console.WriteLine(
            $"[SharpGpui] Windows content scale {_dpiScale:0.###}x; " +
            $"client {_window.Size.X}x{_window.Size.Y}, " +
            $"framebuffer {_window.FramebufferSize.X}x{_window.FramebufferSize.Y}, " +
            $"logical viewport {_viewportSize.Width:0.##}x{_viewportSize.Height:0.##}");
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    private Modifiers CurrentModifiers()
    {
        if (_input is null || _input.Keyboards.Count == 0)
            return new Modifiers();

        var kb = _input.Keyboards[0];
        return new Modifiers(
            Control: kb.IsKeyPressed(Key.ControlLeft) || kb.IsKeyPressed(Key.ControlRight),
            Shift: kb.IsKeyPressed(Key.ShiftLeft) || kb.IsKeyPressed(Key.ShiftRight),
            Alt: kb.IsKeyPressed(Key.AltLeft) || kb.IsKeyPressed(Key.AltRight),
            Platform: kb.IsKeyPressed(Key.SuperLeft) || kb.IsKeyPressed(Key.SuperRight));
    }

    private static GpuiMouseButton MapMouseButton(SilkMouseButton button) => button switch
    {
        SilkMouseButton.Right => GpuiMouseButton.Right,
        SilkMouseButton.Middle => GpuiMouseButton.Middle,
        _ => GpuiMouseButton.Left
    };

    private unsafe void InitializeGlPipeline(GL gl)
    {
        const string vertexSource = """
            #version 330 core
            layout (location = 0) in vec2 aPos;
            layout (location = 1) in vec2 aTexCoord;
            out vec2 vTexCoord;
            void main()
            {
                gl_Position = vec4(aPos, 0.0, 1.0);
                vTexCoord = aTexCoord;
            }
            """;

        const string fragmentSource = """
            #version 330 core
            in vec2 vTexCoord;
            out vec4 FragColor;
            uniform sampler2D uTexture;
            void main()
            {
                FragColor = texture(uTexture, vTexCoord);
            }
            """;

        var vert = CompileShader(gl, ShaderType.VertexShader, vertexSource);
        var frag = CompileShader(gl, ShaderType.FragmentShader, fragmentSource);

        _program = gl.CreateProgram();
        gl.AttachShader(_program, vert);
        gl.AttachShader(_program, frag);
        gl.LinkProgram(_program);
        gl.DeleteShader(vert);
        gl.DeleteShader(frag);

        float[] vertices =
        [
            // pos      // uv (flipped Y so Skia top-left matches screen top-left)
            -1f,  1f,   0f, 0f,
            -1f, -1f,   0f, 1f,
             1f, -1f,   1f, 1f,

            -1f,  1f,   0f, 0f,
             1f, -1f,   1f, 1f,
             1f,  1f,   1f, 0f
        ];

        _vao = gl.GenVertexArray();
        _vbo = gl.GenBuffer();

        gl.BindVertexArray(_vao);
        gl.BindBuffer(BufferTargetARB.ArrayBuffer, _vbo);
        fixed (float* vPtr = vertices)
        {
            gl.BufferData(BufferTargetARB.ArrayBuffer, (nuint)(vertices.Length * sizeof(float)), vPtr, BufferUsageARB.StaticDraw);
        }

        const uint stride = 4 * sizeof(float);
        gl.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride, (void*)0);
        gl.EnableVertexAttribArray(0);
        gl.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, (void*)(2 * sizeof(float)));
        gl.EnableVertexAttribArray(1);

        _texture = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, _texture);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
    }

    private unsafe void UploadSurfaceToTexture(GL gl)
    {
        var surface = _backend.Surface;
        if (surface is null)
            return;

        using var pixmap = surface.PeekPixels();
        if (pixmap is null)
            return;

        var pixels = pixmap.GetPixels();
        if (pixels == IntPtr.Zero)
            return;

        gl.BindTexture(TextureTarget.Texture2D, _texture);
        if (pixmap.Width == _textureWidth && pixmap.Height == _textureHeight)
        {
            // Same-size upload: update in place instead of reallocating the
            // texture storage on every frame.
            gl.TexSubImage2D(
                TextureTarget.Texture2D,
                0,
                0,
                0,
                (uint)pixmap.Width,
                (uint)pixmap.Height,
                PixelFormat.Bgra,
                PixelType.UnsignedByte,
                (void*)pixels);
        }
        else
        {
            gl.TexImage2D(
                TextureTarget.Texture2D,
                0,
                InternalFormat.Rgba8,
                (uint)pixmap.Width,
                (uint)pixmap.Height,
                0,
                PixelFormat.Bgra,
                PixelType.UnsignedByte,
                (void*)pixels);
            _textureWidth = pixmap.Width;
            _textureHeight = pixmap.Height;
        }
    }

    private static uint CompileShader(GL gl, ShaderType type, string source)
    {
        var shader = gl.CreateShader(type);
        gl.ShaderSource(shader, source);
        gl.CompileShader(shader);
        return shader;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_gl is not null)
        {
            if (_texture != 0) _gl.DeleteTexture(_texture);
            if (_vbo != 0) _gl.DeleteBuffer(_vbo);
            if (_vao != 0) _gl.DeleteVertexArray(_vao);
            if (_program != 0) _gl.DeleteProgram(_program);
        }

        _input?.Dispose();
        _backend.Dispose();
        _window.Dispose();
    }
}

/// <summary>
/// Silk.NET <see cref="IPlatform"/> implementation for running SharpGpui + SkiaSharp in a native OS window.
/// </summary>
public sealed class SilkNetSkiaPlatform : IPlatform
{
    private readonly List<SilkNetSkiaWindow> _windows = [];

    public string Name => "Silk.NET + SkiaSharp";

    public IPlatformWindow OpenWindow(GpuiWindowOptions options)
    {
        var window = new SilkNetSkiaWindow(options);
        _windows.Add(window);
        return window;
    }

    public void Run(Action onReady)
    {
        onReady();
        if (_windows.Count > 0)
        {
            _windows[0].Run();
        }
    }

    public void Quit()
    {
        foreach (var w in _windows)
        {
            w.Close();
        }
    }

    public void Dispose()
    {
        foreach (var w in _windows)
        {
            w.Dispose();
        }
        _windows.Clear();
    }
}
