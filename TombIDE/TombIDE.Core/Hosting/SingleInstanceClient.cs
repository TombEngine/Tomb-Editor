using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Hosting;

/// <summary>
/// The second start of the IDE (plan step 4.1, single instance): it hands its command line to the IDE that is running on the same configuration folder and waits for the answer,
/// and then the process exits without a window.
/// </summary>
public static class SingleInstanceClient
{
	/// <summary>
	/// Hands a command to the running IDE.
	/// </summary>
	/// <param name="name">The name that the running IDE owns (<see cref="SingleInstanceGuard.NameFor"/>).</param>
	/// <param name="command">The command line of this process.</param>
	/// <param name="timeout">How long to wait for the connection and for the answer. The running IDE may still be starting, so the first connect is retried inside this time.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns><see langword="true"/> when the running IDE took the command; <see langword="false"/> when none answered in time.</returns>
	public static async Task<bool> ForwardAsync(string name, ForwardedCommand command, TimeSpan timeout, CancellationToken cancellationToken = default)
	{
		using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		limit.CancelAfter(timeout);

		try
		{
			await using var pipe = new NamedPipeClientStream(".", SingleInstanceGuard.PipeNameOf(name), PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

			await pipe.ConnectAsync(limit.Token).ConfigureAwait(false);

			byte[] message = Encoding.UTF8.GetBytes(command.Serialize() + "\n");

			await pipe.WriteAsync(message, limit.Token).ConfigureAwait(false);
			await pipe.FlushAsync(limit.Token).ConfigureAwait(false);

			using var reader = new StreamReader(pipe, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false, bufferSize: 64, leaveOpen: true);
			string? answer = await reader.ReadLineAsync(limit.Token).ConfigureAwait(false);

			return string.Equals(answer, SingleInstanceGuard.Accepted, StringComparison.Ordinal);
		}
		catch (Exception exception) when (exception is OperationCanceledException or IOException or TimeoutException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}
