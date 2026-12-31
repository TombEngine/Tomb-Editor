using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Asks for the values of a command in a window, which begins with what the user chose the last time since the program started.
/// </summary>
/// <param name="getDialogs">Gets what shows the window. It is asked when there is a window to show, so a program without windows can have the commands too.</param>
/// <param name="colorPicker">Shows the color picker of the program, or <see langword="null"/> for one that keeps no colors of the user.</param>
public sealed class CommandValuePrompt(Func<DialogHost> getDialogs, IColorPickerService? colorPicker = null) : ICommandValuePrompt
{
    private readonly Dictionary<string, IReadOnlyDictionary<string, object>> _last = [];

    /// <inheritdoc />
    public IReadOnlyDictionary<string, object>? Ask(ExtensionCommandEntry entry)
    {
        var viewModel = new CommandValuesViewModel(entry.Command, _last.GetValueOrDefault(entry.Id) ?? new Dictionary<string, object>(), colorPicker);

        if (!getDialogs().ShowModal(viewModel))
            return null;

        return _last[entry.Id] = viewModel.Rows.ToDictionary(static row => row.Option.Name, static row => row.Value);
    }
}
