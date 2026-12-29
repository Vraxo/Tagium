using System.Globalization;
using SharpGpui;
using static SharpGpui.Elements;

namespace Tagium.SharpGpui;

/// <summary>
/// Shared single-line input painting. Keeping the caret and selection in the element tree
/// avoids the old appended-pipe rendering, which could not represent a real editing position.
/// </summary>
internal static class TextInputRenderer
{
    public static Div Render(
        TextEditingState state,
        bool focused,
        string placeholder,
        Hsla textColor,
        Hsla mutedColor,
        Hsla selectionColor,
        Hsla caretColor,
        float fontSize)
    {
        var container = Div()
            .FlexRow()
            .ItemsCenter()
            .WFull()
            .OverflowHidden()
            .TextSize(fontSize)
            .TextColor(textColor);

        if (state.Text.Length == 0)
        {
            if (focused)
            {
                container.Child(Caret(caretColor, fontSize));
            }
            container.Child(Div().TextColor(mutedColor).Child(placeholder));
            return container;
        }

        if (state.HasSelection)
        {
            AddText(container, state.Text[..state.SelectionStart], textColor);
            container.Child(Div()
                .Bg(selectionColor)
                .TextColor(textColor)
                .Child(state.SelectedText));
            AddText(container, state.Text[state.SelectionEnd..], textColor);
            return container;
        }

        AddText(container, state.Text[..state.CaretPosition], textColor);
        if (focused)
        {
            container.Child(Caret(caretColor, fontSize));
        }
        AddText(container, state.Text[state.CaretPosition..], textColor);
        return container;
    }

    /// <summary>Finds the nearest grapheme boundary to a pointer x-coordinate.</summary>
    public static int CaretPositionAt(Window window, TextEditingState state, float x, float fontSize)
    {
        if (state.Text.Length == 0)
        {
            return 0;
        }

        var starts = StringInfo.ParseCombiningCharacters(state.Text);
        var boundaries = new int[starts.Length + 1];
        Array.Copy(starts, boundaries, starts.Length);
        boundaries[^1] = state.Text.Length;

        var nearest = 0;
        var nearestDistance = float.MaxValue;
        foreach (var boundary in boundaries)
        {
            var width = window.TextSystem.MeasureText(
                state.Text[..boundary],
                fontSize,
                window.DefaultFontFamily,
                FontWeight.Normal).Width;
            var distance = MathF.Abs(x - width);
            if (distance < nearestDistance)
            {
                nearest = boundary;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    private static void AddText(Div container, string text, Hsla color)
    {
        if (text.Length > 0)
        {
            container.Child(Div().TextColor(color).Child(text));
        }
    }

    private static Div Caret(Hsla color, float fontSize) => Div()
        .W(1)
        .H(MathF.Max(12, fontSize + 2))
        .FlexShrink()
        .Bg(color);
}
