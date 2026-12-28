using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombIDE.Presentation.Shell;
using TombLib.Extensions;
using TombLib.Workbench.Threading;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Shows the messages of the extensions in the status bar, on one line and for a few seconds. The status bar has one color for all kinds.
/// </summary>
/// <param name="status">The status bar.</param>
/// <param name="dispatcher">Brings a message from another thread to the UI thread, or <see langword="null"/> to stay on the thread of the caller.</param>
public sealed class TombIdeExtensionMessages(IShellStatus status, IUiDispatcher? dispatcher = null) : IExtensionMessages
{
	/// <inheritdoc/>
	/// <remarks>Every message goes the way of a failure, because only that one goes away by itself.</remarks>
	public void Show(string text, MessageKind kind = MessageKind.Information)
	{
		string line = string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

		dispatcher.RunOnUiThread(() => status.ReportFailure(line));
	}
}
