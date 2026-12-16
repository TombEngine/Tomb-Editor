#nullable enable

using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using TombEditor.Commands;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Palette;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.CommandPalette;

/// <summary>
/// The box at the right end of the menu bar that opens the command palette: the command center of the workbench with the text, the command and the key of the palette of the editor.
/// </summary>
/// <remarks>
/// The box runs the command that the key and the menu item of the palette run, and shows the key that the command has now, which follows a rebinding. It never takes the keyboard focus, so the
/// focus stays where it was (the 3D view, a panel) and goes back there when the palette closes.
/// </remarks>
public sealed class CommandPaletteBar : IDisposable
{
    private readonly ShortcutTexts _shortcuts;
    private readonly ICommand _open;
    private readonly string _placeholder;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandPaletteBar"/> class.
    /// </summary>
    /// <param name="shortcuts">The shortcuts that the commands have now.</param>
    /// <param name="open">The command that opens the palette, the one that its key and its menu item run.</param>
    /// <param name="text">The language of the user.</param>
    public CommandPaletteBar(ShortcutTexts shortcuts, ICommand open, ILocalizationService text)
    {
        _shortcuts = shortcuts;
        _open = open;
        _placeholder = text["~TombEditor.CommandPalette.Search"];

        Box = new CommandCenterBox(_placeholder, Open, GetHint, GetTooltip)
        {
            Focusable = false,
            Margin = new Thickness(4, 0, 6, 0)
        };

        _shortcuts.PropertyChanged += HandleShortcutsChanged;
    }

    /// <summary>Gets the box, which the window puts in its menu row.</summary>
    public CommandCenterBox Box { get; }

    /// <inheritdoc />
    public void Dispose()
        => _shortcuts.PropertyChanged -= HandleShortcutsChanged;

    private void Open()
    {
        if (_open.CanExecute(null))
            _open.Execute(null);
    }

    private string GetHint()
        => _shortcuts[CommandPaletteCommand.Name];

    private string GetTooltip()
        => GetHint() is { Length: > 0 } hint ? $"{_placeholder} ({hint})" : _placeholder;

    private void HandleShortcutsChanged(object? sender, PropertyChangedEventArgs e)
        => Box.Refresh();
}
