using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Text.Diagnostics;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.Building;
using TombLib.Scripting.Engines.Building;
using TombLib.Scripting.Profiles;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Building;

/// <summary>
/// What the last build did.
/// </summary>
internal enum BuildState
{
	/// <summary>
	/// No build ran yet, or the last one was canceled by a newer one.
	/// </summary>
	Idle,

	/// <summary>
	/// A build is running.
	/// </summary>
	Running,

	/// <summary>
	/// The last build succeeded.
	/// </summary>
	Succeeded,

	/// <summary>
	/// The last build failed.
	/// </summary>
	Failed
}

/// <summary>
/// Runs the builders of the engine profile: one run for the Build command, one for a save that triggers builders.
/// </summary>
/// <remarks>
/// <para>
/// A run goes through the builders of the profile in profile order (the Build command runs every one, a save runs the ones whose triggers match the saved
/// file), merges their problems into the one list of the Problems pane and their lines into the Compiler Output pane, and stops at the first builder that
/// fails, because a later builder may need what the failed one should have written. The Build command saves every modified document first, as WinForms did.
/// A new run cancels the one in progress (a build on save that a later save supersedes). Nothing here shows a dialog or takes the focus: a failed
/// run opens the output pane and leaves the editor where it was. No run starts while the host works in the folders of the project (<see cref="GetRefusal"/>). The service belongs to the UI thread.
/// </para>
/// </remarks>
internal sealed class BuildService : IDisposable
{
	private readonly ProjectScope _scope;
	private readonly ScriptWorkspace _workspace;
	private readonly LanguageBindingRegistry _bindings;
	private readonly ScriptBuilderRegistry _builders;
	private readonly DocumentSession _documents;
	private readonly ProblemsService _problems;
	private readonly OutputService _output;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;

	private CancellationTokenSource? _current;
	private Task _running = Task.CompletedTask;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="BuildService"/> class.
	/// </summary>
	/// <param name="scope">The project scope, whose host can refuse a build.</param>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="bindings">The language bindings, whose matcher tells which builders a file triggers.</param>
	/// <param name="builders">The builders by id.</param>
	/// <param name="documents">The documents, which the Build command saves first.</param>
	/// <param name="problems">The problems of the project.</param>
	/// <param name="output">The output of the project.</param>
	/// <param name="localization">The texts of the output and of the Problems source.</param>
	/// <param name="logger">The logger.</param>
	public BuildService(
		ProjectScope scope,
		ScriptWorkspace workspace,
		LanguageBindingRegistry bindings,
		ScriptBuilderRegistry builders,
		DocumentSession documents,
		ProblemsService problems,
		OutputService output,
		ILocalizationService localization,
		ILogger<BuildService> logger)
	{
		_scope = scope;
		_workspace = workspace;
		_bindings = bindings;
		_builders = builders;
		_documents = documents;
		_problems = problems;
		_output = output;
		_localization = localization;
		_logger = logger;
	}

	/// <summary>
	/// Occurs when the state of the build changed.
	/// </summary>
	public event EventHandler? StateChanged;

	/// <summary>
	/// Occurs when a run ended, with its outcome (also for a run that failed).
	/// </summary>
	public event EventHandler<BuildFinishedEventArgs>? Finished;

	/// <summary>
	/// Gets what the last build did.
	/// </summary>
	public BuildState State { get; private set; }

	/// <summary>
	/// Gets a value indicating whether the Build command is saving the modified documents, whose saves must not start a build on save of their own.
	/// </summary>
	public bool IsSavingForBuild { get; private set; }

	/// <summary>
	/// Gets a value indicating whether the profile of the engine has a builder, so the Build command has something to run.
	/// </summary>
	public bool HasBuilders => _workspace.Profile.Builders.Count > 0;

	/// <summary>
	/// Asks the host whether a build may start now; the host tells the user when it may not.
	/// </summary>
	/// <returns><see langword="null"/> when it may, as for a studio that stands alone; otherwise, what the host told the user.</returns>
	public string? GetRefusal()
		=> _scope.ShellLink?.RefuseBuild();

