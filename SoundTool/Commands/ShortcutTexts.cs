#nullable enable

using System.ComponentModel;
using TombLib.Workbench.Keys;

namespace SoundTool.Commands;

/// <summary>
/// Gives the views the shortcut that a command has now, so a menu shows the binding that works, the default or the one the user chose.
/// </summary>
/// <remarks>
/// A view binds to <c>Shortcuts[file.save]</c>. The indexer answers an empty string until <see cref="Attach"/> hands over the key bindings, and
/// the bindings notice of the key bindings (a rebinding, a reset, a change of the keyboard layout) refreshes every binding.
/// </remarks>
public sealed class ShortcutTexts : INotifyPropertyChanged
{
    private WorkbenchKeyBindings? _keys;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets the shortcut of a command as display text, such as <c>Ctrl+S</c>.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The text, or an empty string when the command has no shortcut or the key bindings are not attached yet.</returns>
    public string this[string commandId]
        => _keys?.GetDisplayText(commandId) ?? string.Empty;

    /// <summary>Starts following the key bindings.</summary>
    /// <param name="keys">The key bindings that give the shortcuts.</param>
    public void Attach(WorkbenchKeyBindings keys)
    {
        _keys = keys;
        keys.BindingsChanged += (_, _) => Refresh();

        Refresh();
    }

    private void Refresh()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
}
