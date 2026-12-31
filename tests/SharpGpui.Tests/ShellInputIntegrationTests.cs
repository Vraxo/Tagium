using System.Reflection;
using AwesomeAssertions;
using SharpGpui;
using Tagium.SharpGpui;
using GpuiWindow = SharpGpui.Window;

namespace SharpGpui.Tests;

public sealed class ShellInputIntegrationTests
{
    [Fact]
    public void ShellView_FocusesEditsAndCommitsThroughPlatformEvents()
    {
        using var platform = new TestPlatform();
        using var app = new GpuiApp(platform);
        var shell = new ShellView();
        app.OnKeyDown(shell.HandleKeyDown);
        app.OnTextInput(shell.HandleTextInput);
        app.OnFocusChanged(shell.HandleFocusChanged);

        app.Run(_ =>
        {
            var window = app.OpenWindow(
                new WindowOptions(Width: 1280, Height: 800),
                _ => shell);
            window.RenderFrame();
            var platformWindow = (TestPlatformWindow)window.PlatformWindow;
            var hitboxes = GetField<List<Hitbox>>(window, "_hitboxes");
            var searchHitbox = hitboxes.Single(hitbox => hitbox.FocusHandle is not null);

            platformWindow.SimulateClick(new Point(
                searchHitbox.Bounds.Left + 20,
                searchHitbox.Bounds.Top + searchHitbox.Bounds.Height / 2));
            window.FocusedHandle.Should().Be(searchHitbox.FocusHandle);

            platformWindow.SimulateTextInput("a😀");
            platformWindow.SimulateKeyDown(new Keystroke("Enter", new Modifiers()));
            GetNavigation(shell).SearchQuery.Should().Be("a😀");

            platformWindow.SimulateKeyDown(new Keystroke("Home", new Modifiers()));
            platformWindow.SimulateKeyDown(new Keystroke("Delete", new Modifiers()));
            platformWindow.SimulateKeyDown(new Keystroke("Enter", new Modifiers()));
            GetNavigation(shell).SearchQuery.Should().Be("😀");
        });
    }

    [Fact]
    public void SidebarView_FocusesEditsAndClearsThroughPlatformEvents()
    {
        using var platform = new TestPlatform();
        using var app = new GpuiApp(platform);
        var shell = new ShellView();
        app.OnKeyDown(shell.HandleKeyDown);
        app.OnTextInput(shell.HandleTextInput);
        app.OnFocusChanged(shell.HandleFocusChanged);

        app.Run(_ =>
        {
            var window = app.OpenWindow(
                new WindowOptions(Width: 1280, Height: 800),
                _ => shell);
            window.RenderFrame();
            var sidebar = GetField<SidebarView>(shell, "_sidebar");
            typeof(SidebarView)
                .GetMethod("ToggleTagSearch", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(sidebar, new object?[] { window });
            window.RenderFrame();

            var platformWindow = (TestPlatformWindow)window.PlatformWindow;
            var hitboxes = GetField<List<Hitbox>>(window, "_hitboxes");
            var tagHitbox = hitboxes.Single(hitbox =>
                hitbox.FocusHandle is not null && hitbox.Bounds.Left < 250);
            platformWindow.SimulateClick(new Point(
                tagHitbox.Bounds.Left + 35,
                tagHitbox.Bounds.Top + tagHitbox.Bounds.Height / 2));

            var editor = GetField<TextEditingState>(sidebar, "_tagFilterEditor");
            platformWindow.SimulateTextInput("rock");
            editor.Text.Should().Be("rock");

            platformWindow.SimulateKeyDown(new Keystroke("Home", new Modifiers()));
            platformWindow.SimulateKeyDown(new Keystroke("Delete", new Modifiers()));
            editor.Text.Should().Be("ock");

            platformWindow.SimulateKeyDown(new Keystroke("Escape", new Modifiers()));
            editor.Text.Should().BeEmpty();
            sidebar.IsTagSearchOpen.Should().BeFalse();
            window.FocusedHandle.Should().BeNull();
        });
    }

    private static ShellNavigationState GetNavigation(ShellView shell) =>
        GetField<ShellNavigationState>(shell, "_navigation");

    private static T GetField<T>(object target, string name)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        field.Should().NotBeNull();
        return (T)field!.GetValue(target)!;
    }

