using System.Globalization;
using System.Text;

namespace SharpGpui;

/// <summary>
/// Describes how a key was handled by <see cref="TextEditingState"/>.
/// </summary>
public enum TextEditKeyResult
{
    NotHandled,
    Handled,
    TextChanged
}

/// <summary>
/// Backend-independent state and editing operations for a single-line text input.
/// Caret and selection offsets are UTF-16 indices, while movement and deletion use
/// grapheme-cluster boundaries so combining characters and surrogate pairs stay intact.
/// </summary>
public sealed class TextEditingState
{
    private const int MaxUndoSteps = 100;

    private readonly List<EditSnapshot> _undo = [];
    private readonly List<EditSnapshot> _redo = [];

    public TextEditingState(string? text = "")
    {
        Text = Sanitize(text);
        CaretPosition = Text.Length;
    }

    public string Text { get; private set; }
    public int CaretPosition { get; private set; }
    public int? SelectionAnchor { get; private set; }

    public bool HasSelection => SelectionAnchor is { } anchor && anchor != CaretPosition;
    public int SelectionStart => HasSelection ? Math.Min(SelectionAnchor.GetValueOrDefault(), CaretPosition) : CaretPosition;
    public int SelectionEnd => HasSelection ? Math.Max(SelectionAnchor.GetValueOrDefault(), CaretPosition) : CaretPosition;
    public string SelectedText => HasSelection ? Text[SelectionStart..SelectionEnd] : "";

    /// <summary>Replaces the value and clears editing history, for external navigation changes.</summary>
    public void Reset(string? text)
    {
        Text = Sanitize(text);
        CaretPosition = Text.Length;
        SelectionAnchor = null;
        _undo.Clear();
        _redo.Clear();
    }

    /// <summary>Replaces the value as an undoable edit and moves the caret to the end.</summary>
    public bool SetText(string? text)
    {
        var value = Sanitize(text);
        if (value == Text)
        {
            SetCaret(value.Length);
            return false;
        }

        var snapshot = Capture();
        Text = value;
        CaretPosition = value.Length;
        SelectionAnchor = null;
        Commit(snapshot);
        return true;
    }

    /// <summary>Inserts text at the caret, replacing any selected range.</summary>
    public bool InsertText(string? text)
    {
        var value = Sanitize(text);
        if (value.Length == 0)
        {
            return false;
        }

        var start = HasSelection ? SelectionStart : CaretPosition;
        var length = HasSelection ? SelectionEnd - SelectionStart : 0;
        var updated = Text.Remove(start, length).Insert(start, value);
        if (updated == Text)
        {
            CaretPosition = start + value.Length;
            SelectionAnchor = null;
            return false;
        }

        var snapshot = Capture();
        Text = updated;
        CaretPosition = start + value.Length;
        SelectionAnchor = null;
        Commit(snapshot);
        return true;
    }

    public bool DeleteBackward()
    {
        if (HasSelection)
        {
            return DeleteSelection();
        }

        if (CaretPosition == 0)
        {
            return false;
        }

        return DeleteRange(PreviousBoundary(CaretPosition), CaretPosition);
    }

    public bool DeleteForward()
    {
        if (HasSelection)
        {
            return DeleteSelection();
        }

        if (CaretPosition == Text.Length)
        {
            return false;
        }

        return DeleteRange(CaretPosition, NextBoundary(CaretPosition));
    }

    public bool DeleteWordBackward()
    {
        if (HasSelection)
        {
            return DeleteSelection();
        }

        var start = WordLeft(CaretPosition);
        return start == CaretPosition ? false : DeleteRange(start, CaretPosition);
    }

    public bool DeleteWordForward()
    {
        if (HasSelection)
        {
            return DeleteSelection();
        }

        var end = WordRight(CaretPosition);
        return end == CaretPosition ? false : DeleteRange(CaretPosition, end);
    }

    public void SetCaret(int position, bool extendSelection = false)
    {
        var target = ClampCaret(position);
        if (!extendSelection)
        {
            CaretPosition = target;
            SelectionAnchor = null;
            return;
        }

        SelectionAnchor ??= CaretPosition;
        CaretPosition = target;
        if (SelectionAnchor == CaretPosition)
        {
            SelectionAnchor = null;
        }
    }

