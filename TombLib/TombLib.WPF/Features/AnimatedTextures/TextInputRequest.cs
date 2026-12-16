using System;

namespace TombLib.WPF.Features.AnimatedTextures;

/// <summary>
/// A text prompt raised by a view-model (which cannot show windows itself); the view answers it
/// by showing an input box and calling <see cref="Accept"/> on confirmation.
/// </summary>
public sealed class TextInputRequest
{
    public TextInputRequest(string title, string label, string value, Action<string> accept)
    {
        Title = title;
        Label = label;
        Value = value;
        Accept = accept;
    }

    public string Title { get; }
    public string Label { get; }
    public string Value { get; }

    /// <summary>Called with the edited text when the user confirms the prompt.</summary>
    public Action<string> Accept { get; }
}
