using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace TombIDE.Core.Processes;

/// <summary>
/// Starts programs with <see cref="Process"/> and the shell: the program has a window of its own and is not waited for.
/// </summary>
public sealed class ProgramStarter : IProgramStarter
{
	/// <inheritdoc/>
	public void Start(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
	{
		var startInfo = new ProcessStartInfo(fileName)
		{
			WorkingDirectory = workingDirectory ?? Path.GetDirectoryName(fileName) ?? string.Empty,
			UseShellExecute = true
		};

		foreach (string argument in arguments)
			startInfo.ArgumentList.Add(argument);

		StartCore(startInfo, fileName);
	}

	/// <inheritdoc/>
	public void OpenFolder(string folder)
		=> StartCore(new ProcessStartInfo(folder) { UseShellExecute = true }, folder);

	/// <inheritdoc/>
	public void OpenAddress(string address)
		=> StartCore(new ProcessStartInfo(address) { UseShellExecute = true }, address);

	private static void StartCore(ProcessStartInfo startInfo, string name)
	{
		try
		{
			using Process? process = Process.Start(startInfo);
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
		{
			throw new ProcessStartException(name, exception);
		}
	}
}
