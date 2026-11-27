using System;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// A progress that calls its handler on the thread that reports. <see cref="Progress{T}"/> posts to the thread pool when there is no synchronization context, so that two reports can
/// arrive out of order; the steps of an update are forwarded through this one to keep their order, and the receiver of the update's own progress decides where its handler runs.
/// </summary>
/// <typeparam name="T">The type of the report.</typeparam>
internal sealed class ImmediateProgress<T> : IProgress<T>
{
	private readonly Action<T> _handler;

	public ImmediateProgress(Action<T> handler)
		=> _handler = handler;

	public void Report(T value)
		=> _handler(value);
}
