using System;
using System.Collections.Generic;
using Nickelony.Toolkit.KeyBindings;

namespace TombLib.Workbench.Keys;

/// <summary>
/// Declares the key bindings of one command: its default chords and the tier it is live in.
/// </summary>
/// <remarks>
/// The key binding catalog is fixed when the service is created, so a slice declares the bindings of every command it can
/// contribute, including the commands of a module that is not active yet. A command with no default chord is declared too, so a
/// user can bind it.
/// </remarks>
/// <param name="CommandId">The id of the command in the catalog of the <see cref="Commands.CommandHost"/>.</param>
/// <param name="Scope">The tier the bindings are live in.</param>
/// <param name="DefaultBindings">
/// The default chords. A stroke by position (<see cref="KeyStrokeKind.Position"/>) names the place of a key and stays under the
/// same fingers on every keyboard layout.
/// </param>
public sealed record WorkbenchKeyBinding(string CommandId, KeyScope Scope, IReadOnlyList<KeyChord> DefaultBindings)
{
    /// <summary>Gets who may change the bindings of the command. The default lets the user remap them.</summary>
    public KeyBindingRemappingPolicy RemappingPolicy { get; init; } = KeyBindingRemappingPolicy.Remappable;

    /// <summary>
    /// Gets the rule that tells whether the keys of the command work now, or <see langword="null"/> when they work whenever the command can run. It is asked at each key; a key that does not work
    /// goes on to the control with the focus. Menus, buttons and other callers run the command whatever the rule says.
    /// </summary>
    public Func<bool>? AreKeysAvailable { get; init; }

    /// <summary>
    /// Creates a declaration with the default chords given as strokes, for the usual one-stroke shortcuts.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="scope">The tier the bindings are live in.</param>
    /// <param name="strokes">The default strokes, each its own binding.</param>
    /// <returns>The declaration.</returns>
    public static WorkbenchKeyBinding Create(string commandId, KeyScope scope, params KeyStroke[] strokes)
        => new(commandId, scope, [.. Array.ConvertAll(strokes, static stroke => new KeyChord(stroke))]);

    /// <summary>Gets the ids the command had before, so the overrides a user saved under one of them still bind it.</summary>
    public IReadOnlyList<string> FormerCommandIds { get; init; } = [];

    internal KeyBindingDescriptor ToDescriptor()
        => new(CommandId, RemappingPolicy, [.. DefaultBindings]) { FormerCommandIds = FormerCommandIds };
}
