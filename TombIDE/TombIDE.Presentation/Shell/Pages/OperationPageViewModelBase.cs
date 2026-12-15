using Nickelony.Toolkit.Localization;
using System;
using System.Threading;
using TombIDE.Presentation.Shell.Headings;

namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// What a page that runs an operation has in common, whether it sets a project up (New Project, Import Project) or works in the Level Manager (New Level, Import Level; design V03 to V05, V13,
/// V14): the heading with its Back, the summary line above the footer, the busy state in which only Cancel is live (design M02) with its progress bar, and the Cancel that leaves the page when
/// nothing runs.
/// </summary>
public abstract class OperationPageViewModelBase : ShellPageViewModel
{
	private CancellationTokenSource? _operation;
	private bool _isBusy;
	private double _progress;
	private string _progressText = string.Empty;
	private string _summaryText = string.Empty;
	private string _summaryIconKey = "Misc/tick";
	private bool _summaryIsError;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="createHeading">Makes the heading of the page; it is given what leaves the page, for a heading whose Back does that itself.</param>
	protected OperationPageViewModelBase(Localizer text, Func<Action, SubPageHeadingViewModel> createHeading)
	{
		Text = text;

		Heading = createHeading(LeavePage);
	}

	/// <summary>Gets the heading of the page: Back, the title and the muted line of the step.</summary>
	public SubPageHeadingViewModel Heading { get; }

	/// <summary>Gets the texts.</summary>
	protected Localizer Text { get; }

	/// <summary>Gets a value indicating whether an operation runs: the heading's Back and everything but Cancel are disabled (design M02).</summary>
	public bool IsBusy
	{
		get => _isBusy;
		protected set
		{
			if (!SetProperty(ref _isBusy, value))
				return;

			Heading.IsBusy = value;

			OnPropertyChanged(nameof(IsIdle));
			OnPropertyChanged(nameof(CanLeave));
			OnBusyChanged();
		}
	}

	/// <summary>Gets a value indicating whether no operation runs, so the sheet can be edited.</summary>
	public bool IsIdle => !_isBusy;

	/// <summary>Gets the part of the operation that is done, from 0 to 1.</summary>
	public double Progress
	{
		get => _progress;
		protected set => SetProperty(ref _progress, value);
	}

	/// <summary>Gets the text on the progress bar ("Copying engine files... 65 %").</summary>
	public string ProgressText
	{
		get => _progressText;
		protected set => SetProperty(ref _progressText, value);
	}

	/// <summary>Gets the line above the footer: what the primary button will do, or the error that stopped it.</summary>
	public string SummaryText
	{
		get => _summaryText;
		protected set
		{
			if (SetProperty(ref _summaryText, value))
				OnPropertyChanged(nameof(HasSummary));
		}
	}

	/// <summary>Gets a value indicating whether there is a summary line to show.</summary>
	public bool HasSummary => _summaryText.Length > 0;

	/// <summary>Gets the key of the icon of the summary line: the tick, the download glyph, or the error icon.</summary>
	public string SummaryIconKey
	{
		get => _summaryIconKey;
		protected set => SetProperty(ref _summaryIconKey, value);
	}

	/// <summary>Gets a value indicating whether the summary line is an error.</summary>
	public bool SummaryIsError
	{
		get => _summaryIsError;
		protected set => SetProperty(ref _summaryIsError, value);
	}

	/// <summary>Gets a value indicating whether the page can be left now: nothing runs. The Back of the keyboard, the sidebar and the close of the project ask it too.</summary>
	public override bool CanLeave => !_isBusy;

	/// <summary>
	/// Cancels the operation that runs, or leaves the page when none runs (the Cancel button of the footer).
	/// </summary>
	public void CancelOrLeave()
	{
		if (_isBusy)
			_operation?.Cancel();
		else
			LeavePage();
	}

	/// <summary>
	/// Leaves the page: for the start host the start page, for a page of a project the page that it was opened from. Nothing happens while an operation runs.
	/// </summary>
	public void LeavePage()
	{
		if (!_isBusy)
			Leave();
	}

	/// <summary>
	/// Starts an operation: the page is busy until <see cref="EndOperation"/>.
	/// </summary>
	/// <returns>The token that Cancel cancels.</returns>
	protected CancellationToken BeginOperation()
	{
		_operation?.Dispose();
		_operation = new CancellationTokenSource();

		Progress = 0.0;
		ProgressText = string.Empty;
		IsBusy = true;

		return _operation.Token;
	}

	/// <summary>
	/// Ends the operation that <see cref="BeginOperation"/> started.
	/// </summary>
	protected void EndOperation()
	{
		IsBusy = false;

		_operation?.Dispose();
		_operation = null;
	}

	/// <summary>
	/// Shows a line above the footer.
	/// </summary>
	/// <param name="text">The line.</param>
	/// <param name="iconKey">The key of its icon.</param>
	/// <param name="isError">Whether it is an error.</param>
	protected void ShowSummary(string text, string iconKey, bool isError = false)
	{
		SummaryText = text;
		SummaryIconKey = isError ? "General/severity-error" : iconKey;
		SummaryIsError = isError;
	}

	/// <summary>
	/// Leaves the page; it is called when no operation runs.
	/// </summary>
	protected abstract void Leave();

	/// <summary>
	/// Called when the page becomes busy or idle; a derived class refreshes its commands.
	/// </summary>
	protected virtual void OnBusyChanged()
	{ }
}
