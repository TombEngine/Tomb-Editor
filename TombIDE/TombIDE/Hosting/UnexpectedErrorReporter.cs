using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Localization;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;

namespace TombIDE.Hosting;

/// <summary>
/// What the application does with an exception that nobody handled: it is logged, and the user is told in one localized sentence that names the log, never in the text of the
/// exception. One box is open at a time: an error that repeats (a handler of an event that throws on every frame) would otherwise pile up a box for each time, and the user could not reach
/// the first. An exception of a task that nobody awaited is logged and observed, so that it does not end the process.
/// </summary>
public sealed class UnexpectedErrorReporter
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IMessageBoxService _messages;
	private readonly Localizer _text;
	private readonly string _logFile;
	private int _isBoxOpen;

	/// <summary>
	/// Initializes a new instance of the <see cref="UnexpectedErrorReporter"/> class.
	/// </summary>
	/// <param name="messages">Shows the box.</param>
	/// <param name="text">The texts.</param>
	/// <param name="logFile">The full path of the log, which the box names.</param>
	public UnexpectedErrorReporter(IMessageBoxService messages, Localizer text, string logFile)
	{
		_messages = messages;
		_text = text;
		_logFile = logFile;
	}

	/// <summary>Gets a value indicating whether the box of an earlier error is open.</summary>
	public bool IsBoxOpen => Volatile.Read(ref _isBoxOpen) == 1;

	/// <summary>
	/// Reports an exception of the interface that nobody handled: it is logged as fatal, and a box tells the user, unless a box is open already.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>A task that is complete when the box was closed, or at once when none was opened.</returns>
	public Task ReportAsync(Exception exception)
	{
		s_logger.Fatal(exception, "Unhandled exception");

		// The error is in the log in any case; a second box is not opened over the first.
		return Interlocked.Exchange(ref _isBoxOpen, 1) == 1 ? Task.CompletedTask : ShowAsync();
	}

	/// <summary>
	/// Reports the commands of the shell that a key started and that failed, as the failure of their buttons is reported. Those of extensions have a report of their own
	/// (<see cref="TombLib.Workbench.Wpf.Commands.CommandFailureReporter"/>).
	/// </summary>
	/// <param name="host">The host that runs the commands for the keys.</param>
	public void Follow(CommandHost host)
		=> host.CommandRunCompleted += (_, e) =>
		{
			if (e.Result is { Outcome: CommandRunOutcome.Failed, Exception: { } exception } && !ExtensionCommands.IsExtensionCommand(e.Request.CommandId))
				_ = ReportAsync(exception);
		};

	/// <summary>
	/// Logs an exception of a task that nobody awaited. Nobody is told: a task that fails in the background is not an event of the user, and a box for each would be noise.
	/// </summary>
	/// <param name="exception">The exception of the task.</param>
	public void ReportUnobserved(AggregateException exception)
		=> s_logger.Error(exception, "A task failed and nobody awaited it.");

	private async Task ShowAsync()
	{
		try
		{
			_ = await _messages.ShowAsync(_text.Format("TombIDE.Shell.Unexpected", _logFile), _text["TombIDE.Shell.Title"], MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Error(exception, "The box about an unexpected error could not be shown.");
		}
		finally
		{
			Volatile.Write(ref _isBoxOpen, 0);
		}
	}
}
