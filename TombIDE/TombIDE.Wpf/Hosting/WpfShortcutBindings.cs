using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Localization;
using System;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The registry of the keyboard shortcuts of the shell (<see cref="IShortcutBindings"/>) over the key bindings of the workbench: the shortcut text of a command follows the user's file and the
/// keyboard layout, a change is checked against every other command and kept in <c>ShellKeyBindings.json</c> of the configuration folder, and a reset goes back to the defaults of
/// <see cref="ShellShortcuts"/>. Before the key bindings are loaded (the first moments of the start), the defaults are what it reports.
/// </summary>
public sealed class WpfShortcutBindings : IShortcutBindings
{
	private readonly Localizer _text;

	private WorkbenchKeyBindings? _keys;

	/// <summary>
	/// Creates the registry.
	/// </summary>
	/// <param name="text">The texts, for the problems that it reports.</param>
	public WpfShortcutBindings(Localizer text)
		=> _text = text;

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <summary>
	/// Connects the registry to the key bindings once they are loaded.
	/// </summary>
	/// <param name="keys">The key bindings.</param>
	public void Attach(WorkbenchKeyBindings keys)
	{
		_keys = keys;

		keys.BindingsChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);

		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <inheritdoc/>
	public string Get(string commandId)
		=> _keys?.GetDisplayText(commandId) ?? ShellShortcuts.GetDefaultText(commandId);

	/// <inheritdoc/>
	public string GetDefault(string commandId)
		=> ShellShortcuts.GetDefaultText(commandId);

	/// <inheritdoc/>
	public bool IsCustomized(string commandId)
	{
		if (_keys is null)
			return false;

		string[] current = [.. _keys.Service.GetBindings(commandId).Select(static chord => chord.ToString())];
		string[] defaults = [.. ShellShortcuts.GetDefaults(commandId).Select(static text => KeyChord.TryParse(text, out KeyChord chord) ? chord.ToString() : text)];

		return !current.SequenceEqual(defaults, StringComparer.Ordinal);
	}

	/// <inheritdoc/>
	public async Task<ShortcutChangeResult> ChangeAsync(string commandId, string text)
	{
		if (_keys is not { } keys)
			return new ShortcutChangeResult(false, _text["TombIDE.Shell.Shortcuts.NotReady"]);

		KeyChord[] chords = [];

		if (text.Trim().Length > 0)
		{
			if (!keys.Parser.TryParseChord(text, out KeyChord chord))
				return new ShortcutChangeResult(false, _text["TombIDE.Shell.Shortcuts.NotAShortcut"]);

			chords = [chord];
		}

		KeyBindingValidationResult validation = keys.Service.ValidateDetailed(commandId, chords);

		if (validation.Outcome != KeyBindingOutcome.Succeeded)
		{
			return validation.ConflictingCommandId is { } other
				? new ShortcutChangeResult(false, null, other)
				: new ShortcutChangeResult(false, _text["TombIDE.Shell.Shortcuts.NotAShortcut"]);
		}

		KeyBindingOutcome outcome = await keys.Service.ApplyAsync(commandId, chords);

		return outcome == KeyBindingOutcome.Succeeded ? ShortcutChangeResult.Applied : new ShortcutChangeResult(false, _text["TombIDE.Shell.Shortcuts.NotSaved"]);
	}

	/// <inheritdoc/>
	public async Task ResetAsync(string commandId)
	{
		if (_keys is { } keys)
			_ = await keys.Service.ResetAsync(commandId);
	}

	/// <inheritdoc/>
	public async Task ResetAllAsync()
	{
		if (_keys is { } keys)
			_ = await keys.Service.ResetAllAsync();
	}
}
