using Nickelony.Toolkit.Subprocess;
using NLog;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.CodeEditors;

/// <summary>
/// Finds and starts Visual Studio Code through <c>cmd.exe</c>, as the old IDE did: <c>code</c> on the path of the system is a batch file, and so is the <c>bin\code</c> file of an installation.
/// </summary>
public sealed class VsCodeLocator : IVsCodeLocator
{
	/// <summary>The name that starts Visual Studio Code when it is on the path of the system.</summary>
	public const string PathName = "code";

	private const string LuaExtension = "sumneko.lua";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IProcessRunner _runner;

	/// <summary>
	/// Creates the locator.
	/// </summary>
	/// <param name="runner">Asks Visual Studio Code, with a bounded wait for its output and a kill of its process tree when the token is canceled.</param>
	public VsCodeLocator(IProcessRunner runner)
		=> _runner = runner;

	/// <summary>
	/// Gets the places that the installers of Visual Studio Code use, for the folders of the user and of the machine.
	/// </summary>
	/// <returns>The paths of the <c>bin\code</c> file, the first that exists wins.</returns>
	public static IReadOnlyList<string> GetKnownLocations()
		=>
		[
			Environment.ExpandEnvironmentVariables(@"%LocalAppData%\Programs\Microsoft VS Code\bin\code"),
			Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Microsoft VS Code\bin\code"),
			Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Microsoft VS Code\bin\code")
		];

	/// <summary>
	/// Gets the path of the file that starts Visual Studio Code from the <c>Code.exe</c> next to it: <c>bin\code</c> in the folder of the program.
	/// </summary>
	/// <param name="codeExePath">The path of <c>Code.exe</c>.</param>
	/// <returns>The path, or <see langword="null"/> when the file is not called <c>Code.exe</c>.</returns>
	public static string? GetStartFile(string codeExePath)
		=> string.Equals(Path.GetFileName(codeExePath), "Code.exe", StringComparison.OrdinalIgnoreCase)
			? Path.Combine(Path.GetDirectoryName(codeExePath) ?? string.Empty, "bin", PathName)
			: null;

	/// <inheritdoc/>
	public async Task<bool> VerifyAsync(string codePath, CancellationToken cancellationToken = default)
	{
		(bool started, string output) = await RunAsync(codePath, "--version", cancellationToken).ConfigureAwait(false);

		return started && !string.IsNullOrWhiteSpace(output);
	}

	/// <inheritdoc/>
	public async Task<string?> FindAsync(CancellationToken cancellationToken = default)
	{
		if (await VerifyAsync(PathName, cancellationToken).ConfigureAwait(false))
			return PathName;

		string? known = GetKnownLocations().FirstOrDefault(File.Exists);

		return known is not null && await VerifyAsync(known, cancellationToken).ConfigureAwait(false) ? known : null;
	}

	/// <inheritdoc/>
	public async Task<string?> FromCodeExecutableAsync(string codeExePath, CancellationToken cancellationToken = default)
	{
		string? startFile = GetStartFile(codeExePath);

		return startFile is not null && File.Exists(startFile) && await VerifyAsync(startFile, cancellationToken).ConfigureAwait(false) ? startFile : null;
	}

	/// <inheritdoc/>
	public async Task<bool> IsLuaExtensionInstalledAsync(string codePath, CancellationToken cancellationToken = default)
	{
		(bool started, string output) = await RunAsync(codePath, "--list-extensions", cancellationToken).ConfigureAwait(false);

		return started
			&& output.Split('\n').Select(static line => line.Trim()).Any(static line => line.Equals(LuaExtension, StringComparison.OrdinalIgnoreCase) || line.Equals("Lua", StringComparison.OrdinalIgnoreCase));
	}

	/// <inheritdoc/>
	public void InstallLuaExtension(string codePath)
		=> StartHidden(codePath, "--install-extension " + LuaExtension);

	/// <inheritdoc/>
	public void OpenFolder(string codePath, string folder)
		=> StartHidden(codePath, "\"" + folder + "\"");

	private static string BuildArguments(string codePath, string codeArguments)
		=> codePath == PathName ? "/c \"" + PathName + " " + codeArguments + "\"" : "/c \"\"" + codePath + "\" " + codeArguments + "\"";

	private static void StartHidden(string codePath, string codeArguments)
		=> Process.Start(new ProcessStartInfo { FileName = "cmd.exe", Arguments = BuildArguments(codePath, codeArguments), UseShellExecute = false, CreateNoWindow = true })?.Dispose();

	private async Task<(bool Started, string Output)> RunAsync(string codePath, string codeArguments, CancellationToken cancellationToken)
	{
		var request = new ProcessRunRequest
		{
			FileName = "cmd.exe",
			RawArguments = BuildArguments(codePath, codeArguments),
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};

		ProcessRunResult result = await _runner.RunAsync(request, cancellationToken).ConfigureAwait(false);

		cancellationToken.ThrowIfCancellationRequested();

		if (result.Outcome == ProcessRunOutcome.StartFailed)
		{
			s_logger.Warn(result.Exception, "Visual Studio Code could not be asked ({0} {1}).", codePath, codeArguments);

			return (false, string.Empty);
		}

		return (true, result.StandardOutput ?? string.Empty);
	}
}
