using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Subprocess;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.GameFlowScript.Compilers;

/// <summary>
/// Compiles GameFlow scripts by driving the external GameFlow compiler.
/// </summary>
public static class ScriptCompiler
{
	private const int ProcessTimeoutMilliseconds = 300000;
	private const int CompilerEndPollMilliseconds = 50;

	// The batch writes this file when the compiler has ended and only the pause of the window is left.
	private const string CompilerEndedFileName = "compile.done";
	private const string PauseBatchContent = "@echo done>" + CompilerEndedFileName + "\n@pause";

	private static readonly IProcessRunner s_processRunner = new ProcessRunner();

	/// <summary>
	/// Compiles a classic GameFlow script and copies the resulting data file to the output directory.
	/// </summary>
	/// <param name="inputDirectory">The directory that contains the script files.</param>
	/// <param name="outputDirectory">The directory that receives the compiled data file.</param>
	/// <param name="isTR3">Whether the script targets Tomb Raider 3.</param>
	/// <param name="pause">Whether the compiler batch should pause when it finishes.</param>
	/// <param name="logger">The logger for a compiler that cannot start, or <see langword="null"/> to log nothing.</param>
	/// <returns><c>true</c> if the compiled data file was produced and copied; otherwise, <c>false</c>.</returns>
	public static bool ClassicCompile(string inputDirectory, string outputDirectory, bool isTR3, bool pause = true, ILogger? logger = null)
	{
		return ClassicCompileCore(inputDirectory, outputDirectory, isTR3, pause, GameFlowCompilerPaths.Default, s_processRunner, logger);
	}

	internal static bool ClassicCompileCore(
		string inputDirectory,
		string outputDirectory,
		bool isTR3,
		bool pause,
		GameFlowCompilerPaths compilerPaths,
		IProcessRunner processRunner,
		ILogger? logger = null,
		CancellationToken cancellationToken = default)
	{
		return RunCompileWorkflow(
			inputDirectory,
			outputDirectory,
			compilerPaths.GameFlow2Directory,
			BuildClassicBatchContent(isTR3, pause),
			"tombpc.dat",
			"gameFlow.exe",
			pause,
			processRunner,
			logger,
			cancellationToken);
	}

	/// <summary>
	/// Compiles a TR3 version 2+ GameFlow script and copies the resulting data file to the output directory.
	/// </summary>
	/// <param name="inputDirectory">The directory that contains the script files.</param>
	/// <param name="outputDirectory">The directory that receives the compiled data file.</param>
	/// <param name="pause">Whether the compiler batch should pause when it finishes.</param>
	/// <param name="logger">The logger for a compiler that cannot start, or <see langword="null"/> to log nothing.</param>
	/// <returns><c>true</c> if the compiled data file was produced and copied; otherwise, <c>false</c>.</returns>
	public static bool CompileTR3Version2Plus(string inputDirectory, string outputDirectory, bool pause = true, ILogger? logger = null)
	{
		return CompileTR3Version2PlusCore(inputDirectory, outputDirectory, pause, GameFlowCompilerPaths.Default, s_processRunner, logger);
	}

	internal static bool CompileTR3Version2PlusCore(
		string inputDirectory,
		string outputDirectory,
		bool pause,
		GameFlowCompilerPaths compilerPaths,
		IProcessRunner processRunner,
		ILogger? logger = null,
		CancellationToken cancellationToken = default)
	{
		return RunCompileWorkflow(
			inputDirectory,
			outputDirectory,
			compilerPaths.GameFlow3Directory,
			BuildTR3Version2PlusBatchContent(pause),
			"Script.dat",
			"TRGameFlow.exe",
			pause,
			processRunner,
			logger,
			cancellationToken);
	}

	/// <summary>
	/// Builds the compiler batch content for a classic GameFlow compile.
	/// </summary>
	/// <param name="isTR3">Whether the script targets Tomb Raider 3.</param>
	/// <param name="pause">Whether the batch should pause when it finishes.</param>
	/// <returns>The batch file content.</returns>
	internal static string BuildClassicBatchContent(bool isTR3, bool pause)
		=> "gameflow -Game " + (isTR3 ? 3 : 2) + "\n" + (pause ? PauseBatchContent : string.Empty);

	/// <summary>
	/// Builds the compiler batch content for a TR3 version 2+ compile.
	/// </summary>
	/// <param name="pause">Whether the batch should pause when it finishes.</param>
	/// <returns>The batch file content.</returns>
	internal static string BuildTR3Version2PlusBatchContent(bool pause)
		=> "TRGameFlow Script.txt\n" + (pause ? PauseBatchContent : string.Empty);

	/// <summary>
	/// Detects and copies the compiled data file into the output directory.
	/// </summary>
	/// <param name="gameflowDirectory">The directory that contains the compiled data file.</param>
	/// <param name="outputDirectory">The directory that receives the copied data file.</param>
	/// <param name="compiledScriptFileName">The name of the compiled data file.</param>
	/// <returns><c>true</c> when the compiled data file existed and was copied; otherwise, <c>false</c>.</returns>
	internal static bool FinalizeCompileResult(string gameflowDirectory, string outputDirectory, string compiledScriptFileName)
	{
		string compiledScriptFilePath = Path.Combine(gameflowDirectory, compiledScriptFileName);

		if (!File.Exists(compiledScriptFilePath))
			return false;

		File.Copy(compiledScriptFilePath, Path.Combine(outputDirectory, "tombpc.dat"), true);
		return true;
	}

