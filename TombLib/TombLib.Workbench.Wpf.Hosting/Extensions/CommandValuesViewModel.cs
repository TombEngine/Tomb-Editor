using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using TombLib.Extensions;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Asks for the values of a command of an extension.
/// </summary>
public sealed partial class CommandValuesViewModel : DialogViewModel
{
    /// <summary>Initializes a new instance of the <see cref="CommandValuesViewModel"/> class.</summary>
    /// <param name="command">The command.</param>
    /// <param name="shown">The values that the window begins with, by their names. One that is missing begins with its default.</param>
    /// <param name="colorPicker">Shows the color picker of the program, or <see langword="null"/> for one that keeps no colors of the user.</param>
    public CommandValuesViewModel(ExtensionCommand command, IReadOnlyDictionary<string, object> shown, IColorPickerService? colorPicker = null)
    {
        Title = command.Title;
        Form = new ExtensionOptionForm(command.Values, colorPicker);

        foreach (ExtensionOptionRow row in Rows)
        {
            if (shown.TryGetValue(row.Option.Name, out object? value))
                row.Value = value;
        }

        Form.LoadEntries();
    }

    /// <summary>Gets the values as the window shows them.</summary>
    public ExtensionOptionForm Form { get; }

    /// <summary>Gets the values, in the order of the command.</summary>
    public IReadOnlyList<ExtensionOptionRow> Rows => Form.Rows;

    [RelayCommand]
    private void Confirm()
        => RequestClose(true);

    [RelayCommand]
    private void Cancel()
        => RequestClose(false);
}
