using System;
using System.Diagnostics;
using System.Windows;
using TombIDE.Core.Hosting;
using TombIDE.Presentation.Shell;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The application that hosts the shell (<see cref="IApplicationHost"/>, plan step 4.8): it closes the main window, which the close gate answers, and it remembers the new process
/// that <c>Main</c> starts once everything of this process is released (the windows, the studios, the locks and the log).
/// </summary>
public sealed class WpfApplicationHost : IApplicationHost
{
	private readonly AppEnvironment _environment;

	/// <summary>
	/// Creates the host.
	/// </summary>
	/// <param name="environment">Where this run of the IDE is.</param>
	public WpfApplicationHost(AppEnvironment environment)
		=> _environment = environment;

	/// <summary>Gets how the new process is started, or <see langword="null"/> when no relaunch was asked for.</summary>
	public ProcessStartInfo? PendingRelaunch { get; private set; }

	/// <inheritdoc/>
	public void Exit()
	{
		Application? application = Application.Current;

		if (application is null)
			return;

		_ = application.Dispatcher.InvokeAsync(() => application.MainWindow?.Close());
	}

	/// <inheritdoc/>
	public void RequestRelaunch(string? projectFile)
		=> PendingRelaunch = ApplicationRelaunch.CreateStartInfo(
			_environment.ExecutablePath,
			projectFile,
			Environment.ProcessId,
			ApplicationRelaunch.GetCurrentProcessStartUtc(),
			_environment.ConfigDirectorySwitch);
}
