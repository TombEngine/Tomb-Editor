using System.Threading.Tasks;
using TombIDE.Core.Settings;
using TombIDE.ScriptingStudio.Settings;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The startup choices of the shell for the Options window of the studio, kept in the settings of the IDE (<c>IdeSettings.json</c>). The settings file is small, so it is read and written
/// at once, off the thread of the window, while the page waits.
/// </summary>
/// <param name="settings">The settings of the IDE.</param>
public sealed class StartupPreferences(IIdeSettingsStore settings) : IStartupPreferences
{
	/// <inheritdoc/>
	public bool OpenLastProjectAtStartup
	{
		get => Task.Run(() => settings.LoadAsync()).GetAwaiter().GetResult().OpenLastProjectAtStartup;
		set => _ = Task.Run(() => settings.UpdateAsync(current => current with { OpenLastProjectAtStartup = value })).GetAwaiter().GetResult();
	}
}
