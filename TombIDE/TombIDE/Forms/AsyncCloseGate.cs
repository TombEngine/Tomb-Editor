#nullable enable

using NLog;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TombIDE
{
	/// <summary>
	/// Lets a form close only after an asynchronous question and an asynchronous stop (plan T40): the first close is always cancelled, the question is
	/// awaited without a nested message pump, and when it was agreed the form closes again, with the result the first close carried.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A modal form that cancels its close gets its <see cref="Form.DialogResult"/> reset to <see cref="DialogResult.None"/>, and a later
	/// <see cref="Form.Close"/> ends the dialog with <see cref="DialogResult.Cancel"/>. The gate keeps the result that the first close carried and
	/// sets it again when the question was agreed, so "Back to start" (<see cref="DialogResult.OK"/>) is not turned into an exit.
	/// </para>
	/// <para>
	/// A stop that the application starts itself (a restart after the paths of the project changed) uses <see cref="ConfirmAsync"/> and
	/// <see cref="StopAsync"/> and then <see cref="Finish"/>: <see cref="Application.Exit"/> ends a modal dialog without closing the form, so a stop
	/// that waited for the close would never run.
	/// </para>
	/// </remarks>
	internal sealed class AsyncCloseGate
	{
		private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

		private readonly Form _form;
		private readonly Func<Task<bool>> _confirmAsync;
		private readonly Func<Task> _stopAsync;
		private readonly Func<bool> _hasUnsavedWork;

		private bool _isBusy;
		private bool _isStopped;

		/// <summary>
		/// Initializes a new instance of the <see cref="AsyncCloseGate"/> class.
		/// </summary>
		/// <param name="form">The form that closes.</param>
		/// <param name="confirmAsync">Asks whether the form may close; <see langword="false"/> keeps it open. It may show prompts.</param>
		/// <param name="stopAsync">Stops what the form hosts, once the question was agreed.</param>
		/// <param name="hasUnsavedWork">Tells whether closing would lose work; decides whether a close of the system (shutdown, task manager) may skip the question.</param>
		public AsyncCloseGate(Form form, Func<Task<bool>> confirmAsync, Func<Task> stopAsync, Func<bool> hasUnsavedWork)
		{
			_form = form;
			_confirmAsync = confirmAsync;
			_stopAsync = stopAsync;
			_hasUnsavedWork = hasUnsavedWork;
		}

		/// <summary>
		/// Gets a value indicating whether the stop ran, so the form closes without asking again.
		/// </summary>
		public bool IsStopped => _isStopped;

		/// <summary>
		/// Gets a value indicating whether a close is under way: its question is open or it was agreed and the stop ran. A close that the user refused is over, so this is
		/// <see langword="false"/> again. Work that finishes while this is <see langword="true"/> must not start anything that the stop would have to undo.
		/// </summary>
		public bool IsClosing => _isBusy || _isStopped;

		/// <summary>
		/// Decides what a close of the form does; call it from the closing handler.
		/// </summary>
		/// <param name="e">The arguments of the close; cancelled when the form must stay open for now.</param>
		/// <returns><see langword="true"/> when the form closes now; <see langword="false"/> when the close was cancelled (the question runs, and the form closes again when it was agreed).</returns>
		public bool Intercept(CancelEventArgs e)
		{
			if (_isStopped)
				return true;

			CloseReason reason = (e as FormClosingEventArgs)?.CloseReason ?? CloseReason.None;

			// The system does not wait for an asynchronous stop, and a question would hold up the logoff. With nothing unsaved the form closes at once: the
			// drafts are already on disk, and the layout and the session are what they were last saved as.
			if (reason is CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing && !_hasUnsavedWork())
			{
				_isStopped = true;

				return true;
			}

			e.Cancel = true;

			if (_isBusy)
				return false;

			_ = CloseAsync(_form.DialogResult);

			return false;
		}

		/// <summary>
		/// Asks whether the form may close.
		/// </summary>
		/// <returns><see langword="true"/> when it may; <see langword="false"/> when the user cancelled, the question failed, or another close is under way.</returns>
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
			catch (Exception ex)
			{
				// A question that fails counts as a refusal, so nothing is lost to an error.
				s_logger.Error(ex, "The question before the form closes failed.");
			}
			finally
			{
				if (!agreed)
					_isBusy = false;
			}

			return agreed;
		}

		/// <summary>
		/// Stops what the form hosts. Call it after <see cref="ConfirmAsync"/> agreed; a stop that fails is logged and counts as done, because the form closes anyway.
		/// </summary>
		/// <returns>A task that completes when the stop has run.</returns>
		public async Task StopAsync()
		{
			try
			{
				await _stopAsync();
			}
			catch (Exception ex)
			{
				s_logger.Error(ex, "Stopping before the form closes failed.");
			}

			_isStopped = true;
		}

		/// <summary>
		/// Closes the form after <see cref="StopAsync"/> ran: a modal form ends its dialog with the result, any other form closes.
		/// </summary>
		/// <param name="result">The dialog result of a modal form; <see cref="DialogResult.None"/> counts as <see cref="DialogResult.Cancel"/>.</param>
		public void Finish(DialogResult result)
		{
			if (_form.IsDisposed)
				return;

			if (_form.Modal)
				_form.DialogResult = result == DialogResult.None ? DialogResult.Cancel : result;
			else
				_form.Close();
		}

		private async Task CloseAsync(DialogResult result)
		{
			if (!await ConfirmAsync())
				return;

			await StopAsync();

			// The awaits above can all complete synchronously, which leaves this code inside the first close; closing from in there would be undone by
			// its cancellation. The form closes once the first close has returned.
			if (!_form.IsDisposed)
				_form.BeginInvoke(new Action(() => Finish(result)));
		}
	}
}
