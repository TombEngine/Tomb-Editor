using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// Back, forward and go to last edit (plan T14, T47f): the three commands over the navigation history of the workbench, in the Edit menu and, for
/// back and forward, as the first two buttons of the toolbar.
/// </summary>
/// <remarks>
/// <para>
/// Availability comes from the history: a command is unavailable (its button grey, its key falling through to the control) while the history has
/// nothing to go to, and the state is raised whenever the history reports a change. A place stays valid across tab switches, and a closed
/// file is opened again to show it; a place whose file is gone is forgotten and the step tries the next place, so a deleted file never leaves back
/// stuck. A step changes the history only when it completes.
/// </para>
/// <para>
/// A studio that a shell hosts has no Back and Forward of its own: the history of the session in the title bar holds the places of the studio (<see cref="StudioPlaces"/>), and only Go to Last
/// Edit Location stays here, over the edit places that this history keeps.
/// </para>
/// <para>
/// A project-scoped slice: a startup step that registers with <see cref="CommandHost.Register(string, IEnumerable{CommandDescriptor})"/> and disposes
/// the handle with the scope. The keys are declared up front by <see cref="NavigationKeyBindings"/>.
/// </para>
/// </remarks>
internal sealed class NavigationCommands(CommandHost host, DocumentSession documents, ILocalizationService localization, ILogger<NavigationCommands> logger, StudioShellHosting? shellHosting = null) : IStudioStartupStep, IDisposable
{
	// Back and Forward lead the main toolbar: the placement order puts them before the buttons that registered earlier, and the menus keep the order of the catalog.
	private const string Toolbar = "Main";
	// Chevrons of the icon library: white glyphs that the icon source turns dark on the light palettes, so they follow the palette.
	private const string BackIcon = "General/angle_left";
	private const string ForwardIcon = "General/angle_right";

	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.navigation", CreateCommands());
		documents.History.AvailabilityChanged += HandleAvailabilityChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		documents.History.AvailabilityChanged -= HandleAvailabilityChanged;
		_registration?.Dispose();
	}

	private void HandleAvailabilityChanged(object? sender, EventArgs e)
		=> host.RaiseCommandStateChanged();

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		NavigationHistory history = documents.History;

		if (shellHosting?.IsShellHosted != true)
		{
			yield return CommandDescriptor
				.CreateWithoutResult(StudioCommandIds.NavigationBack, CommandKind.Action, (_, cancellationToken) => GoAsync(history.BeginBack, cancellationToken))
				.WithMenuPlacement("Edit")
				.WithToolbarPlacement(Toolbar, order: -2)
				.WithIcon(BackIcon)
				.WithAvailability(() => history.CanGoBack ? null : localization["~TombIDE.Navigation.NoBack"]);

			yield return CommandDescriptor
				.CreateWithoutResult(StudioCommandIds.NavigationForward, CommandKind.Action, (_, cancellationToken) => GoAsync(history.BeginForward, cancellationToken))
				.WithMenuPlacement("Edit")
				.WithToolbarPlacement(Toolbar, order: -1)
				.WithIcon(ForwardIcon)
				.WithAvailability(() => history.CanGoForward ? null : localization["~TombIDE.Navigation.NoForward"]);
		}

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.NavigationLastEdit, CommandKind.Action, (_, cancellationToken) => GoToLastEditAsync(cancellationToken))
			.WithMenuPlacement("Edit")
			.WithAvailability(() => history.CanGoToPreviousEdit ? null : localization["~TombIDE.Navigation.NoLastEdit"]);
	}

	private Task GoToLastEditAsync(CancellationToken cancellationToken)
	{
		string text = documents.ActiveView?.Editor.Text ?? string.Empty;

		return GoAsync(here => documents.History.BeginPreviousEdit(here, new StringTextSnapshot(text)), cancellationToken);
	}

	// A place that cannot be shown belongs to a file that is gone, so the places of that file go and the step tries the next place.
	private Task GoAsync(Func<NavigationLocation, NavigationStep?> begin, CancellationToken cancellationToken)
		=> documents.History.NavigateAsync(begin, CaptureHere, ShowPlaceAsync, cancellationToken);

	private NavigationLocation CaptureHere()
		=> documents.ActiveView?.NavigationObserver?.CaptureLocation() ?? new NavigationLocation(null, 0, default, null);

	private async Task<bool> ShowPlaceAsync(NavigationLocation place, CancellationToken cancellationToken)
	{
		if (place.DocumentUri?.LocalPath is not { } path || !File.Exists(path))
		{
			logger.LogInformation("The navigation place {Place} is in a file that no longer exists; it is forgotten.", place.DocumentUri);

			return false;
		}

		EditorTab? tab = await documents.OpenAsync(path, cancellationToken: cancellationToken).ConfigureAwait(true);

		if (DocumentSession.GetView(tab) is not { } view)
			return false;

		view.UpdateLayout();
		view.ShowLocation(place);

		return true;
	}
}

/// <summary>
/// The default keys of the navigation commands (plan T14): Alt+Left and Alt+Right and the back and forward buttons of the mouse, and Ctrl+K
/// Ctrl+Q for the last edit. They are in the global tier, so they work from every pane.
/// </summary>
internal sealed class NavigationKeyBindings(StudioShellHosting? shellHosting = null) : TombLib.Workbench.Keys.IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<TombLib.Workbench.Keys.WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		// A shell has the keys of Back and Forward itself (Alt+Left, Alt+Right and the buttons of the mouse), and the studio lets them through.
		if (shellHosting?.IsShellHosted != true)
		{
			yield return TombLib.Workbench.Keys.WorkbenchKeyBinding.Create(
				StudioCommandIds.NavigationBack,
				TombLib.Workbench.Keys.KeyScope.Global,
				new KeyStroke(KeyCode.Left, KeyModifiers.Alt),
				new KeyStroke(KeyCode.MouseBack, KeyModifiers.None));

			yield return TombLib.Workbench.Keys.WorkbenchKeyBinding.Create(
				StudioCommandIds.NavigationForward,
				TombLib.Workbench.Keys.KeyScope.Global,
				new KeyStroke(KeyCode.Right, KeyModifiers.Alt),
				new KeyStroke(KeyCode.MouseForward, KeyModifiers.None));
		}

		yield return new TombLib.Workbench.Keys.WorkbenchKeyBinding(
			StudioCommandIds.NavigationLastEdit,
			TombLib.Workbench.Keys.KeyScope.Global,
			[new KeyChord(primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.Q))]);
	}
}
