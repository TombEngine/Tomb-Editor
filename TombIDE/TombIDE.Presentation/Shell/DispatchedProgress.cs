using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// An <see cref="IProgress{T}"/> that hands each report to the UI thread, in the order that the reports came. A service reports from the thread that does its work; the view model that shows
/// the progress works on the UI thread.
/// </summary>
/// <typeparam name="T">The type of the report.</typeparam>
/// <param name="dispatcher">Brings the reports to the UI thread.</param>
/// <param name="handle">Handles a report on the UI thread.</param>
public sealed class DispatchedProgress<T>(IUiDispatcher dispatcher, Action<T> handle) : IProgress<T>
{
	/// <inheritdoc/>
	public void Report(T value)
		=> dispatcher.Post(() => handle(value));
}
