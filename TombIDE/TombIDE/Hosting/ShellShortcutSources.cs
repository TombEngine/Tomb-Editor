using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Shortcuts;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Hosting;

/// <summary>
/// The shortcut sources of TombIDE, the same for Help > Keyboard Shortcuts and for the keyboard page of the Studio's Options window, with a project open or not: the keys of the shell
/// (<c>ShellKeyBindings.json</c>) and the keys of the Scripting Studio (<c>ScriptingStudioKeyBindings.json</c>).
/// </summary>
/// <remarks>
/// The keys of the Studio are edited through the key bindings that belong to no studio (<see cref="StudioContainers.GetKeyBindingsAsync"/>), so the table works on the start page; after a write
/// every open studio reads the file again, so a change takes effect in all of them at once.
/// </remarks>
public sealed class ShellShortcutSources : IShortcutSourceProvider
{
	private readonly Func<WorkbenchKeyBindingsFactory> _shellKeys;
	private readonly Func<ShellCommandCatalog> _commands;
	private readonly Func<ExtensionCommands> _extensions;
	private readonly Func<StudioContainers?> _studios;
	private readonly ILocalizationService _localization;

	/// <summary>
	/// Initializes a new instance of the <see cref="ShellShortcutSources"/> class.
	/// </summary>
	/// <param name="shellKeys">Gets the key bindings of the shell.</param>
	/// <param name="commands">Gets the commands of the shell.</param>
	/// <param name="extensions">Gets the commands of the extensions, whose keys are with those of the shell.</param>
	/// <param name="studios">Gets the containers of the Scripting Studio, or <see langword="null"/> when the IDE has no studio.</param>
	/// <param name="localization">The texts of the commands of the Studio and of the group of the extensions.</param>
	/// <remarks>The parts are read when the table opens: the shell, whose commands the key bindings declare, opens the table itself, so they cannot be dependencies of this object.</remarks>
	public ShellShortcutSources(Func<WorkbenchKeyBindingsFactory> shellKeys, Func<ShellCommandCatalog> commands, Func<ExtensionCommands> extensions, Func<StudioContainers?> studios, ILocalizationService localization)
	{
		_shellKeys = shellKeys;
		_commands = commands;
		_extensions = extensions;
		_studios = studios;
		_localization = localization;
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<IShortcutSource>> GetSourcesAsync(CancellationToken cancellationToken)
	{
		// Another TombIDE on this configuration folder may have written either file since this one read it: the table starts from the files as they are now.
		WorkbenchKeyBindings shell = await _shellKeys().GetAsync(cancellationToken).ConfigureAwait(true);

		_ = await shell.ReloadAsync(cancellationToken).ConfigureAwait(true);

		List<IShortcutSource> sources = [ShellShortcutSource.Create(shell, _commands(), _extensions().All, _localization["TombIDE.Shell.Extensions.Category"])];

		if (_studios() is { } studios)
		{
			WorkbenchKeyBindings studio = await studios.GetKeyBindingsAsync(cancellationToken).ConfigureAwait(true);

			_ = await studio.ReloadAsync(cancellationToken).ConfigureAwait(true);

			sources.Add(StudioShortcutCommands.CreateSource(studio, _localization, studios.ReloadKeyBindingsAsync));
		}

		return sources;
	}
}
