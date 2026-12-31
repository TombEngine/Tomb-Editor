using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Subprocess;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;
using TombLib.Scripting.GameFlowScript.Compilers;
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
	private const string WaitingText = "Waiting for the GameFlow build of another project. Close its compiler window to go on.";

	private static readonly TimeSpan s_quietWait = TimeSpan.FromSeconds(2);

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
	/// <param name="pauseCompiler">Whether the compiler window waits for the user when it finishes; a build of an agent never waits.</param>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	/// <exception cref="ArgumentException"><paramref name="builder"/> is neither GameFlow builder.</exception>
	public GameFlowBuilder(ScriptWorkspace workspace, ScriptBuilderId builder, bool pauseCompiler = false, ILogger? logger = null)
		: this(workspace, builder, pauseCompiler, new GameFlowCompilerPaths(workspace.Resources.ProgramDirectory), new ProcessRunner(), ReadProductVersion, logger)
	{ }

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
	/// Decides the product version of an executable from what <see cref="FileVersionInfo"/> reports for it.
	/// </summary>
	/// <param name="major">The major part of the product version (<see cref="FileVersionInfo.ProductMajorPart"/>).</param>
	/// <param name="minor">The minor part (<see cref="FileVersionInfo.ProductMinorPart"/>).</param>
	/// <param name="build">The build part (<see cref="FileVersionInfo.ProductBuildPart"/>).</param>
	/// <param name="revision">The private part (<see cref="FileVersionInfo.ProductPrivatePart"/>).</param>
	/// <param name="productVersion">The product version string (<see cref="FileVersionInfo.ProductVersion"/>), or <see langword="null"/>.</param>
	/// <returns>
	/// The numeric parts when they are not all zero, so a format such as <c>2, 0, 0, 0</c> does not matter; <c>0.0</c> when the
	/// executable has no product version at all, as earlier TombIDE releases did; otherwise the string, when it parses.
	/// </returns>
	/// <exception cref="InvalidOperationException">The executable has a product version string that cannot be read.</exception>
	internal static Version DecideProductVersion(int major, int minor, int build, int revision, string? productVersion)
	{
		if (major > 0 || minor > 0 || build > 0 || revision > 0)
			return new Version(major, minor, build, revision);

		if (string.IsNullOrWhiteSpace(productVersion))
			return new Version(0, 0);

		if (Version.TryParse(productVersion, out Version? parsed))
			return parsed;

		throw new InvalidOperationException($"The product version '{productVersion}' of the engine executable could not be read.");
	}

	/// <summary>
	/// Compiles the script on a thread-pool thread.
	/// </summary>
	/// <param name="request">The request.</param>
	/// <param name="progress">Receives the result line of the build, and a line when the build has to wait for the one of another project.</param>
	/// <param name="cancellationToken">A token that cancels the build; a compiler that runs is ended, its window included.</param>
	/// <returns>The outcome of the build; a compiler that fails or cannot run is a failed build with one problem, not an exception.</returns>
	public Task<ScriptBuildResult> BuildAsync(ScriptBuildRequest request, IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
		=> Task.Run(() => Build(_pauseCompiler && request.Trigger != ScriptBuildTrigger.Program, progress, cancellationToken), cancellationToken);

	private static Version? ReadProductVersion(string executablePath)
	{
		FileVersionInfo info = FileVersionInfo.GetVersionInfo(executablePath);

		return DecideProductVersion(info.ProductMajorPart, info.ProductMinorPart, info.ProductBuildPart, info.ProductPrivatePart, info.ProductVersion);
	}

	private ScriptBuildResult Build(bool pauseCompiler, IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		var stopwatch = Stopwatch.StartNew();
		string scriptFolder = _workspace.GetBindingRoot(GameFlowIds.Language);
		string outputFolder = Path.Combine(_workspace.EngineFolder, "data");

		bool succeeded;

		try
		{
			bool usesVersion2 = UsesVersion2Compiler();

			// The compiler works inside one folder of the IDE, shared by every project and every process of the installation: one build runs there at a time.
			using IDisposable turn = EnterFolder(usesVersion2 ? _paths.GameFlow3Directory : _paths.GameFlow2Directory, progress, cancellationToken);

			succeeded = usesVersion2
				? ScriptCompiler.CompileTR3Version2PlusCore(scriptFolder, outputFolder, pauseCompiler, _paths, _processRunner, _logger, cancellationToken)
				: ScriptCompiler.ClassicCompileCore(scriptFolder, outputFolder, _isTr3, pauseCompiler, _paths, _processRunner, _logger, cancellationToken);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			_logger.LogWarning(exception, "The GameFlow build could not run.");

			return new ScriptBuildResult(false, [new ScriptProblem(null, null, CodeKitSeverity.Error, exception.Message, Source)], stopwatch.Elapsed);
		}

		// A newer build took over and owns the output now.
		cancellationToken.ThrowIfCancellationRequested();

		if (succeeded)
		{
			progress.Report(new ScriptBuildOutputLine(SuccessText));

			return new ScriptBuildResult(true, [], stopwatch.Elapsed);
		}

		progress.Report(new ScriptBuildOutputLine(FailureText, CodeKitSeverity.Error));

		return new ScriptBuildResult(false, [new ScriptProblem(null, null, CodeKitSeverity.Error, "Couldn't compile script.", Source)], stopwatch.Elapsed);
	}

	// A build of another project whose compiler window waits for the user keeps the folder until that window is closed, so a longer wait says what it waits for.
	private static IDisposable EnterFolder(string folder, IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
	{
		using var quietWait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		quietWait.CancelAfter(s_quietWait);

		try
		{
			return NgCenterGate.Enter(folder, quietWait.Token);
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			progress.Report(new ScriptBuildOutputLine(WaitingText));
		}

		return NgCenterGate.Enter(folder, cancellationToken);
	}

	private bool UsesVersion2Compiler()
	{
		if (!_isTr3 || string.IsNullOrEmpty(_workspace.EngineExecutable))
			return false;

		return UsesVersion2Compiler(_readProductVersion(_workspace.EngineExecutable));
	}
}
