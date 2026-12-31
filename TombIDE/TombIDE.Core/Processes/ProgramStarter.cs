using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using TombLib.Utils;

namespace TombIDE.Core.Processes;

/// <summary>
/// Starts programs through the shell (<see cref="ShellLauncher"/>): the program has a window of its own and is not waited for. What the shell cannot start is a <see cref="ProcessStartException"/>.
/// </summary>
public sealed class ProgramStarter : IProgramStarter
{
	/// <inheritdoc/>
	public void Start(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
		=> Run(fileName, () => ShellLauncher.Start(fileName, arguments, workingDirectory));

	/// <inheritdoc/>
	public Process? StartAndHold(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
	{
		Process? program = null;

		Run(fileName, () => program = ShellLauncher.StartAndHold(fileName, arguments, workingDirectory));

		return program;
	}

	/// <inheritdoc/>
	public void OpenFolder(string folder)
		=> Run(folder, () => ShellLauncher.Open(folder));

	/// <inheritdoc/>
	public void OpenFile(string path)
		=> Run(path, () => ShellLauncher.Open(path));

	/// <inheritdoc/>
	public void OpenAddress(string address)
		=> Run(address, () => ShellLauncher.Open(address));

	/// <inheritdoc/>
	public void Reveal(string path)
		=> Run(path, () => ShellLauncher.Reveal(path));

	private static void Run(string name, Action start)
	{
		try
		{
			start();
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
		{
			throw new ProcessStartException(name, exception);
		}
	}
}
