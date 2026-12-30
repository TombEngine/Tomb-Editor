using System;
using System.IO;
using System.Threading.Tasks;

namespace TombIDE.Core.Settings;

/// <summary>
/// Reads and changes the settings of the IDE at once, for code that cannot await: the start before the window is up, its end, and a property of a page. The file is small.
/// </summary>
/// <remarks>The work runs on the thread pool, so a thread that owns a window cannot wait for a continuation that needs that same thread.</remarks>
public static class IdeSettingsStoreExtensions
{
	/// <summary>
	/// Reads the settings and waits for them.
	/// </summary>
	/// <param name="store">The store of the settings.</param>
	/// <returns>The settings, which are the defaults when the file cannot be read (<see cref="IIdeSettingsStore.LoadAsync"/>).</returns>
	public static IdeSettings Read(this IIdeSettingsStore store)
		=> Task.Run(() => store.LoadAsync()).GetAwaiter().GetResult();

	/// <summary>
	/// Changes the settings and waits until they are written.
	/// </summary>
	/// <param name="store">The store of the settings.</param>
	/// <param name="change">Makes the new settings from the ones that the file holds.</param>
	/// <returns>The settings that the file holds now.</returns>
	/// <exception cref="IOException">The file cannot be read or written now.</exception>
	/// <exception cref="UnauthorizedAccessException">Access to the file is denied.</exception>
	public static IdeSettings Update(this IIdeSettingsStore store, Func<IdeSettings, IdeSettings> change)
		=> Task.Run(() => store.UpdateAsync(change)).GetAwaiter().GetResult();
}
