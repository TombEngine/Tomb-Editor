#nullable enable

using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;

namespace TombLib.WPF;

/// <summary>
/// WPF replacement for the shared <c>FormInputBox</c>: shows a modal text prompt and returns
/// the entered string, or <see langword="null"/> if the user cancelled.
/// </summary>
public static class InputBox
{
    /// <param name="owner">A WPF <see cref="Window"/>, a native <see cref="IWindowOwner"/>, or null.</param>
    /// <param name="allowEmpty">Whether an empty answer can be confirmed. Otherwise the OK button waits for some text.</param>
    public static string? Show(object? owner, string title, string message, string startValue = "", bool allowEmpty = false)
    {
        var viewModel = new InputBoxWindowViewModel(title, message, startValue, allowEmpty: allowEmpty);

        DialogHost.Show(viewModel, owner);

        return viewModel.DialogResult == true ? viewModel.Value : null;
    }
}
