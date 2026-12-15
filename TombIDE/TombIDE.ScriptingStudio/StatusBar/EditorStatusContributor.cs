using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Icons;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The segments of the status bar that follow the editor of the active tab: row and column, the selection, the error and warning counts, the
/// argument hint box, and the zoom with its reset button.
/// </summary>
/// <remarks>
/// <para>
/// The tracker rebinds to the editor of the shown tab whenever it changes. The segments collapse when no tab is open. The counts come from
/// <see cref="ProblemCounts"/>. The build state, the server state and the encoding item are contributed by their own slices through
/// <see cref="IStatusBarContributor"/>; the right zone starts with the zoom.
/// </para>
/// <para>
/// The hint is asked of the language once the caret has rested for a moment (<see cref="ScriptEditorView.GetSignatureHelpAsync"/>), so
/// typing never waits for it, and an answer for a caret that moved on is dropped.
/// </para>
/// </remarks>
internal sealed class EditorStatusContributor : IStatusBarContributor, IDisposable
{
	private static readonly TimeSpan s_hintDelay = TimeSpan.FromMilliseconds(150);

	private readonly DocumentSession _documents;
	private readonly ILocalizationService _localization;
	private readonly ProblemCounts _problems;
	private readonly ProblemsViewModel _problemList;

	private readonly CommandHost _commands;
	private readonly Button _position = StatusBarItems.CreateButton();
	private readonly TextBlock _selection = StatusBarItems.CreateText();
	private readonly StackPanel _problemPanel = new() { Orientation = Orientation.Horizontal };
	private readonly Button _errorsButton;
	private readonly Button _warningsButton;
	private readonly TextBlock _errorsCount;
	private readonly TextBlock _warningsCount;
	private readonly Button _zoom = StatusBarItems.CreateButton();
	private readonly ArgumentHintBox _hint = new() { MinWidth = 40.0 };

	private ScriptEditorView? _view;
	private CancellationTokenSource? _hintRequest;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="EditorStatusContributor"/> class.
	/// </summary>
	/// <param name="documents">The documents whose active editor the segments follow.</param>
	/// <param name="localization">The texts of the segments.</param>
	/// <param name="problems">The error and warning counts.</param>
	/// <param name="problemList">The Problems list, which a click on a count limits to that kind.</param>
	/// <param name="commands">The commands, which the position item runs: a click on it is Go to Line.</param>
	public EditorStatusContributor(DocumentSession documents, ILocalizationService localization, ProblemCounts problems, ProblemsViewModel problemList, CommandHost commands)
	{
		_documents = documents;
		_localization = localization;
		_problems = problems;
		_problemList = problemList;
		_commands = commands;

		// A click on the row and column asks for a line, as in VS Code.
		_position.ToolTip = localization["~TombIDE.StatusBar.GoToLineTip"];
		_position.Click += (_, _) => _commands.Start(PaletteModes.Line.CommandId);

		// A click on a count opens the Problems list limited to that kind (T20). The icons carry the severity, so the buttons show the number only.
		_errorsButton = StatusBarItems.CreateCounter(StudioIcon.Error, out _errorsCount);
		_warningsButton = StatusBarItems.CreateCounter(StudioIcon.Warning, out _warningsCount);
		_errorsButton.ToolTip = localization["~TombIDE.StatusBar.ShowErrors"];
		_warningsButton.ToolTip = localization["~TombIDE.StatusBar.ShowWarnings"];
		_errorsButton.Click += (_, _) => _problemList.ShowOnly(DiagnosticSeverity.Error);
		_warningsButton.Click += (_, _) => _problemList.ShowOnly(DiagnosticSeverity.Warning);
		_problemPanel.Children.Add(_errorsButton);
		_problemPanel.Children.Add(_warningsButton);

		// The zoom shows only while it is not 100 %, and a click on it goes back to 100 %.
		_zoom.ToolTip = localization["~TombIDE.StatusBar.ResetZoomTip"];
		_zoom.Click += (_, _) => _view?.ResetZoom();

		_documents.ActiveViewChanged += HandleActiveViewChanged;
		_problems.Changed += HandleProblemsChanged;

		Rebind();
		UpdateProblems();
	}

