using System;

namespace TombIDE.Core;

/// <summary>
/// A progress that calls its handler on the thread that reports. <see cref="Progress{T}"/> posts to the thread pool when there is no synchronization context, so that two reports can
/// arrive out of order; the steps of an update are forwarded through this one to keep their order, and the receiver of the update's own progress decides where its handler runs.
/// </summary>
/// <typeparam name="T">The type of the report.</typeparam>
public sealed class ImmediateProgress<T> : IProgress<T>
{
	private readonly Action<T> _handler;

	/// <summary>
	/// Creates the progress.
	/// </summary>
	/// <param name="handler">Called for each report, on the thread that reports.</param>
	public ImmediateProgress(Action<T> handler)
		=> _handler = handler;

	/// <inheritdoc/>
	public void Report(T value)
		=> _handler(value);
}
