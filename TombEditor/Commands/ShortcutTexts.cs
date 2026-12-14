#nullable enable

using Nickelony.Toolkit.KeyBindings;
using System.ComponentModel;
using TombLib.Workbench.Keys;

namespace TombEditor.Commands;

/// <summary>
/// Gives the menus, the toolbar and the tool tips the shortcut that a command has now, the default or the one that the user chose.
/// </summary>
/// <remarks>
/// <para>
/// It is the one source of the shortcut text of the editor, in place of <c>KeyBindingsWrapper</c> (the tool tips), <c>EditorMenu.RefreshHotkeyText</c> (the menu items) and the toolbar. A view
/// binds to <c>Shortcuts[CommandName]</c>. The indexer answers an empty string until <see cref="Attach"/> hands over the key bindings, and a rebinding, a reset or a change of the keyboard
/// layout refreshes every binding.
/// </para>
/// <para>
/// The text is the one of the key bindings (<see cref="WorkbenchKeyBindings.GetDisplayText(string)"/>): several keys of a command are separated by a slash.
/// </para>
/// <para>
/// <b>Temporary copy.</b> Replaced by the type in <c>TombLib.Workbench.Wpf.Hosting</c> after the WadTool merge (DECISIONS G.19); it has the same public shape (the indexer and <see cref="Attach"/>).
/// </para>
/// </remarks>
public sealed class ShortcutTexts : INotifyPropertyChanged
{
    private WorkbenchKeyBindings? _keys;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets the shortcut of a command as display text, such as <c>Ctrl+S</c>.</summary>
    /// <param name="commandName">The name of the command.</param>
    /// <returns>The text, or an empty string when the command has no shortcut or the key bindings are not attached yet.</returns>
    public string this[string commandName]
        => _keys?.GetDisplayText(commandName) ?? string.Empty;

    /// <summary>Starts following the key bindings.</summary>
    /// <param name="keys">The key bindings that give the shortcuts.</param>
    public void Attach(WorkbenchKeyBindings keys)
    {
        if (_keys is not null)
            _keys.BindingsChanged -= HandleBindingsChanged;

        _keys = keys;
        keys.BindingsChanged += HandleBindingsChanged;

        Refresh();
    }

    private void HandleBindingsChanged(object? sender, BindingsChangedEventArgs e)
        => Refresh();

    private void Refresh()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
}
