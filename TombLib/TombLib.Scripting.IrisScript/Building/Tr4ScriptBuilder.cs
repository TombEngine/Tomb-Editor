using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Building;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// Builds a TR4 script in process with the TR4 dialect of IrisScript, from the script folder of the project straight into the
/// engine folder.
/// </summary>
/// <remarks>
/// It is <see cref="NgScripterBuilder"/> with the TR4 dialect: the compiler publishes <c>Script.dat</c> and the <c>.dat</c> file
/// of every language itself, replaces the outputs only when the build succeeds, and reports structured problems. It does not run the DOS
/// compiler of TR4 (<c>SCRIPT.EXE</c> in DOSBox).
/// </remarks>
public sealed class Tr4ScriptBuilder : IScriptBuilder
{
	private readonly NgScripterBuilder _builder;

	/// <summary>
	/// Initializes a new instance of the <see cref="Tr4ScriptBuilder"/> class.
	/// </summary>
	/// <param name="workspace">The workspace to build.</param>
	/// <param name="options">The options of the IrisScript binding, or <see langword="null"/> for the defaults; the dialect is TR4 whatever they say.</param>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	public Tr4ScriptBuilder(ScriptWorkspace workspace, IrisScriptOptions? options = null, ILogger? logger = null)
		=> _builder = new NgScripterBuilder(workspace, (options ?? new IrisScriptOptions()) with { Dialect = IrisScriptDialect.Tr4 }, logger);

	/// <summary>
	/// Compiles the script on a thread-pool thread.
	/// </summary>
	/// <param name="request">The request; the builder runs the whole project whatever triggered it.</param>
	/// <param name="progress">Receives the log lines of the compiler as it produces them.</param>
	/// <param name="cancellationToken">A token that cancels the build before the outputs are published.</param>
	/// <returns>The outcome of the build with one problem for each diagnostic of the compiler.</returns>
	/// <exception cref="OperationCanceledException">The build was canceled.</exception>
	public Task<ScriptBuildResult> BuildAsync(ScriptBuildRequest request, IProgress<ScriptBuildOutputLine> progress, CancellationToken cancellationToken)
		=> _builder.BuildAsync(request, progress, cancellationToken);
}
