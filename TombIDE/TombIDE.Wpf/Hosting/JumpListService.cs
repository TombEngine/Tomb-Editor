using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Shell;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Recents;
using TombIDE.Presentation.Shell;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The jump list of the taskbar button (plan step 4.1): the recent projects by project name. A click starts the executable with the project file, which a running IDE of the same
/// configuration receives through the single instance, and which otherwise starts the IDE on that project.
/// </summary>
/// <remarks>
/// The list follows the list of projects of the start page: it is written when the IDE starts and every time that list changes. What the list holds is chosen by
/// <see cref="JumpListPlanner"/>; this class only gives it to the window system, and a window system that refuses (a jump list that is not available) is logged and ignored.
/// </remarks>
public sealed class JumpListService
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IRecentProjectsStore _recents;
	private readonly AppEnvironment _environment;
	private readonly Localizer _text;
	private readonly ProjectFileReader _reader;

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="recents">The list of projects.</param>
	/// <param name="catalog">The engines that a project can name.</param>
	/// <param name="environment">Where this run of the IDE is.</param>
	/// <param name="text">The texts of the shell.</param>
	public JumpListService(IRecentProjectsStore recents, IEngineCatalog catalog, AppEnvironment environment, Localizer text)
	{
		_recents = recents;
		_environment = environment;
		_text = text;
		_reader = new ProjectFileReader(catalog);
	}

	/// <summary>
	/// Writes the jump list now and again whenever the list of projects changes.
	/// </summary>
	/// <param name="application">The application whose taskbar button has the list.</param>
	public void Follow(Application application)
	{
		_ = UpdateAsync(application);

		_recents.Changed += (_, _) => application.Dispatcher.InvokeAsync(() => UpdateAsync(application));
	}

	private async Task UpdateAsync(Application application)
	{
		try
		{
			IReadOnlyList<RecentProject> recents = await _recents.LoadAsync();
			IReadOnlyList<JumpListEntry> entries = await Task.Run(() => JumpListPlanner.Plan(recents, ReadName));
			var list = new JumpList { ShowFrequentCategory = false, ShowRecentCategory = false };
			string category = _text["TombIDE.Shell.JumpList.Category"];

			foreach (JumpListEntry entry in entries)
			{
				list.JumpItems.Add(new JumpTask
				{
					Title = entry.Title,
					Description = entry.Description,
					CustomCategory = category,
					ApplicationPath = _environment.ExecutablePath,
					WorkingDirectory = _environment.ProgramDirectory,
					IconResourcePath = _environment.ExecutablePath,
					Arguments = BuildArguments(entry.ProjectFile)
				});
			}

			JumpList.SetJumpList(application, list);
		}
		catch (Exception exception) when (exception is COMException or InvalidOperationException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The jump list could not be written.");
		}
	}

	// The arguments of a jump task are one string. The configuration switch comes first so that the new process uses the same configuration, and thus the same running IDE.
	private string BuildArguments(string projectFile)
	{
		string file = Quote(projectFile);

		return _environment.ConfigDirectorySwitch is { } config ? "--config-dir " + Quote(config) + " " + file : file;
	}

	// A backslash before the closing quote would escape it, so the backslashes at the end are doubled.
	private static string Quote(string value)
	{
		int trailing = value.Length - value.TrimEnd('\\').Length;

		return "\"" + value + new string('\\', trailing) + "\"";
	}

	private string? ReadName(string projectFile)
	{
		try
		{
			return _reader.Read(projectFile).Document.Name;
		}
		catch (ProjectFileException)
		{
			return null;
		}
	}
}
