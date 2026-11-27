using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Presentation.Localization;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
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
	private readonly ILocalizer _text;

	/// <summary>
	/// Creates the contributor.
	/// </summary>
	/// <param name="shell">The shell whose commands are contributed.</param>
	/// <param name="text">The texts.</param>
	public ShellCommandContributor(ShellViewModel shell, ILocalizer text)
	{
		_shell = shell;
		_text = text;
	}

	/// <inheritdoc/>
	public string Contributor => "shell";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		ShellCommandCatalog catalog = _shell.Commands;

		catalog.AvailabilityChanged += (_, _) => state.RaiseStateChanged();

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
			.WithAvailability(() => command.CanRun ? null : _text["Shell.Commands.Unavailable"]);
}