    public void SetSelection(int anchor, int caret)
    {
        var normalizedAnchor = ClampCaret(anchor);
        var normalizedCaret = ClampCaret(caret);
        SelectionAnchor = normalizedAnchor == normalizedCaret ? null : normalizedAnchor;
        CaretPosition = normalizedCaret;
    }

    public void SelectAll()
    {
        SelectionAnchor = Text.Length == 0 ? null : 0;
        CaretPosition = Text.Length;
    }

    public void ClearSelection() => SelectionAnchor = null;

    /// <summary>
    /// Handles navigation, deletion, selection, clipboard, and undo/redo shortcuts.
    /// Character insertion is deliberately separate and arrives through <see cref="InsertText"/>.
    /// </summary>
    public TextEditKeyResult HandleKeyDown(KeyDownEvent evt, ITextClipboard? clipboard = null)
    {
        ArgumentNullException.ThrowIfNull(evt);

        var key = evt.Keystroke.Key;
        var modifiers = evt.Keystroke.Modifiers;
        var command = modifiers.Control || modifiers.Platform;

        // AltGr commonly reports Control+Alt. Let its character event through instead of
        // interpreting it as a Ctrl shortcut.
        if (command && modifiers.Alt)
        {
            return TextEditKeyResult.NotHandled;
        }

        if (command)
        {
            switch (key.ToLowerInvariant())
            {
                case "a":
                    SelectAll();
                    return TextEditKeyResult.Handled;
                case "c":
                    if (clipboard is not null && HasSelection)
                    {
                        clipboard.ClipboardText = SelectedText;
                    }
                    return TextEditKeyResult.Handled;
                case "x":
                    if (HasSelection)
                    {
                        if (clipboard is not null)
                        {
                            clipboard.ClipboardText = SelectedText;
                        }
                        return DeleteSelection() ? TextEditKeyResult.TextChanged : TextEditKeyResult.Handled;
                    }
                    return TextEditKeyResult.Handled;
                case "v":
                    if (clipboard is not null && InsertText(clipboard.ClipboardText))
                    {
                        return TextEditKeyResult.TextChanged;
                    }
                    return TextEditKeyResult.Handled;
                case "z":
                    return modifiers.Shift
                        ? Redo() ? TextEditKeyResult.TextChanged : TextEditKeyResult.Handled
                        : Undo() ? TextEditKeyResult.TextChanged : TextEditKeyResult.Handled;
                case "y":
                    return Redo() ? TextEditKeyResult.TextChanged : TextEditKeyResult.Handled;
                case "left":
                    SetCaret(WordLeft(CaretPosition), modifiers.Shift);
                    return TextEditKeyResult.Handled;
                case "right":
                    SetCaret(WordRight(CaretPosition), modifiers.Shift);
                    return TextEditKeyResult.Handled;
                case "home":
                    SetCaret(0, modifiers.Shift);
                    return TextEditKeyResult.Handled;
                case "end":
                    SetCaret(Text.Length, modifiers.Shift);
                    return TextEditKeyResult.Handled;
                case "backspace":
                    return DeleteWordBackward() ? TextEditKeyResult.TextChanged : TextEditKeyResult.Handled;
                case "delete":
                    return DeleteWordForward() ? TextEditKeyResult.TextChanged : TextEditKeyResult.Handled;
                default:
                    return TextEditKeyResult.NotHandled;
            }
        }

        // Other modified key-down events are reserved for the host/application. In particular,
        // do not turn AltGr or a platform shortcut into a navigation command.
        if (modifiers.Control || modifiers.Platform || modifiers.Alt)
        {
            return TextEditKeyResult.NotHandled;
        }

        switch (key)
        {
            case "Left":
                var leftTarget = HasSelection && !modifiers.Shift
                    ? SelectionStart
                    : PreviousBoundary(CaretPosition);
                SetCaret(leftTarget, modifiers.Shift);
                return TextEditKeyResult.Handled;
            case "Right":
                var rightTarget = HasSelection && !modifiers.Shift
                    ? SelectionEnd
                    : NextBoundary(CaretPosition);
                SetCaret(rightTarget, modifiers.Shift);
                return TextEditKeyResult.Handled;
            case "Home":
                SetCaret(0, modifiers.Shift);
                return TextEditKeyResult.Handled;
            case "End":
                SetCaret(Text.Length, modifiers.Shift);
                return TextEditKeyResult.Handled;
            case "Backspace":
                return DeleteBackward() ? TextEditKeyResult.TextChanged : TextEditKeyResult.Handled;
            case "Delete":
                return DeleteForward() ? TextEditKeyResult.TextChanged : TextEditKeyResult.Handled;
            default:
                return TextEditKeyResult.NotHandled;
        }
    }