    private sealed class TestPlatform : IPlatform
    {
        public string Name => "Test";

        public IPlatformWindow OpenWindow(WindowOptions options) => new TestPlatformWindow(options);

        public void Run(Action onReady) => onReady();

        public void Quit()
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class TestPlatformWindow : ITextInputPlatformWindow
    {
        public TestPlatformWindow(WindowOptions options)
        {
            Title = options.Title;
            Appearance = options.Appearance;
            ViewportSize = new Size(options.Width, options.Height);
        }

        public Size ViewportSize { get; private set; }
        public float ScaleFactor => 1;
        public string Title { get; set; }
        public WindowAppearance Appearance { get; set; }
        public IRenderBackend RenderBackend { get; } = new TestRenderBackend();
        public string? ClipboardText { get; set; }

        public event Action? FrameRequested;
        public event Action<Size, float>? Resized;
        public event Action<MouseDownEvent>? MouseDown;
        public event Action<MouseUpEvent>? MouseUp;
        public event Action<MouseMoveEvent>? MouseMove;
        public event Action<ScrollWheelEvent>? ScrollWheel;
        public event Action<KeyDownEvent>? KeyDown;
        public event Action<KeyUpEvent>? KeyUp;
        public event Action<TextInputEvent>? TextInput;
        public event Action? Closed;

        public void RequestFrame() => FrameRequested?.Invoke();
        public void Close() => Closed?.Invoke();
        public void Dispose()
        {
        }

        public void SimulateClick(Point position)
        {
            MouseDown?.Invoke(new MouseDownEvent(position, MouseButton.Left, 1, new Modifiers()));
            MouseUp?.Invoke(new MouseUpEvent(position, MouseButton.Left, new Modifiers()));
        }

        public void SimulateKeyDown(Keystroke keystroke) =>
            KeyDown?.Invoke(new KeyDownEvent(keystroke, false));

        public void SimulateKeyUp(Keystroke keystroke) =>
            KeyUp?.Invoke(new KeyUpEvent(keystroke));

        public void SimulateTextInput(string text) =>
            TextInput?.Invoke(new TextInputEvent(text, new Modifiers()));

        public void SimulateMouseMove(Point position) =>
            MouseMove?.Invoke(new MouseMoveEvent(position, null, new Modifiers()));

        public void SimulateScroll(Point position, Point delta) =>
            ScrollWheel?.Invoke(new ScrollWheelEvent(position, delta, new Modifiers()));

        public void SimulateResize(float width, float height)
        {
            ViewportSize = new Size(width, height);
            Resized?.Invoke(ViewportSize, ScaleFactor);
        }
    }

    private sealed class TestRenderBackend : IRenderBackend
    {
        public string Name => "Test";
        public ITextSystem TextSystem { get; } = new TestTextSystem();

        public void Resize(int width, int height, float scaleFactor)
        {
        }

        public void Render(Scene scene, Hsla clearColor)
        {
        }

        public void Present()
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class TestTextSystem : ITextSystem
    {
        public Size MeasureText(string text, float fontSize, string fontFamily, FontWeight weight, float? maxWidth = null)
        {
            var width = text.Length * fontSize * 0.5f;
            if (maxWidth is { } maximum)
            {
                width = Math.Min(width, maximum);
            }
            return new Size(width, GetLineHeight(fontSize, fontFamily, weight));
        }

        public float GetLineHeight(float fontSize, string fontFamily, FontWeight weight) => fontSize * 1.25f;
    }
}
