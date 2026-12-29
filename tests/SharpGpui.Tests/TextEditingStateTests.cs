using AwesomeAssertions;
using SharpGpui;
using SharpGpui.SkiaSharp;
using static SharpGpui.Elements;

namespace SharpGpui.Tests;

public sealed class TextEditingStateTests
{
    [Fact]
    public void InsertText_ReplacesSelectionWithoutSplittingSurrogatePairs()
    {
        var editor = new TextEditingState("a😀b");
        editor.SetSelection(1, 3);

        editor.InsertText("é").Should().BeTrue();

        editor.Text.Should().Be("aéb");
        editor.CaretPosition.Should().Be(2);
        editor.HasSelection.Should().BeFalse();
    }

    [Fact]
    public void DeleteBackward_RemovesWholeCombiningGrapheme()
    {
        var editor = new TextEditingState("e\u0301x");
        editor.SetCaret(2);

        editor.DeleteBackward().Should().BeTrue();

        editor.Text.Should().Be("x");
        editor.CaretPosition.Should().Be(0);
    }

    [Fact]
    public void ArrowKeys_MoveCollapseAndExtendSelection()
    {
        var editor = new TextEditingState("one two");
        editor.SetCaret(0);

        Key(editor, "End").Should().Be(TextEditKeyResult.Handled);
        editor.CaretPosition.Should().Be(editor.Text.Length);

        Key(editor, "Left", shift: true);
        editor.HasSelection.Should().BeTrue();
        editor.SelectedText.Should().Be("o");

        Key(editor, "Left");
        editor.HasSelection.Should().BeFalse();
        editor.CaretPosition.Should().Be(editor.Text.Length - 1);

        Key(editor, "Home");
        editor.CaretPosition.Should().Be(0);
        Key(editor, "Delete").Should().Be(TextEditKeyResult.TextChanged);
        editor.Text.Should().Be("ne two");
    }

    [Fact]
    public void Clipboard_SupportsCopyCutAndPaste()
    {
        var editor = new TextEditingState("hello");
        var clipboard = new MemoryClipboard();
        editor.SelectAll();

        Key(editor, "C", control: true, clipboard: clipboard).Should().Be(TextEditKeyResult.Handled);
        clipboard.ClipboardText.Should().Be("hello");
        editor.Text.Should().Be("hello");

        Key(editor, "X", control: true, clipboard: clipboard).Should().Be(TextEditKeyResult.TextChanged);
        editor.Text.Should().BeEmpty();

        clipboard.ClipboardText = "world";
        Key(editor, "V", control: true, clipboard: clipboard).Should().Be(TextEditKeyResult.TextChanged);
        editor.Text.Should().Be("world");
    }

    [Fact]
    public void UndoAndRedo_RestoreTextCaretAndSelection()
    {
        var editor = new TextEditingState("ab");
        editor.SetCaret(1);
        editor.InsertText("X").Should().BeTrue();
        editor.Text.Should().Be("aXb");

        editor.Undo().Should().BeTrue();
        editor.Text.Should().Be("ab");
        editor.CaretPosition.Should().Be(1);

        editor.Redo().Should().BeTrue();
        editor.Text.Should().Be("aXb");
        editor.CaretPosition.Should().Be(2);
    }

    [Fact]
    public void CommandArrowKeys_MoveByWord()
    {
        var editor = new TextEditingState("one two");
        editor.SetCaret(0);

        Key(editor, "Right", control: true);
        editor.CaretPosition.Should().Be(4);
        Key(editor, "Left", control: true);
        editor.CaretPosition.Should().Be(0);
    }

    [Fact]
    public void SingleLineInput_DiscardsControlCharacters()
    {
        var editor = new TextEditingState();

        editor.InsertText("a\r\nb\0").Should().BeTrue();

        editor.Text.Should().Be("ab");
    }

    [Fact]
    public void HeadlessWindow_SimulatesTextAndKeyUp()
    {
        using var window = new HeadlessSkiaWindow(new WindowOptions(Width: 64, Height: 64));
        TextInputEvent? input = null;
        KeyUpEvent? keyUp = null;
        window.TextInput += evt => input = evt;
        window.KeyUp += evt => keyUp = evt;

        window.SimulateTextInput("é");
        window.SimulateKeyUp(new Keystroke("A", new Modifiers()));

        input.Should().NotBeNull();
        input!.Text.Should().Be("é");
        keyUp.Should().NotBeNull();
        keyUp!.Keystroke.Key.Should().Be("A");
    }

    [Fact]
    public void GpuiApp_DispatchesHeadlessTextAndFocusEvents()
    {
        using var platform = new HeadlessSkiaPlatform();
        using var app = new GpuiApp(platform);
        TextInputEvent? input = null;
        FocusHandle? focused = null;
        app.OnTextInput((_, evt) => input = evt);
        app.OnFocusChanged((_, handle) => focused = handle);

        app.Run(_ =>
        {
            var window = app.OpenWindow(
                new WindowOptions(Width: 64, Height: 64),
                _ => new TestRoot());
            var handle = window.NewFocusHandle();
            window.Focus(handle);
            ((HeadlessSkiaWindow)window.PlatformWindow).SimulateTextInput("abc");
        });

        input.Should().NotBeNull();
        input!.Text.Should().Be("abc");
        focused.Should().NotBeNull();
    }

    private static TextEditKeyResult Key(
        TextEditingState editor,
        string key,
        bool control = false,
        bool shift = false,
        ITextClipboard? clipboard = null) =>
        editor.HandleKeyDown(
            new KeyDownEvent(new Keystroke(key, new Modifiers(Control: control, Shift: shift)), false),
            clipboard);

    private sealed class TestRoot : IRender
    {
        public IElement Render(Window window) => Div().Child("test");
    }

    private sealed class MemoryClipboard : ITextClipboard
    {
        public string? ClipboardText { get; set; }
    }
}