	/// <summary>
	/// Runs the full compile workflow: copies the script directory, writes and starts the compiler
	/// batch, waits for the compiler (bounding non-paused runs by a timeout), and finalizes the
	/// compiled data file. A paused run finalizes it as soon as the compiler has ended, so the game
	/// starts with the new script while the window still waits, and closing the IDE loses nothing.
	/// </summary>
	/// <param name="inputDirectory">The directory that contains the script files.</param>
	/// <param name="outputDirectory">The directory that receives the compiled data file.</param>
	/// <param name="gameflowDirectory">The staging directory that hosts the compiler batch.</param>
	/// <param name="batchFileContent">The compiler batch content to write.</param>
	/// <param name="compiledScriptFileName">The name of the compiled data file.</param>
	/// <param name="keptExecutableName">The executable name preserved when the staging directory is cleaned.</param>
	/// <param name="pause">Whether the compiler batch should pause when it finishes.</param>
	/// <param name="processRunner">The process runner used to start the compiler batch.</param>
	/// <param name="logger">The logger for a compiler that cannot start, or <see langword="null"/> to log nothing.</param>
	/// <param name="cancellationToken">A token that ends the compiler, its window included.</param>
	/// <returns><c>true</c> when the compiled data file was produced and copied; otherwise, <c>false</c>.</returns>
	internal static bool RunCompileWorkflow(
		string inputDirectory,
		string outputDirectory,
		string gameflowDirectory,
		string batchFileContent,
		string compiledScriptFileName,
		string keptExecutableName,
		bool pause,
		IProcessRunner processRunner,
		ILogger? logger = null,
		CancellationToken cancellationToken = default)
	{
		ScriptDirectoryCopier.CopyScriptDirectory(inputDirectory, gameflowDirectory, clearTarget: false);

		string batchFilePath = Path.Combine(gameflowDirectory, "compile.bat");
		File.WriteAllText(batchFilePath, batchFileContent);
		File.Delete(Path.Combine(gameflowDirectory, compiledScriptFileName));

		string compilerEndedFilePath = Path.Combine(gameflowDirectory, CompilerEndedFileName);
		File.Delete(compilerEndedFilePath);

		// In interactive (paused) mode the batch waits for the user to dismiss the compiler
		// window, so it runs to completion; otherwise a runaway compiler is bounded by a
		// timeout and the runner kills the whole process tree so no child compiler keeps running.
		var request = new ProcessRunRequest
		{
			FileName = batchFilePath,
			WorkingDirectory = gameflowDirectory,
			UseShellExecute = true,
			Timeout = pause ? null : TimeSpan.FromMilliseconds(ProcessTimeoutMilliseconds)
		};

		using var windowClosed = new ManualResetEventSlim();

		Task<bool?> finalizing = pause
			? Task.Run(() => FinalizeWhenCompilerEnded(compilerEndedFilePath, () => FinalizeCompileResult(gameflowDirectory, outputDirectory, compiledScriptFileName), windowClosed))
			: Task.FromResult<bool?>(null);

		try
		{
			ProcessRunResult result;

			try
			{
				result = processRunner.Run(request, cancellationToken);
			}
			finally
			{
				windowClosed.Set();
				_ = Task.WaitAny(finalizing);
			}

			if (result.Outcome == ProcessRunOutcome.StartFailed)
			{
				(logger ?? NullLogger.Instance).LogError(result.Exception, "Failed to start the script compiler '{BatchFile}'.", batchFilePath);
				return false;
			}

			// What the compiler left is decided already when it ended before its window. A copy that failed throws here.
			if (finalizing.GetAwaiter().GetResult() is { } finalized)
				return finalized;

			// Any outcome other than an exit (timeout, cancellation, unobserved exit) fails the compile.
			if (result.Outcome != ProcessRunOutcome.Exited)
				return false;

			return FinalizeCompileResult(gameflowDirectory, outputDirectory, compiledScriptFileName);
		}
		finally
		{
			ScriptDirectoryCopier.ClearDirectoryExcept(gameflowDirectory, name => name.Equals(keptExecutableName, StringComparison.OrdinalIgnoreCase));
		}
	}

	// Finalizes once the compiler has ended. Returns null when the window was closed before that, so the caller decides by the way the process ended.
	private static bool? FinalizeWhenCompilerEnded(string compilerEndedFilePath, Func<bool> finalize, ManualResetEventSlim windowClosed)
	{
		while (!File.Exists(compilerEndedFilePath))
		{
			if (windowClosed.Wait(CompilerEndPollMilliseconds) && !File.Exists(compilerEndedFilePath))
				return null;
		}

		return finalize();
	}
}
