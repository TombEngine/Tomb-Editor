namespace TombIDE.Core.Tests.Support;

/// <summary>
/// A progress that calls its handler on the thread that reports, so that a test sees every report before the work ends (<see cref="Progress{T}"/> posts to the context).
/// </summary>
/// <typeparam name="T">The type of the report.</typeparam>
internal sealed class SynchronousProgress<T> : IProgress<T>
{
	private readonly Action<T> _handler;

	public SynchronousProgress(Action<T> handler)
		=> _handler = handler;

	public void Report(T value)
		=> _handler(value);
}
