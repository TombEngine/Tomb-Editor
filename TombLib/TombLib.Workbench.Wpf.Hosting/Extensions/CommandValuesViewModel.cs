using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Asks for the values of a command of an extension.
/// </summary>
public sealed partial class CommandValuesViewModel : DialogViewModel
{
    /// <summary>Initializes a new instance of the <see cref="CommandValuesViewModel"/> class.</summary>
    /// <param name="command">The command.</param>
    /// <param name="shown">The values that the window begins with, by their names. One that is missing begins with its default.</param>
    public CommandValuesViewModel(ExtensionCommand command, IReadOnlyDictionary<string, object> shown)
    {
        Title = command.Title;
        Rows = [.. command.Values.Select(ExtensionOptionRow.Create)];

        foreach (ExtensionOptionRow row in Rows)
        {
            if (shown.TryGetValue(row.Option.Name, out object? value))
                row.Value = value;
        }
    }

    /// <summary>Gets the values, in the order of the command.</summary>
    public IReadOnlyList<ExtensionOptionRow> Rows { get; }

    [RelayCommand]
    private void Confirm()
        => RequestClose(true);

    [RelayCommand]
    private void Cancel()
        => RequestClose(false);
}
