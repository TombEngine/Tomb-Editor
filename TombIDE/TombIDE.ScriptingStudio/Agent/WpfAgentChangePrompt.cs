using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The window that shows a change of an agent (plan phase 10): a modal window over the main window of TombIDE.
/// </summary>
internal sealed class WpfAgentChangePrompt(IUiDispatcher dispatcher, ProjectScope scope, ILocalizationService localization) : IAgentChangePrompt
{
	/// <inheritdoc/>
	public async Task<bool> ShowAsync(AgentChangeModel model, CancellationToken cancellationToken)
	{
		bool applied = false;

		await dispatcher.InvokeAsync(() => applied = Show(model, cancellationToken)).ConfigureAwait(true);

		return applied;
	}

	private bool Show(AgentChangeModel model, CancellationToken cancellationToken)
	{
		var window = new AgentChangeReviewWindow(model, localization["~TombIDE.Agent.Review.Caption"]);

		if (scope.OwnerHandle != IntPtr.Zero)
			window.SetOwner(new NativeWindow(scope.OwnerHandle, NativeWindowKind.Win32));
		else
			window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

		// A cancelled request (the studio closes, the agent hangs up) closes the window, which is a rejection.
		using CancellationTokenRegistration registration = cancellationToken.Register(() => _ = dispatcher.InvokeAsync(window.Close));

		_ = window.ShowDialog();

		return window.IsApplied;
	}
}
