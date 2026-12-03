using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Localization;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Wpf.Studio;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Gives the commands of the shell to the command host of the workbench, with their default keys ([SHELL-HOTKEYS], [SHELL-SHORTCUT-INFRA]): one catalog (<see cref="ShellCommandCatalog"/>), one
/// registry of key bindings with the file of the user's overrides, conflict checks and defaults that can be restored, and a key press from anywhere in the window reaches the command of the shell
/// that the Command Center and the buttons run. A command that cannot run lets its key fall through to the control that has the focus, so F4 does nothing on the start page.
/// </summary>
public sealed class ShellCommandContributor : ICommandContributor, IKeyBindingContributor
{
	private readonly ShellViewModel _shell;
	private readonly Localizer _text;
	private readonly StudioFocus? _studioFocus;
	private readonly PageKeyFocus? _pageKeys;

	/// <summary>
	/// Creates the contributor.
	/// </summary>
	/// <param name="shell">The shell whose commands are contributed.</param>
	/// <param name="text">The texts.</param>
	/// <param name="studioFocus">Tells whether the keyboard focus is in a Scripting Studio, whose keys then take the place of the keys of the shell that it binds itself; <see langword="null"/> for none.</param>
	/// <param name="pageKeys">Tells whether the keyboard focus is in the part of a page that the key of a page command is for (the list of levels); <see langword="null"/> for none.</param>
	public ShellCommandContributor(ShellViewModel shell, Localizer text, StudioFocus? studioFocus = null, PageKeyFocus? pageKeys = null)
	{
		_shell = shell;
		_text = text;
		_studioFocus = studioFocus;
		_pageKeys = pageKeys;
	}

	/// <inheritdoc/>
	public string Contributor => "shell";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		ShellCommandCatalog catalog = _shell.Commands;

		catalog.AvailabilityChanged += (_, _) => state.RaiseCommandStateChanged();

		return [.. catalog.Commands.Select(command => CreateCommand(catalog, command))];
	}

	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		foreach (ShellCommand command in _shell.Commands.Commands)
		{
			KeyChord[] chords = [.. ShellShortcuts.GetDefaults(command.Id).Select(ParseChord)];

			yield return new WorkbenchKeyBinding(command.Id, KeyScope.Global, chords);
		}
	}

	private static KeyChord ParseChord(string text)
		=> KeyChord.TryParse(text, out KeyChord chord) ? chord : throw new System.InvalidOperationException("The default shortcut '" + text + "' is not a shortcut.");

	// A command that cannot run, or whose key the Scripting Studio has while the focus is in it, lets its key fall through to the control with the focus.
	private string? GetUnavailableReason(ShellCommand command)
	{
		if (!command.CanRun)
			return _text["TombIDE.Shell.Commands.Unavailable"];

		// The key of a page command is the page's only while the focus is in the part of the page that it is for: Delete in the search box deletes text.
		if (_pageKeys is not null && !_pageKeys.IsKeyAvailable(command.Id))
			return _text["TombIDE.Shell.Commands.OutOfFocus"];

		return _studioFocus is not null && !_studioFocus.IsKeyAvailable(command.Id) ? _text["TombIDE.Shell.Commands.InStudio"] : null;
	}

	private CommandDescriptor CreateCommand(ShellCommandCatalog catalog, ShellCommand command)
		=> CommandDescriptor.CreateWithoutResult(
				command.Id,
				CommandKind.Interactive,
				(_, _) =>
				{
					command.Command.Execute(null);

					return Task.CompletedTask;
				})
			.WithTitle(catalog.GetTitle(command))
			.WithCategory(catalog.GetCategory(command))
			.WithAvailability(() => GetUnavailableReason(command));
}