	/// <summary>
	/// Gets the builders that saving a file triggers, with the compiler of each as the settings select it.
	/// </summary>
	/// <param name="filePath">The saved file.</param>
	/// <returns>The builders that run on save, in profile order; empty when the file triggers none or a triggered one cannot build on save.</returns>
	public IReadOnlyList<BuilderBinding> GetBuildOnSaveBuilders(string filePath)
	{
		IReadOnlyList<BuilderBinding> triggered = _bindings.Matcher.FindTriggeredBuilders(filePath);

		// A builder that cannot build on save (NG_Center, an external compiler) makes the whole save build nothing: a later builder may need its output.
		return triggered.Count > 0 && triggered.All(builder => _builders.CanBuildOnSave(builder.BuilderId)) ? triggered : [];
	}

	/// <summary>
	/// Runs every builder of the profile (the Build command), after saving the modified documents.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the run.</param>
	/// <param name="trigger">Who asked for the build: the user, or an agent.</param>
	/// <returns>The outcome, or <see langword="null"/> when there is no builder, the host refused the build, or a newer run took over.</returns>
	public async Task<BuildOutcome?> BuildAsync(CancellationToken cancellationToken = default, ScriptBuildTrigger trigger = ScriptBuildTrigger.Command)
	{
		// A build that is refused saves nothing either.
		if (!HasBuilders || GetRefusal() is not null)
			return null;

		// WinForms saved everything before it compiled. These saves are part of the build, so build on save ignores them.
		IsSavingForBuild = true;

		// What the saves have to say goes into the output of this build, below its header.
		List<string> notSaved = [];

		try
		{
			foreach (var document in _documents.GetModifiedDocuments())
			{
				bool wasThere = document.LocalPath is not { } path || File.Exists(path);
				DocumentSessionSaveResult saved = await _documents.SaveAsync(document, DocumentSaveOrigin.User, cancellationToken).ConfigureAwait(true);

				// A file that is gone is written again by the save (the text is the user's), and the build uses it: the output says so.
				if (!wasThere && saved.Outcome == DocumentSessionSaveOutcome.Saved)
					notSaved.Add(_localization.Format("~TombIDE.Build.Output.WrittenAgain", _documents.NameOf(document)));

				if (saved.Outcome is not DocumentSessionSaveOutcome.Saved and not DocumentSessionSaveOutcome.NotTracked)
					notSaved.Add(_localization.Format("~TombIDE.Build.Output.NotSaved", _documents.NameOf(document), saved.Reason ?? string.Empty));
			}
		}
		finally
		{
			IsSavingForBuild = false;
		}

		return await RunAsync(_workspace.Profile.Builders, trigger, null, cancellationToken, notSaved).ConfigureAwait(true);
	}

	/// <summary>
	/// Runs the builders that a save of a file triggers (build on save).
	/// </summary>
	/// <param name="builders">The builders, from <see cref="GetBuildOnSaveBuilders"/>.</param>
	/// <param name="savedFilePath">The file that was saved.</param>
	/// <returns>The outcome, or <see langword="null"/> when the host refused the build or a newer run took over.</returns>
	public Task<BuildOutcome?> BuildOnSaveAsync(IReadOnlyList<BuilderBinding> builders, string savedFilePath)
		=> RunAsync(builders, ScriptBuildTrigger.Save, savedFilePath, CancellationToken.None);

