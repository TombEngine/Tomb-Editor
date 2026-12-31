using Nickelony.Toolkit.Localization;
using System.Linq;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Studio;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Wpf.Extensions.Panels;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Shows the panels of the extensions as panes in the script editors. Each open project has its own; what an extension or a menu shows and hides are those of the project in front.
/// </summary>
/// <param name="panels">The panels of the extensions that run.</param>
/// <param name="studios">Finds the script editors.</param>
/// <param name="shell">Knows the project in front.</param>
/// <param name="settings">Remembers which panels the program has had.</param>
/// <param name="text">The texts.</param>
internal sealed class StudioPanels(ExtensionPanels panels, OpenStudios studios, ShellViewModel shell, IExtensionWindowSettings settings, Localizer text) : IPanelSurface
{
	/// <inheritdoc/>
	public string? Unavailable
	{
		get
		{
			if (shell.ActiveSession is not { } session)
				return text["TombIDE.Shell.Extensions.PanelNeedsProject"];

			return FindInFront() is null ? text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name) : null;
		}
	}

	/// <summary>
	/// Shows the panels from now on. It is called once, before the first project is opened.
	/// </summary>
	public void Attach()
	{
		panels.Attach(this);
		studios.Follow((_, studio) => Follow(studio.Panes));

		shell.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(ShellViewModel.ActiveSession))
				Refresh();
		};
	}

	/// <inheritdoc/>
	public void Show(ExtensionPanelEntry panel)
	{
		FindInFront()?.Show(panel.Id);
		shell.ActiveSession?.ShowScriptPage();
	}

	/// <inheritdoc/>
	public void Hide(ExtensionPanelEntry panel)
		=> FindInFront()?.Hide(panel.Id);

	private void Follow(IStudioPanes panes)
	{
		foreach (ExtensionPanelEntry panel in panels.All.Where(panel => PanelMemory.Read(settings, panel) is null))
		{
			if (panel.Panel.IsShownAtFirst)
				panes.Show(panel.Id);

			PanelMemory.Write(settings, panel, isShown: true);
		}

		panes.Changed += (_, _) => Refresh();
		Refresh();
	}

	private IStudioPanes? FindInFront()
		=> shell.ActiveSession is { } session ? studios.FindStarted(new ProjectId(session.Session.Id))?.Panes : null;

	private void Refresh()
	{
		IStudioPanes? front = FindInFront();

		foreach (ExtensionPanelEntry panel in panels.All)
			panel.IsShown = front?.IsShown(panel.Id) == true;
	}
}
