using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Windowing;
using Nickelony.Toolkit.Windowing.Wpf;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Features.ChangeReview;

/// <summary>
/// The window that shows a proposed change: a modal window over the main window of TombIDE.
/// </summary>
internal sealed class WpfChangeReviewPrompt(IUiDispatcher dispatcher, ProjectScope scope) : IChangeReviewPrompt
{
	/// <inheritdoc/>
	public bool IsBlocked => ComponentDispatcher.IsThreadModal;

	/// <inheritdoc/>
	public async Task<bool> ShowAsync(ChangeReviewModel model, CancellationToken cancellationToken)
	{
		bool applied = false;

		await dispatcher.InvokeAsync(() => applied = Show(model, cancellationToken)).ConfigureAwait(true);

		return applied;
	}

	private bool Show(ChangeReviewModel model, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		var window = new ChangeReviewWindow(model);

		if (scope.OwnerHandle != IntPtr.Zero)
			window.SetOwner(new NativeWindow(scope.OwnerHandle, NativeWindowKind.Win32));
		else
			window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

		// A cancelled request (the studio closes, or who proposed the change gave up) closes the window, which is a rejection. The close is posted: a window that
		// closed before it was shown cannot be shown.
		using CancellationTokenRegistration registration = cancellationToken.Register(() => dispatcher.Post(window.Close));

		_ = window.ShowDialog();

		return window.IsApplied;
	}
}
