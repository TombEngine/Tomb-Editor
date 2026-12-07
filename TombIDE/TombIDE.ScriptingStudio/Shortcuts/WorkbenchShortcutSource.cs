using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Shortcuts;

/// <summary>
/// A shortcut source over the key bindings of a workbench: the keys and the defaults come from the service of the bindings, which also checks and writes a change. The host says
/// what each command is called and where its keys work.
/// </summary>
public sealed class WorkbenchShortcutSource : IShortcutSource
{
	private readonly WorkbenchKeyBindings _keys;
	private readonly Dictionary<string, IReadOnlyList<KeyChord>> _defaults;
	private readonly Func<CancellationToken, Task>? _applied;

	/// <summary>
	/// Initializes a new instance of the <see cref="WorkbenchShortcutSource"/> class.
	/// </summary>
	/// <param name="keys">The key bindings.</param>
	/// <param name="commands">The commands of the key bindings, with their titles and places.</param>
	/// <param name="applied">Passes a written change on to the other users of the file, or <see langword="null"/> when the key bindings are the only one.</param>
	public WorkbenchShortcutSource(WorkbenchKeyBindings keys, IReadOnlyList<ShortcutCommand> commands, Func<CancellationToken, Task>? applied = null)
	{
		_keys = keys;
		_applied = applied;
		_defaults = keys.Descriptors.ToDictionary(static descriptor => descriptor.CommandId, static descriptor => descriptor.DefaultBindings, StringComparer.Ordinal);

		Commands = commands;
	}

	/// <inheritdoc/>
	public IReadOnlyList<ShortcutCommand> Commands { get; }

	/// <inheritdoc/>
	public IReadOnlyList<KeyChord> GetBindings(string commandId)
		=> _keys.Service.GetBindings(commandId);

	/// <inheritdoc/>
	public IReadOnlyList<KeyChord> GetDefaults(string commandId)
		=> _defaults.TryGetValue(commandId, out IReadOnlyList<KeyChord>? defaults) ? defaults : [];

	/// <inheritdoc/>
	public string GetDisplayText(KeyStroke stroke)
		=> _keys.GetDisplayText(stroke);

	/// <inheritdoc/>
	public KeyBindingValidationResult Validate(string commandId, IReadOnlyList<KeyChord> chords)
		=> _keys.Service.ValidateDetailed(commandId, chords, KeyBindingConflictPolicy.Replace);

	/// <inheritdoc/>
	public Task<KeyBindingOutcome> ApplyAsync(string commandId, IReadOnlyList<KeyChord> chords, CancellationToken cancellationToken)
		=> _keys.Service.ApplyAsync(commandId, chords, KeyBindingConflictPolicy.Replace, cancellationToken);

	/// <inheritdoc/>
	public Task<KeyBindingOutcome> ResetAsync(string commandId, CancellationToken cancellationToken)
		=> _keys.Service.ResetAsync(commandId, cancellationToken);

	/// <inheritdoc/>
	public Task NotifyAppliedAsync(CancellationToken cancellationToken)
		=> _applied?.Invoke(cancellationToken) ?? Task.CompletedTask;
}