    public bool Undo()
    {
        if (_undo.Count == 0)
        {
            return false;
        }

        var current = Capture();
        var snapshot = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(current);
        Restore(snapshot);
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0)
        {
            return false;
        }

        var current = Capture();
        var snapshot = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(current);
        Restore(snapshot);
        return true;
    }

    private bool DeleteSelection() => DeleteRange(SelectionStart, SelectionEnd);

    private bool DeleteRange(int start, int end)
    {
        if (start >= end)
        {
            SelectionAnchor = null;
            return false;
        }

        var snapshot = Capture();
        Text = Text.Remove(start, end - start);
        CaretPosition = start;
        SelectionAnchor = null;
        Commit(snapshot);
        return true;
    }

    private void Commit(EditSnapshot snapshot)
    {
        _undo.Add(snapshot);
        if (_undo.Count > MaxUndoSteps)
        {
            _undo.RemoveAt(0);
        }
        _redo.Clear();
    }

    private EditSnapshot Capture() => new(Text, CaretPosition, SelectionAnchor);

    private void Restore(EditSnapshot snapshot)
    {
        Text = snapshot.Text;
        CaretPosition = ClampCaret(snapshot.CaretPosition);
        SelectionAnchor = snapshot.SelectionAnchor is { } anchor ? ClampCaret(anchor) : null;
        if (SelectionAnchor == CaretPosition)
        {
            SelectionAnchor = null;
        }
    }

    private int PreviousBoundary(int position)
    {
        var boundaries = GetBoundaries();
        for (var i = boundaries.Length - 1; i >= 0; i--)
        {
            if (boundaries[i] < position)
            {
                return boundaries[i];
            }
        }
        return 0;
    }

    private int NextBoundary(int position)
    {
        foreach (var boundary in GetBoundaries())
        {
            if (boundary > position)
            {
                return boundary;
            }
        }
        return Text.Length;
    }

    private int WordLeft(int position)
    {
        position = ClampCaret(position);
        while (position > 0)
        {
            var previous = PreviousBoundary(position);
            if (!char.IsWhiteSpace(Text[previous]))
            {
                break;
            }
            position = previous;
        }

        while (position > 0)
        {
            var previous = PreviousBoundary(position);
            if (char.IsWhiteSpace(Text[previous]))
            {
                break;
            }
            position = previous;
        }
        return position;
    }

    private int WordRight(int position)
    {
        position = ClampCaret(position);
        while (position < Text.Length && !char.IsWhiteSpace(Text[position]))
        {
            position = NextBoundary(position);
        }

        while (position < Text.Length && char.IsWhiteSpace(Text[position]))
        {
            position = NextBoundary(position);
        }
        return position;
    }

    private int ClampCaret(int position)
    {
        if (position <= 0)
        {
            return 0;
        }
        if (position >= Text.Length)
        {
            return Text.Length;
        }

        var boundaries = GetBoundaries();
        var nearest = boundaries[0];
        var distance = Math.Abs(position - nearest);
        foreach (var boundary in boundaries)
        {
            var candidateDistance = Math.Abs(position - boundary);
            if (candidateDistance < distance)
            {
                nearest = boundary;
                distance = candidateDistance;
            }
        }
        return nearest;
    }

    private int[] GetBoundaries()
    {
        var starts = StringInfo.ParseCombiningCharacters(Text);
        var boundaries = new int[starts.Length + 1];
        Array.Copy(starts, boundaries, starts.Length);
        boundaries[^1] = Text.Length;
        return boundaries;
    }

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        // A single-line input cannot contain line breaks or other control characters.
        // Keep all printable Unicode, including surrogate pairs, unchanged.
        var result = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (!char.IsControl(character))
            {
                result.Append(character);
            }
        }
        return result.ToString();
    }

    private sealed record EditSnapshot(string Text, int CaretPosition, int? SelectionAnchor);
}
