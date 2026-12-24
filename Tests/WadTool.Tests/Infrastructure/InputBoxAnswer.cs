using TombLib.WPF.ViewModels;

namespace WadTool.Tests.Infrastructure;

/// <summary>Answers the next input box that opens on the UI thread of the tests with a text and OK.</summary>
internal sealed class InputBoxAnswer : DialogAnswer<InputBoxWindowViewModel>
{
    /// <summary>Waits for an input box and answers it.</summary>
    /// <param name="text">The text, or <see langword="null"/> to cancel the box.</param>
    public InputBoxAnswer(string? text)
        : base(box => Answer(box, text))
    { }

    private static void Answer(InputBoxWindowViewModel box, string? text)
    {
        if (text is null)
        {
            box.CancelCommand.Execute(null);
            return;
        }

        box.Value = text;
        box.ConfirmCommand.Execute(null);
    }
}
