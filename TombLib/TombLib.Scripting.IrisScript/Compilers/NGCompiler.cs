using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Subprocess;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TombLib.Scripting.IO;

namespace TombLib.Scripting.IrisScript.Compilers;

/// <summary>
/// Compiles IrisScript using the external NG compiler.
/// </summary>
public static class NGCompiler
{
	private static readonly IProcessRunner s_processRunner = new ProcessRunner();

	static NGCompiler()
	{
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	}

	/// <summary>
	/// Ensures the libraries required by the NG compiler are registered.
	/// </summary>
	/// <param name="logger">The logger for registration failures, or <see langword="null"/> to log nothing.</param>
	/// <returns><c>true</c> when the required libraries are available; otherwise, <c>false</c>.</returns>
	public static bool AreLibrariesRegistered(ILogger? logger = null)
	{
		return AreLibrariesRegistered(IrisScriptCompilerPaths.Default, s_processRunner, logger);
	}

	internal static bool AreLibrariesRegistered(
		IrisScriptCompilerPaths compilerPaths,
		IProcessRunner processRunner,
		ILogger? logger = null)
	{
		ArgumentNullException.ThrowIfNull(compilerPaths);
		ArgumentNullException.ThrowIfNull(processRunner);

		logger ??= NullLogger.Instance;

		bool requiredFilesExist = File.Exists(compilerPaths.MscomctlSystemFile)
			&& File.Exists(compilerPaths.Richtx32SystemFile)
			&& File.Exists(compilerPaths.PicFormat32SystemFile)
			&& File.Exists(compilerPaths.Comdlg32SystemFile);

		if (!requiredFilesExist)
		{
			try
			{
				var request = new ProcessRunRequest
				{
					FileName = compilerPaths.LibraryRegistrationExecutable,
					UseShellExecute = true
				};

				ProcessRunResult result = processRunner.Run(request);

				if (result.Outcome == ProcessRunOutcome.StartFailed)
				{
					logger.LogWarning(result.Exception, "Failed to register the required libraries.");
					return false;
				}
			}
			catch (Exception exception)
			{
				logger.LogWarning(exception, "Failed to register the required libraries.");
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Compiles the script at the given path with the NG compiler.
	/// </summary>
	/// <param name="projectScriptPath">The path of the project script directory.</param>
	/// <param name="projectEnginePath">The path of the project engine directory.</param>
	/// <param name="newIncludeMethod">Whether the new include merging method is used.</param>
	/// <param name="logger">The logger for recoverable failures, or <see langword="null"/> to log nothing.</param>
	/// <returns><c>true</c> when the compilation produced a data file.</returns>
	public static bool Compile(string projectScriptPath, string projectEnginePath, bool newIncludeMethod = false, ILogger? logger = null)
	{
		ThrowIfLibrariesNotRegistered(AreLibrariesRegistered(logger));

		return CompileCore(projectScriptPath, projectEnginePath, newIncludeMethod, IrisScriptCompilerPaths.Default, s_processRunner, logger);
	}

	internal static bool CompileCore(
		string projectScriptPath,
		string projectEnginePath,
		bool newIncludeMethod,
		IrisScriptCompilerPaths compilerPaths,
		IProcessRunner processRunner,
		ILogger? logger = null)
	{
		ArgumentNullException.ThrowIfNull(compilerPaths);
		ArgumentNullException.ThrowIfNull(processRunner);

		// NG Center reads the folder it compiles in from its settings file, which holds the path of the machine that made it until this writes the path of this install.
		NgCenterSetup.Apply(compilerPaths);

		CopyFilesToVGEScriptDirectory(projectScriptPath, compilerPaths.VGEScriptDirectory);

		if (newIncludeMethod)
			MergeIncludes(compilerPaths, logger ?? NullLogger.Instance);

		File.Delete(Path.Combine(compilerPaths.VGEDirectory, "LastCompilerLog.txt"));
		File.Delete(Path.Combine(compilerPaths.VGEDirectory, "Script.dat"));
		File.Delete(Path.Combine(compilerPaths.VGEDirectory, "English.dat"));

		var request = new ProcessRunRequest
		{
			FileName = compilerPaths.NGCExecutable,
			RawArguments = $"\"{compilerPaths.VGEScriptDirectory}\\Script.txt\" -Log -NoMsgBox -NoWait -Concise",
			UseShellExecute = true
		};

		ProcessRunResult result = processRunner.Run(request);

		if (result.Outcome == ProcessRunOutcome.StartFailed)
			throw new InvalidOperationException($"Failed to start the NG compiler '{request.FileName}': {result.Exception?.Message}", result.Exception);

		FixLogs(projectEnginePath, compilerPaths, out bool containsError);
		CopyCompiledFilesToProject(projectEnginePath, compilerPaths);

		return !containsError && File.Exists(Path.Combine(compilerPaths.VGEDirectory, "Script.dat"));
	}

	private static void CopyFilesToVGEScriptDirectory(string projectScriptPath, string vgeScriptPath)
		=> ScriptDirectoryCopier.CopyScriptDirectory(projectScriptPath, vgeScriptPath, clearTarget: true, CompilerFileCopy.CopyTextFormatted);

	/// <summary>
	/// Throws when the libraries required by the NG compiler are not registered.
	/// </summary>
	/// <param name="librariesRegistered">Whether the required libraries are registered.</param>
	/// <exception cref="InvalidOperationException">The required libraries are not registered.</exception>
	internal static void ThrowIfLibrariesNotRegistered(bool librariesRegistered)
	{
		if (!librariesRegistered)
			throw new InvalidOperationException("The required libraries are not registered.");
	}

	private static void MergeIncludes(IrisScriptCompilerPaths compilerPaths, ILogger logger)
	{
		string vgeScriptFilePath = Path.Combine(compilerPaths.VGEScriptDirectory, "Script.txt");

		// The staged copies are Windows-1252, so the merge reads and writes them as Windows-1252.
		string[] lines = File.ReadAllLines(vgeScriptFilePath, ScriptEncodings.Windows1252);

		// The visited set tracks the include path currently being expanded so recursive
		// includes cannot loop. It is scoped to this merge call rather than stored statically.
		var visitedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { vgeScriptFilePath };
		lines = ReplaceIncludesWithFileContents(lines, visitedFiles, compilerPaths.VGEScriptDirectory, logger);

		string newFileContent = string.Join(Environment.NewLine, lines);
		File.WriteAllText(vgeScriptFilePath, newFileContent, ScriptEncodings.Windows1252);
	}

	/// <summary>
	/// Recursively expands <c>#include</c> directives in the given lines, resolving relative
	/// include paths against <paramref name="includeBaseDirectory"/> and guarding against include
	/// cycles through the visited set.
	/// </summary>
	/// <returns>The lines with all include directives replaced by their file contents.</returns>
	internal static string[] ReplaceIncludesWithFileContents(
		string[] lines,
		HashSet<string> visitedFiles,
		string includeBaseDirectory,
		ILogger? logger = null)
	{
		logger ??= NullLogger.Instance;

		var newLines = new List<string>();

		foreach (string line in lines)
		{
			if (line.TrimStart().StartsWith("#include", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					string partialIncludePath = line.Split('"')[1].Trim();
					string includedFilePath = Path.Combine(includeBaseDirectory, partialIncludePath);

					if (File.Exists(includedFilePath) && visitedFiles.Add(includedFilePath))
					{
						newLines.Add("; // // // // <" + partialIncludePath.ToUpper() + "> // // // //");

						string[] includeLines = File.ReadAllLines(includedFilePath, ScriptEncodings.Windows1252);
						includeLines = ReplaceIncludesWithFileContents(includeLines, visitedFiles, includeBaseDirectory, logger);

						newLines.AddRange(includeLines);

						newLines.Add("; // // // // </" + partialIncludePath.ToUpper() + "> // // // //");

						visitedFiles.Remove(includedFilePath);
					}

					continue;
				}
				catch (Exception exception)
				{
					logger.LogWarning(exception, "Failed to merge include line '{Line}'.", line);
				}
			}

			newLines.Add(line);
		}

		return newLines.ToArray();
	}

	private static void FixLogs(string projectEnginePath, IrisScriptCompilerPaths compilerPaths, out bool containsError)
	{
		string logFilePath = Path.Combine(compilerPaths.VGEDirectory, "LastCompilerLog.txt");
		string? newFileContent = FixLogFile(logFilePath, projectEnginePath, compilerPaths.VGEDirectory);

		if (newFileContent is null)
		{
			containsError = false;
			return;
		}

		containsError = newFileContent.Contains("ERROR:");
	}

	internal static string? FixLogFile(string logFilePath, string projectEnginePath, string vgeDirectory)
	{
		if (!File.Exists(logFilePath))
			return null;

		// Replace the VGE paths in the log file with the current project ones
		string newFileContent = File.ReadAllText(logFilePath, Encoding.GetEncoding(1252))
			.Replace(vgeDirectory, projectEnginePath)
			.Replace("ERROR: unknonw ", "ERROR: unknown ");

		File.WriteAllText(logFilePath, newFileContent);
		return newFileContent;
	}

	private static void CopyCompiledFilesToProject(string projectEnginePath, IrisScriptCompilerPaths compilerPaths)
	{
		// Copy the compiled files from the Virtual Game Engine folder to the current project folder
		string compiledScriptFilePath = Path.Combine(compilerPaths.VGEDirectory, "Script.dat");
		string compiledEnglishFilePath = Path.Combine(compilerPaths.VGEDirectory, "English.dat");

		if (File.Exists(compiledScriptFilePath))
			File.Copy(compiledScriptFilePath, Path.Combine(projectEnginePath, "Script.dat"), true);

		if (File.Exists(compiledEnglishFilePath))
			File.Copy(compiledEnglishFilePath, Path.Combine(projectEnginePath, "English.dat"), true);
	}
}
