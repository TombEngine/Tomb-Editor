using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// Hands the palette commands of the studio to the quick pick of its host: when the host gave the studio a link (<see cref="IScriptingStudioHost.AttachShell"/>), a palette command (go to file,
/// show all commands, go to line, symbols in the editor or in the project) opens that quick pick in the mode of the command, and the studio's own popup is not used. A studio without a link
/// keeps its own palette. This is a project-scoped startup step.
/// </summary>
internal sealed class ShellPaletteLink(PaletteHost palette, ProjectScope scope) : IStudioStartupStep, IDisposable
{
	private Action<string>? _opener;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Services;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		if (scope.ShellLink is { } link)
		{
			_opener = link.OpenQuickPick;
			palette.ExternalOpener = _opener;
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_opener is not null && palette.ExternalOpener == _opener)
			palette.ExternalOpener = null;

		_opener = null;
	}
}
