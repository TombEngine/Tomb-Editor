#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Keys;

namespace TombEditor.Commands;

/// <summary>
/// Reads the keys of the commands <c>HighlightSplit1</c> to <c>HighlightSplit9</c> from the key bindings, for the 3D view that ends the highlight when one of them is released.
/// </summary>
/// <remarks>
/// <para>
/// The key router handles presses. The viewport ends a held highlight when focus moves
/// or when the primary key of a single-stroke binding is released. The modifiers may
/// already have been released, so only the key code is compared.
/// </para>
/// </remarks>
public sealed class SplitHighlightKeys
{
    private const string CommandPrefix = "HighlightSplit";

    private IReadOnlyList<Keys> _current = [];
    private WorkbenchKeyBindings? _attached;

    /// <summary>Gets the keys that end a highlight when they are released, as of the last change of the key bindings.</summary>
    public IReadOnlyList<Keys> Current => _current;

    /// <summary>
    /// Reads the keys now, and again whenever the key bindings change.
    /// </summary>
    /// <param name="keys">The key bindings.</param>
    public void Attach(WorkbenchKeyBindings keys)
    {
        // Attaching again follows the new key bindings only.
        if (_attached is not null)
            _attached.BindingsChanged -= HandleBindingsChanged;

        _attached = keys;
        _current = Read(keys);
        keys.BindingsChanged += HandleBindingsChanged;
    }

    private void HandleBindingsChanged(object? sender, BindingsChangedEventArgs e)
    {
        if (_attached is { } keys)
            _current = Read(keys);
    }

    /// <summary>
    /// Reads the keys of the split highlight commands.
    /// </summary>
    /// <param name="keys">The key bindings.</param>
    /// <returns>The keys, with their modifiers.</returns>
    internal static IReadOnlyList<Keys> Read(WorkbenchKeyBindings keys)
    {
        List<Keys> result = [];

        foreach (CommandObj command in CommandHandler.Commands.Where(static command => command.Name.StartsWith(CommandPrefix, StringComparison.Ordinal)))
        {
            foreach (KeyChord chord in keys.Service.GetBindings(command.Name))
            {
                if (chord.StrokeCount == 1 && EditorKeyMap.TryGetEditorKey(chord.Strokes[0], out Keys key))
                    result.Add(key);
            }
        }

        return result;
    }
}
