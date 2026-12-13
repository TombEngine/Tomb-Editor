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
/// The highlight of a split is a mode that the key holds: the command sets <c>HighlightedSplit</c> when the key goes down, and the 3D view clears it when the key comes up. The router sees key
/// presses only, so the release is read by the view, which has to know the keys. The old code read them from <c>UI_Hotkeys</c>; this class reads them from the key bindings, and the view
/// reads them again when the bindings change.
/// </para>
/// <para>
/// The 3D view reads <see cref="Current"/> when a key is released, so the keys follow a rebinding without the view subscribing to anything. A key of a chord of several strokes ends no
/// highlight (the command runs on the last stroke, which the old table could not express). The key is the legacy key code with the modifiers of the stroke, as the old table held it, so the
/// test of the view (<c>HasFlag(e.KeyCode)</c>) is unchanged.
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
