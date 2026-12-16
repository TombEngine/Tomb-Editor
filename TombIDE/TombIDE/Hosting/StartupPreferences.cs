using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Core.Settings;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Settings;

namespace TombIDE.Hosting;

/// <summary>
/// The startup choices of the shell for the Options window of the studio, kept in the settings of the IDE (<c>IdeSettings.json</c>). The settings file is small, so it is read and written
/// at once, off the thread of the window, while the page waits.
/// </summary>
/// <param name="settings">The settings of the IDE.</param>
/// <param name="status">The status bar, which a setting that could not be saved is reported to.</param>
/// <param name="text">The texts.</param>
public sealed class StartupPreferences(IIdeSettingsStore settings, IShellStatus status, Localizer text) : IStartupPreferences
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	/// <remarks>
	/// A setting that cannot be saved (the settings file is in use, or access is denied) is logged and reported in the status bar; it never throws onto the thread of the window. The page of the
	/// Options window then still shows the change as not applied, because the value that is read back is the old one.
	/// </remarks>
	public bool OpenLastProjectAtStartup
	{
		get => Load().OpenLastProjectAtStartup;
		set => Save(current => current with { OpenLastProjectAtStartup = value });
	}

	/// <inheritdoc/>
	public bool CheckForUpdatesAutomatically
	{
		get => Load().CheckForUpdatesAutomatically;
		set => Save(current => current with { CheckForUpdatesAutomatically = value });
	}

	private IdeSettings Load()
		=> Task.Run(() => settings.LoadAsync()).GetAwaiter().GetResult();

	private void Save(Func<IdeSettings, IdeSettings> change)
	{
		try
		{
			_ = Task.Run(() => settings.UpdateAsync(change)).GetAwaiter().GetResult();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The startup setting could not be saved.");

			status.ReportFailure(text.Format("TombIDE.Shell.Startup.SaveFailed", exception.Message));
		}
	}
}
