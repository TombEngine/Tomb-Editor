using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Settings;
using TombLib.Theming.Wpf;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Keeps the id of the colour theme in <see cref="IdeSettings.ColorTheme"/>, which is the theme store of the application (<see cref="AppThemeOptions.Store"/>).
/// </summary>
/// <remarks>
/// The theme is applied before the window exists and before any synchronization context does, so the id is read once at startup (one small file) and handed in: <see cref="Load"/> is
/// then the id that was read, or the id that the user saved since.
/// </remarks>
/// <param name="settings">The settings of the IDE.</param>
/// <param name="initialId">The id that the settings held at startup, or <see langword="null"/> when none was chosen.</param>
internal sealed class IdeSettingsThemeStore(IIdeSettingsStore settings, string? initialId) : IThemeSelectionStore
{
	private string? _id = initialId;

	/// <summary>
	/// Reads the id of the settings, once, for the startup of the application. Call it before the theme service exists, on the thread that starts the application.
	/// </summary>
	/// <param name="settings">The settings of the IDE.</param>
	/// <returns>The id that the user chose, or <see langword="null"/> when none was.</returns>
	public static string? ReadStoredId(IIdeSettingsStore settings)
		=> Task.Run(() => settings.LoadAsync()).GetAwaiter().GetResult().ColorTheme;

	/// <inheritdoc/>
	public string? Load()
		=> _id;

	/// <inheritdoc/>
	public async ValueTask SaveAsync(string id, CancellationToken cancellationToken = default)
	{
		_ = await settings.UpdateAsync(current => current with { ColorTheme = id }, cancellationToken).ConfigureAwait(true);

		_id = id;
	}
}
