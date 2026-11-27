using NLog;
using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Hosting;

/// <summary>
/// The first IDE of a user that runs on a configuration folder (plan step 4.1, single instance): it owns a name, and listens on a pipe of that name for the command lines of the
/// IDEs that are started later, which hand them over (<see cref="SingleInstanceClient"/>) and exit.
/// </summary>
/// <remarks>
/// <para>
/// The name stands for the configuration folder (<see cref="NameFor"/>), not for the program: an IDE that was started with another folder (a test, or a second set of projects)
/// is another instance and runs beside this one. The owner is a named semaphore that the first process creates and never waits on; it exists for as long as that process, so a
/// process that was killed leaves no stale owner behind, and it can be released from any thread (a mutex could not).
/// </para>
/// <para>
/// Commands that arrive before the shell is ready wait: <see cref="BeginReceiving"/> opens the gate, and the sender waits for its answer until then.
/// </para>
/// </remarks>
public sealed class SingleInstanceGuard : IDisposable
{
	/// <summary>The answer of the running IDE to a command that it took.</summary>
	public const string Accepted = "ok";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Semaphore _owner;
	private readonly string _pipeName;
	private readonly CancellationTokenSource _stopping = new();
	private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private readonly Task _listening;

	private SingleInstanceGuard(Semaphore owner, string name)
	{
		_owner = owner;
		_pipeName = PipeNameOf(name);
		_listening = Task.Run(ListenAsync);
	}

	/// <summary>
	/// Raised for each command line that a later start handed over, after <see cref="BeginReceiving"/>. It runs on a pool thread; the handler brings the work to the UI thread.
	/// </summary>
	public event EventHandler<ForwardedCommand>? CommandReceived;

	/// <summary>
	/// Makes the name that stands for a configuration folder.
	/// </summary>
	/// <param name="configDirectory">The configuration folder.</param>
	/// <returns>A name that is the same for the same folder (without regard to case and to a trailing separator) and different for another one.</returns>
	public static string NameFor(string configDirectory)
	{
		string normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(configDirectory)).ToUpperInvariant();
		byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));

		return "TombIDE.Wpf-" + Convert.ToHexString(hash, 0, 8);
	}

	/// <summary>
	/// Tries to become the instance that owns a name.
	/// </summary>
	/// <param name="name">The name (<see cref="NameFor"/>).</param>
	/// <returns>The guard of the instance that owns the name now, or <see langword="null"/> when another process owns it: this start hands its command line over and exits.</returns>
	public static SingleInstanceGuard? TryBecomePrimary(string name)
	{
		var owner = new Semaphore(0, 1, OwnerNameOf(name), out bool created);

		if (!created)
		{
			owner.Dispose();

			return null;
		}

		return new SingleInstanceGuard(owner, name);
	}

	internal static string OwnerNameOf(string name)
		=> @"Local\" + name;

	internal static string PipeNameOf(string name)
		=> name + ".commands";

	/// <summary>
	/// Starts to hand the commands that arrived, and the ones that arrive, to <see cref="CommandReceived"/>. Call it once the handler is attached and the shell can act.
	/// </summary>
	public void BeginReceiving()
		=> _ready.TrySetResult();

	/// <summary>
	/// Stops listening and gives up the name, so that the next start becomes the instance.
	/// </summary>
	public void Dispose()
	{
		_stopping.Cancel();
		_ready.TrySetCanceled();

		try
		{
			_ = _listening.Wait(TimeSpan.FromSeconds(2));
		}
		catch (AggregateException)
		{
			// The loop ended by being canceled.
		}

		_owner.Dispose();
		_stopping.Dispose();
	}

	private async Task ListenAsync()
	{
		while (!_stopping.IsCancellationRequested)
		{
			NamedPipeServerStream? server = null;

			try
			{
				server = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

				await server.WaitForConnectionAsync(_stopping.Token).ConfigureAwait(false);

				// The next client can connect while this one is answered.
				NamedPipeServerStream connected = server;

				server = null;

				_ = Task.Run(() => HandleAsync(connected));
			}
			catch (OperationCanceledException)
			{
				return;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Warn(exception, "The pipe of the single instance failed; it listens again.");

				await Task.Delay(200).ConfigureAwait(false);
			}
			finally
			{
				server?.Dispose();
			}
		}
	}

	private async Task HandleAsync(NamedPipeServerStream pipe)
	{
		await using (pipe.ConfigureAwait(false))
		{
			try
			{
				using var reader = new StreamReader(pipe, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
				using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);

				timeout.CancelAfter(TimeSpan.FromSeconds(30));

				string? line = await ReadLineAsync(reader, timeout.Token).ConfigureAwait(false);

				if (line is null || ForwardedCommand.TryDeserialize(line) is not { } command)
				{
					await WriteAnswerAsync(pipe, "refused").ConfigureAwait(false);

					return;
				}

				// A command that arrives while the shell starts waits until it can act on it.
				await _ready.Task.WaitAsync(timeout.Token).ConfigureAwait(false);

				CommandReceived?.Invoke(this, command);

				await WriteAnswerAsync(pipe, Accepted).ConfigureAwait(false);
			}
			catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
			{
				s_logger.Info("A command line of a second start was not handled: {0}", exception.Message);
			}
			catch (Exception exception)
			{
				s_logger.Error(exception, "A command line of a second start failed.");
			}
		}
	}

	// A line of at most the size of a message; a longer one is not read to its end.
	private static async Task<string?> ReadLineAsync(StreamReader reader, CancellationToken cancellationToken)
	{
		var builder = new StringBuilder();
		char[] buffer = new char[1];

		while (builder.Length <= ForwardedCommand.MaxMessageLength)
		{
			int read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);

			if (read == 0 || buffer[0] == '\n')
				return builder.Length == 0 && read == 0 ? null : builder.ToString().TrimEnd('\r');

			_ = builder.Append(buffer[0]);
		}

		return null;
	}

	private static async Task WriteAnswerAsync(NamedPipeServerStream pipe, string answer)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(answer + "\n");

		await pipe.WriteAsync(bytes).ConfigureAwait(false);
		await pipe.FlushAsync().ConfigureAwait(false);
	}
}