	/// <summary>
	/// Waits for the run in progress.
	/// </summary>
	/// <returns>A task that completes when no run is in progress.</returns>
	public Task WaitAsync()
		=> _running;

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_current?.Cancel();
		_current?.Dispose();
	}

	private async Task<BuildOutcome?> RunAsync(IReadOnlyList<BuilderBinding> builders, ScriptBuildTrigger trigger, string? savedFilePath, CancellationToken cancellationToken, IReadOnlyList<string>? warnings = null)
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		// Asked here for a build on save, and again after the saves of the Build command, during which an operation can have started.
		if (GetRefusal() is not null)
			return null;

		// A newer run supersedes the one in progress.
		_current?.Cancel();

		var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

		_current = source;

		Task<BuildOutcome?> run = RunCoreAsync(builders, trigger, savedFilePath, source, warnings ?? []);

		_running = run;

		return await run.ConfigureAwait(true);
	}

	private async Task<BuildOutcome?> RunCoreAsync(IReadOnlyList<BuilderBinding> builders, ScriptBuildTrigger trigger, string? savedFilePath, CancellationTokenSource source, IReadOnlyList<string> warnings)
	{
		CancellationToken token = source.Token;
		var problems = new List<ScriptProblem>();
		var started = Stopwatch.StartNew();
		bool succeeded = true;

		SetState(BuildState.Running);
		_output.BeginBuild(_localization.Format("~TombIDE.Build.Output.Started", DateTime.Now.ToString("T", CultureInfo.CurrentCulture)));

		foreach (string warning in warnings)
			_output.Append(warning, DiagnosticSeverity.Warning);

		_output.Append(trigger == ScriptBuildTrigger.Save ? _localization.Format("~TombIDE.Build.Output.BuildingAfterSave", Path.GetFileName(savedFilePath) ?? string.Empty) : _localization["~TombIDE.Build.Output.Building"]);

		// Progress reports reach the output on the UI thread, where this run started.
		var progress = new Progress<ScriptBuildOutputLine>(_output.Append);

		try
		{
			foreach (BuilderBinding binding in builders)
			{
				token.ThrowIfCancellationRequested();

				IScriptBuilder? builder = _builders.Create(binding.BuilderId, _workspace);

				if (builder is null)
				{
					_output.Append(_localization.Format("~TombIDE.Build.Output.NoBuilder", binding.BuilderId), DiagnosticSeverity.Error);
					succeeded = false;

					break;
				}

				ScriptBuildResult result = await builder.BuildAsync(new ScriptBuildRequest(binding, trigger, savedFilePath), progress, token).ConfigureAwait(true);

				problems.AddRange(result.Problems);

				if (!result.Succeeded)
				{
					succeeded = false;

					break;
				}
			}
		}
		catch (OperationCanceledException)
		{
			// A newer run or the end of the studio: this run leaves no trace, the state belongs to the one that took over.
			if (ReferenceEquals(_current, source))
				SetState(BuildState.Idle);

			return null;
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogError(exception, "A builder failed with an exception.");
			_output.Append(_localization.Format("~TombIDE.Build.Output.Failed", exception.Message), DiagnosticSeverity.Error);
			succeeded = false;
		}

		if (token.IsCancellationRequested)
			return null;

		started.Stop();
		_problems.SetProblems(_localization["~TombIDE.Problems.Source.Build"], problems);
		_output.Append(_localization.Format(succeeded ? "~TombIDE.Build.Output.Succeeded" : "~TombIDE.Build.Output.FailedIn", started.ElapsedMilliseconds), succeeded ? DiagnosticSeverity.Information : DiagnosticSeverity.Error);

		SetState(succeeded ? BuildState.Succeeded : BuildState.Failed);

		var outcome = new BuildOutcome(succeeded, problems, started.Elapsed, trigger);

		Finished?.Invoke(this, new BuildFinishedEventArgs(outcome));

		return outcome;
	}

	private void SetState(BuildState state)
	{
		if (State == state)
			return;

		State = state;
		StateChanged?.Invoke(this, EventArgs.Empty);
	}
}

/// <summary>
/// The outcome of one build run.
/// </summary>
/// <param name="Succeeded">Whether every builder succeeded.</param>
/// <param name="Problems">The problems of the run, from every builder that ran.</param>
/// <param name="Duration">How long the run took.</param>
/// <param name="Trigger">What started the run.</param>
internal sealed record BuildOutcome(bool Succeeded, IReadOnlyList<ScriptProblem> Problems, TimeSpan Duration, ScriptBuildTrigger Trigger);

/// <summary>
/// Carries the outcome of a build run that ended.
/// </summary>
/// <param name="outcome">The outcome.</param>
internal sealed class BuildFinishedEventArgs(BuildOutcome outcome) : EventArgs
{
	/// <summary>
	/// Gets the outcome.
	/// </summary>
	public BuildOutcome Outcome { get; } = outcome;
}
