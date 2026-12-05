using System;

namespace DarkUI.WPF.Theming.VsCode;

/// <summary>
/// Thrown when a colour default expression is not valid.
/// </summary>
public sealed class VsCodeColorParseException : FormatException
{
    /// <summary>The text that was being parsed.</summary>
    public string Text { get; }

    /// <summary>The zero-based position in <see cref="Text"/> where the problem was found.</summary>
    public int Position { get; }

    /// <summary>Creates the exception for a problem at the given position of the text.</summary>
    public VsCodeColorParseException(string text, int position, string problem)
        : base($"{problem} at position {position} of \"{text}\".")
    {
        Text = text;
        Position = position;
    }
}
