using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The Options menu: Text Editor Settings (WinForms, parity inventory 1a).
/// </summary>
/// <remarks>
/// <para>
/// The command exists, in its menu, so the menu of the studio is complete and the palette lists it. The Options window itself is built over the settings
/// registry in phase 8 (plan T43), so until then the command is unavailable and says why. It takes no key: the settings window of a studio is opened from the
/// menu or the palette.
/// </para>
/// <para>
/// A project-scoped slice: a startup step that registers its command and disposes the handle with the scope. The Options menu comes after Document and
/// before View, because the menu order is the order of the first registration.
/// </para>
/// </remarks>
internal sealed class OptionsCommands(CommandHost host, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.options", CreateCommands());

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.OptionsOpen, CommandKind.Interactive, (_, _) => Task.CompletedTask)
			.WithMenuPlacement("Options")
			.WithAvailability(() => localization["~TombIDE.Settings.NotAvailableYet"]);
	}
}
