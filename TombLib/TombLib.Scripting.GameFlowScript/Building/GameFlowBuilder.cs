using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Subprocess;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;
using TombLib.Scripting.GameFlowScript.Compilers;
using TombLib.Scripting.Profiles;
using CodeKitSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.GameFlowScript.Building;

/// <summary>
/// Builds a TR2 or TR3 GameFlow script with the external GameFlow compiler into the <c>data</c> folder of the engine.
/// </summary>
/// <remarks>
/// The builder id of the engine profile decides the game: <c>gameFlow2</c> builds for TR2, <c>gameFlow3</c> for TR3. A TR3 engine
/// from version 2.0 on (the product version of its executable) uses the version 2 compiler; an older one the classic compiler.
/// The layer has no <c>TRVersion</c>, so the profile carries the distinction.
/// </remarks>
public sealed class GameFlowBuilder : IScriptBuilder
{
	private const string Source = "GameFlow compiler";
	private const string SuccessText = "Script compiled successfully!";
	private const string FailureText = "ERROR: Couldn't compile script.";

	private static readonly Version s_gameFlow3Version2 = new(2, 0, 0, 0);

	private readonly ScriptWorkspace _workspace;
	private readonly bool _isTr3;
	private readonly bool _pauseCompiler;
	private readonly ILogger _logger;
	private readonly GameFlowCompilerPaths _paths;
	private readonly IProcessRunner _processRunner;
	private readonly Func<string, Version?> _readProductVersion;

	/// <summary>
	/// Initializes a new instance of the <see cref="GameFlowBuilder"/> class.
	/// </summary>
	/// <param name="workspace">The workspace to build; its engine executable decides the TR3 compiler.</param>
	/// <param name="builder">The builder of the engine profile: <see cref="GameFlowIds.GameFlow2Builder"/> or <see cref="GameFlowIds.GameFlow3Builder"/>.</param>
	/// <param name="pauseCompiler">Whether the compiler window waits for the user when it finishes.</param>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	/// <exception cref="ArgumentException"><paramref name="builder"/> is neither GameFlow builder.</exception>
	public GameFlowBuilder(ScriptWorkspace workspace, ScriptBuilderId builder, bool pauseCompiler = false, ILogger? logger = null)
		: this(workspace, builder, pauseCompiler, new GameFlowCompilerPaths(workspace.Resources.ProgramDirectory), new ProcessRunner(), ReadProductVersion, logger)
	{
	}

	internal GameFlowBuilder(
		ScriptWorkspace workspace,
		ScriptBuilderId builder,
		bool pauseCompiler,
		GameFlowCompilerPaths paths,
		IProcessRunner processRunner,
		Func<string, Version?> readProductVersion,
		ILogger? logger = null)
	{
		if (builder != GameFlowIds.GameFlow2Builder && builder != GameFlowIds.GameFlow3Builder)
			throw new ArgumentException($"'{builder}' is not a GameFlow builder.", nameof(builder));

		_workspace = workspace;
		_isTr3 = builder == GameFlowIds.GameFlow3Builder;
		_pauseCompiler = pauseCompiler;
		_paths = paths;
		_processRunner = processRunner;
		_readProductVersion = readProductVersion;
		_logger = logger ?? NullLogger.Instance;
	}

	/// <summary>
	/// Determines whether a TR3 engine uses the version 2 compiler: its executable has a product version of 2.0.0.0 or later.
	/// </summary>
	/// <param name="productVersion">The product version of the engine executable, or <see langword="null"/> when unknown.</param>
	/// <returns><see langword="true"/> for the version 2 compiler; <see langword="false"/> for the classic one.</returns>
	/// <remarks>A version with fewer than four parts counts with zeros for the missing ones, so <c>2.0</c> is <c>2.0.0.0</c>.</remarks>
	public static bool UsesVersion2Compiler(Version? productVersion)
		=> productVersion is not null && new Version(productVersion.Major, productVersion.Minor, Math.Max(productVersion.Build, 0), Math.Max(productVersion.Revision, 0)) >= s_gameFlow3Version2;

	/// <summary>
	/// Compiles the script on a thread-pool thread.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="progress">Receives the result line of the build.</param>
	/// <param name="cancellationToken">A token that cancels the build before it starts.</param>
	/// <returns>The outcome of the build; a compiler that fails or cannot run is a failed build with one problem, not an exception.</returns>
	public Task<ScriptBuildResult> BuildAsync(ScriptBuildRequest request, IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
		=> Task.Run(() => Build(progress, cancellationToken), cancellationToken);

	private static Version? ReadProductVersion(string executablePath)
		=> Version.TryParse(FileVersionInfo.GetVersionInfo(executablePath).ProductVersion, out Version? version) ? version : null;

	private ScriptBuildResult Build(IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		var stopwatch = Stopwatch.StartNew();
		string scriptFolder = GetScriptFolder();
		string outputFolder = Path.Combine(_workspace.EngineFolder, "data");

		bool succeeded;

		try
		{
			succeeded = UsesVersion2Compiler()
				? ScriptCompiler.CompileTR3Version2PlusCore(scriptFolder, outputFolder, _pauseCompiler, _paths, _processRunner, _logger)
				: ScriptCompiler.ClassicCompileCore(scriptFolder, outputFolder, _isTr3, _pauseCompiler, _paths, _processRunner, _logger);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			_logger.LogWarning(exception, "The GameFlow build could not run.");

			return new ScriptBuildResult(false, [new ScriptProblem(null, null, CodeKitSeverity.Error, exception.Message, Source)], stopwatch.Elapsed);
		}

		if (succeeded)
		{
			progress.Report(new ScriptBuildOutputLine(SuccessText));

			return new ScriptBuildResult(true, [], stopwatch.Elapsed);
		}

		progress.Report(new ScriptBuildOutputLine(FailureText, CodeKitSeverity.Error));

		return new ScriptBuildResult(false, [new ScriptProblem(null, null, CodeKitSeverity.Error, "Couldn't compile script.", Source)], stopwatch.Elapsed);
	}

	private bool UsesVersion2Compiler()
	{
		if (!_isTr3 || string.IsNullOrEmpty(_workspace.EngineExecutable))
			return false;

		return UsesVersion2Compiler(_readProductVersion(_workspace.EngineExecutable));
	}

	private string GetScriptFolder()
	{
		LanguageBinding? binding = _workspace.Profile.Languages.FirstOrDefault(candidate => candidate.Language == GameFlowIds.Language);

		return binding is null ? _workspace.ScriptFolder : _workspace.GetBindingRoot(binding);
	}
}
