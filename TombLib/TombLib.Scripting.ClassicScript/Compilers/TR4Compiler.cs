using Nickelony.Toolkit.Subprocess;
using System;
using System.IO;
using System.Text;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.ClassicScript.Compilers;

/// <summary>
/// Compiles ClassicScript using the external TR4 compiler.
/// </summary>
public static class TR4Compiler
{
	private static readonly IProcessRunner s_processRunner = new ProcessRunner();
	/// <summary>
	/// Throws when the TR4 script compiler directory contains a character that is invalid for
	/// the DOSBox mount command.
	/// </summary>
	/// <param name="compilerDirectory">The path to the TR4 script compiler directory.</param>
	/// <exception cref="ArgumentException">The path contains an invalid path character.</exception>
	internal static void ThrowIfInvalidCompilerPath(string compilerDirectory)
	{
		if (compilerDirectory.Contains('\''))
			throw new ArgumentException(
				"The path to the TR4 script compiler contains an invalid path character. " +
				$"' is not a valid path character for this operation: '{compilerDirectory}'.",
				nameof(compilerDirectory));
	}

	/// <summary>
	/// Compiles the script at the given path with the TR4 compiler.
	/// </summary>
	/// <param name="projectScriptPath">The path of the project script directory.</param>
	/// <param name="projectEnginePath">The path of the project engine directory.</param>
	/// <returns>The compiler log content.</returns>
	public static string Compile(string projectScriptPath, string projectEnginePath)
	{
		return CompileCore(projectScriptPath, projectEnginePath, ClassicScriptCompilerPaths.Default, s_processRunner);
	}

	internal static string CompileCore(
		string projectScriptPath,
		string projectEnginePath,
		ClassicScriptCompilerPaths compilerPaths,
		IProcessRunner processRunner)
		=> Run(projectScriptPath, projectEnginePath, compilerPaths, processRunner).Log;

	/// <summary>
	/// Compiles the script and reports whether this run produced a <c>Script.dat</c>.
	/// </summary>
	/// <returns>
	/// The compiler log, and whether the compiler wrote a <c>Script.dat</c> during this run, which was then copied to the engine
	/// directory. The staging <c>Script.dat</c> is deleted before the run, so a file from an earlier build never counts.
	/// </returns>
	internal static Tr4CompileResult Run(
		string projectScriptPath,
		string projectEnginePath,
		ClassicScriptCompilerPaths compilerPaths,
		IProcessRunner processRunner)
	{
		ArgumentNullException.ThrowIfNull(compilerPaths);
		ArgumentNullException.ThrowIfNull(processRunner);

		ThrowIfInvalidCompilerPath(compilerPaths.TR4ScriptCompilerDirectory);

		// The copy is inside the try, so a failed copy (for example a character that Windows-1252 lacks) never leaves a partial
		// copy in the program-wide compiler folder.
		try
		{
			ScriptDirectoryCopier.CopyScriptDirectory(projectScriptPath, compilerPaths.TR4ScriptCompilerDirectory, clearTarget: false, CompilerFileCopy.CopyTextFormatted);
			File.Delete(Path.Combine(compilerPaths.TR4ScriptCompilerDirectory, "logs.txt"));
			File.Delete(Path.Combine(compilerPaths.TR4ScriptCompilerDirectory, "Script.dat"));
			File.Delete(Path.Combine(compilerPaths.TR4ScriptCompilerDirectory, "English.dat"));

			var request = new ProcessRunRequest
			{
				FileName = compilerPaths.DOSBoxExecutable,
				WorkingDirectory = compilerPaths.DOSDirectory,
				RawArguments =
					$"-c \"mount C '{compilerPaths.TR4ScriptCompilerDirectory}'\" " +
					"-c \"C:\" " +
					"-c \"script script.txt >> logs.txt\" " +
					"-c \"exit\" " +
					"-noconsole",
				UseShellExecute = true
			};

			ProcessRunResult result = processRunner.Run(request);

			if (result.Outcome == ProcessRunOutcome.StartFailed)
				throw new InvalidOperationException($"Failed to start DOSBox '{request.FileName}': {result.Exception?.Message}", result.Exception);

			string logFilePath = Path.Combine(compilerPaths.TR4ScriptCompilerDirectory, "logs.txt");
			string logFileContent = File.ReadAllText(logFilePath, Encoding.GetEncoding(1252));

			string compiledScriptFilePath = Path.Combine(compilerPaths.TR4ScriptCompilerDirectory, "Script.dat");
			string compiledEnglishFilePath = Path.Combine(compilerPaths.TR4ScriptCompilerDirectory, "English.dat");

			bool scriptDatProduced = File.Exists(compiledScriptFilePath);

			if (scriptDatProduced)
				File.Copy(compiledScriptFilePath, Path.Combine(projectEnginePath, "Script.dat"), true);

			if (File.Exists(compiledEnglishFilePath))
				File.Copy(compiledEnglishFilePath, Path.Combine(projectEnginePath, "English.dat"), true);

			return new Tr4CompileResult(logFileContent, scriptDatProduced);
		}
		finally
		{
			ScriptDirectoryCopier.ClearDirectoryExcept(
				compilerPaths.TR4ScriptCompilerDirectory,
				name => name.Equals("SCRIPT.EXE", StringComparison.OrdinalIgnoreCase)
					|| name.Equals("DOS4GW.EXE", StringComparison.OrdinalIgnoreCase));
		}
	}
}

/// <summary>
/// The outcome of one TR4 compiler run.
/// </summary>
/// <param name="Log">The compiler log.</param>
/// <param name="ScriptDatProduced">Whether the compiler wrote a <c>Script.dat</c> during this run.</param>
internal readonly record struct Tr4CompileResult(string Log, bool ScriptDatProduced);
