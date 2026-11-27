using NLog;
using System;
using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell.Closing;

/// <summary>
/// Why a window is asked to close.
/// </summary>
public enum CloseReason
{
	/// <summary>The user or the application closes the window (the close button, Alt+F4, Exit).</summary>
	Normal,

	/// <summary>Windows ends the session (logoff, shutdown, the task manager). The system does not wait for an asynchronous question.</summary>
	SessionEnding
}

/// <summary>
/// Lets the main window close only after an asynchronous question and an asynchronous stop (plan step 4.8, the old IDE's <c>AsyncCloseGate</c>): the first close is always
/// canceled, the question is awaited without a nested message pump, and when it was agreed the window closes again.
/// </summary>
/// <remarks>
/// <para>
/// The window calls <see cref="Intercept"/> from its closing handler and cancels the close when it answers <see langword="false"/>. The question and the stop are the shell's:
/// the Close Projects review and the question of every studio, then the end of every session.
/// </para>
/// <para>
/// A stop that the application starts itself (a restart, Exit from a command) uses <see cref="ConfirmAsync"/>, <see cref="StopAsync"/> and then <see cref="Finish"/>, which closes
/// the window without asking again.
/// </para>
/// </remarks>
public sealed class AsyncCloseGate
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Func<Task<bool>> _confirmAsync;
	private readonly Func<Task> _stopAsync;
	private readonly Func<bool> _hasUnsavedWork;
	private readonly Action<Action> _post;
	private readonly Action _close;

	private bool _isBusy;
	private bool _isStopped;

	/// <summary>
	/// Creates the gate.
	/// </summary>
	/// <param name="confirmAsync">Asks whether the window may close; <see langword="false"/> keeps it open. It may show prompts.</param>
	/// <param name="stopAsync">Stops what the window hosts, once the question was agreed.</param>
	/// <param name="hasUnsavedWork">Tells whether closing would lose work; decides whether the end of the session of Windows may skip the question.</param>
	/// <param name="post">Runs an action on the UI thread after the current message, so that a close that is under way has returned first.</param>
	/// <param name="close">Closes the window, which asks the gate again; the gate then lets it close.</param>
	public AsyncCloseGate(Func<Task<bool>> confirmAsync, Func<Task> stopAsync, Func<bool> hasUnsavedWork, Action<Action> post, Action close)
	{
		_confirmAsync = confirmAsync;
		_stopAsync = stopAsync;
		_hasUnsavedWork = hasUnsavedWork;
		_post = post;
		_close = close;
	}

	/// <summary>Gets a value indicating whether the stop ran, so the window closes without asking again.</summary>
	public bool IsStopped => _isStopped;

	/// <summary>
	/// Gets a value indicating whether a close is under way: its question is open or it was agreed and the stop ran. A close that the user refused is over, so this is
	/// <see langword="false"/> again. Work that finishes while this is <see langword="true"/> must not start anything that the stop would have to undo.
	/// </summary>
	public bool IsClosing => _isBusy || _isStopped;

	/// <summary>
	/// Decides what a close of the window does; call it from the closing handler.
	/// </summary>
	/// <param name="reason">Why the window closes.</param>
	/// <returns><see langword="true"/> when the window closes now; <see langword="false"/> when the close must be canceled (the question runs, and the window closes again when it was agreed).</returns>
	public bool Intercept(CloseReason reason)
	{
		if (_isStopped)
			return true;

		// The system does not wait for an asynchronous stop, and a question would hold up the logoff. With nothing unsaved the window closes at once: the drafts are already on
		// disk, and the layout and the session are what they were last saved as.
		if (reason == CloseReason.SessionEnding && !_hasUnsavedWork())
		{
			_isStopped = true;

			return true;
		}

		if (!_isBusy)
			_ = CloseAsync();

		return false;
	}

	/// <summary>
	/// Asks whether the window may close.
	/// </summary>
	/// <returns><see langword="true"/> when it may; <see langword="false"/> when the user canceled, the question failed, or another close is under way.</returns>
	public async Task<bool> ConfirmAsync()
	{
		if (_isBusy)
			return false;

		_isBusy = true;

		bool agreed = false;

		try
		{
			agreed = await _confirmAsync();
		}
		catch (Exception exception)
		{
			// A question that fails counts as a refusal, so nothing is lost to an error.
			s_logger.Error(exception, "The question before the window closes failed.");
		}
		finally
		{
			if (!agreed)
				_isBusy = false;
		}

		return agreed;
	}

	/// <summary>
	/// Stops what the window hosts. Call it after <see cref="ConfirmAsync"/> agreed; a stop that fails is logged and counts as done, because the window closes anyway.
	/// </summary>
	/// <returns>A task that is complete when the stop has run.</returns>
	public async Task StopAsync()
	{
		try
		{
			await _stopAsync();
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "Stopping before the window closes failed.");
		}

		_isStopped = true;
	}

	/// <summary>
	/// Closes the window after <see cref="StopAsync"/> ran; the gate lets that close through.
	/// </summary>
	public void Finish()
		=> _close();

	private async Task CloseAsync()
	{
		if (!await ConfirmAsync())
			return;

		await StopAsync();

		// The awaits above can all complete synchronously, which leaves this code inside the first close; closing from in there would be undone by its cancellation. The window
		// closes once the first close has returned.
		_post(Finish);
	}
}