	/// <inheritdoc/>
	public IEnumerable<StatusBarSegment> CreateSegments()
	{
		yield return new StatusBarSegment("position", StatusBarZone.Left, 10, _position);
		yield return new StatusBarSegment("selection", StatusBarZone.Left, 20, _selection);
		yield return new StatusBarSegment("problems", StatusBarZone.Left, 30, _problemPanel);
		yield return new StatusBarSegment("argumentHint", StatusBarZone.Center, 10, _hint);
		yield return new StatusBarSegment("zoom", StatusBarZone.Right, 90, _zoom);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ActiveViewChanged -= HandleActiveViewChanged;
		_problems.Changed -= HandleProblemsChanged;

		Detach();
		_hintRequest?.Cancel();
		_hintRequest?.Dispose();
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> Rebind();

	private void HandleProblemsChanged(object? sender, EventArgs e)
		=> UpdateProblems();

	private void Rebind()
	{
		ScriptEditorView? active = _documents.ActiveView;

		if (ReferenceEquals(active, _view))
			return;

		Detach();

		_view = active;

		if (active is not null)
		{
			active.Editor.TextArea.Caret.PositionChanged += HandleCaretChanged;
			active.Editor.TextArea.SelectionChanged += HandleSelectionChanged;
			active.ZoomChanged += HandleZoomChanged;
		}

		UpdatePosition();
		UpdateSelection();
		UpdateZoom();
		RequestHint();
	}

	private void Detach()
	{
		if (_view is null)
			return;

		_view.Editor.TextArea.Caret.PositionChanged -= HandleCaretChanged;
		_view.Editor.TextArea.SelectionChanged -= HandleSelectionChanged;
		_view.ZoomChanged -= HandleZoomChanged;
		_view = null;
	}

	private void HandleCaretChanged(object? sender, EventArgs e)
	{
		UpdatePosition();
		RequestHint();
	}

	private void HandleSelectionChanged(object? sender, EventArgs e)
		=> UpdateSelection();

	private void HandleZoomChanged(object? sender, EventArgs e)
		=> UpdateZoom();

	private void UpdatePosition()
	{
		if (_view is null)
		{
			_position.Visibility = Visibility.Collapsed;

			return;
		}

		ICSharpCode.AvalonEdit.Document.TextLocation location = _view.Editor.TextArea.Caret.Location;

		_position.Content = _localization.Format("~TombIDE.StatusBar.Position", location.Line, location.Column);
		_position.Visibility = Visibility.Visible;
	}

	private void UpdateSelection()
	{
		int length = _view?.Editor.TextArea.Selection.Length ?? 0;

		_selection.Text = _localization.Format("~TombIDE.StatusBar.Selected", length);
		_selection.Visibility = length > 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	private void UpdateProblems()
	{
		_errorsCount.Text = _problems.Errors.ToString(CultureInfo.CurrentCulture);
		_warningsCount.Text = _problems.Warnings.ToString(CultureInfo.CurrentCulture);

		// A screen reader says the kind with the number.
		AutomationProperties.SetName(_errorsButton, _localization.Format("~TombIDE.StatusBar.ProblemsErrors", _problems.Errors));
		AutomationProperties.SetName(_warningsButton, _localization.Format("~TombIDE.StatusBar.ProblemsWarnings", _problems.Warnings));
	}

	private void UpdateZoom()
	{
		if (_view is null || _view.ZoomLevel == 100)
		{
			_zoom.Visibility = Visibility.Collapsed;

			return;
		}

		_zoom.Content = _localization.Format("~TombIDE.StatusBar.Zoom", _view.ZoomLevel);
		_zoom.Visibility = Visibility.Visible;
	}

	// The hint follows the caret once it rests; a request for a caret that moved on is canceled and its answer dropped.
	private void RequestHint()
	{
		_hintRequest?.Cancel();
		_hintRequest?.Dispose();
		_hintRequest = null;

		if (_view is not { } view)
		{
			_hint.SetHint(null);

			return;
		}

		var request = new CancellationTokenSource();

		_hintRequest = request;

		_ = ShowHintAsync(view, request.Token);
	}

	private async Task ShowHintAsync(ScriptEditorView view, CancellationToken cancellationToken)
	{
		try
		{
			await Task.Delay(s_hintDelay, cancellationToken).ConfigureAwait(true);

			SignatureHelpInformation? information = await view.GetSignatureHelpAsync(cancellationToken).ConfigureAwait(true);

			if (!cancellationToken.IsCancellationRequested)
				_hint.SetHint(ArgumentHint.From(information), view.GetSyntaxColors);
		}
		catch (OperationCanceledException)
		{
			// The caret moved on.
		}
	}
}
