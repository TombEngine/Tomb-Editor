namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The choices about how the IDE starts, which the shell keeps in its own settings and the Options window shows on the page "Startup". The shell gives the studio an implementation; a
/// studio that stands alone has none, and the page is not shown.
/// </summary>
public interface IStartupPreferences
{
	/// <summary>
	/// Gets or sets a value indicating whether the IDE opens the project that was in front when it closed, instead of the start page. A set that cannot be saved is reported by the implementation (the shell logs it and shows it in the status bar) and never throws; the value that is read back is then the old one.
	/// </summary>
	bool OpenLastProjectAtStartup { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether the IDE looks for a newer version of the suite by itself while it runs. The Check for Updates command works whichever it is. A set that cannot be saved is reported as for <see cref="OpenLastProjectAtStartup"/>.
	/// </summary>
	bool CheckForUpdatesAutomatically { get; set; }
}
