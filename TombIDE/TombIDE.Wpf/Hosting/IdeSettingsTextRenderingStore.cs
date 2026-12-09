using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Settings;
using TombLib.Theming.Wpf;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Keeps the choice "Text rendering" in <see cref="IdeSettings.TextRendering"/>, which is the store of the application (<see cref="AppThemeOptions.TextRendering"/>), by the name of the choice.
/// </summary>
/// <remarks>
/// Like the theme id, the choice is read once at startup and handed in, because the theme is applied before the window and before any synchronization context exist.
/// </remarks>
/// <param name="settings">The settings of the IDE.</param>
/// <param name="initial">The choice that the settings held at startup.</param>
internal sealed class IdeSettingsTextRenderingStore(IIdeSettingsStore settings, TextRenderingChoice initial) : ITextRenderingStore
{
	private TextRenderingChoice _choice = initial;

	/// <summary>
	/// Reads the choice of a settings object, <see cref="TextRenderingChoice.Aliased"/> when the user made none.
	/// </summary>
	/// <param name="loaded">The settings that were read at startup.</param>
	/// <returns>The choice.</returns>
	public static TextRenderingChoice ReadChoice(IdeSettings loaded)
		=> TextRenderingStore.Parse(loaded.TextRendering);

	/// <inheritdoc/>
	public TextRenderingChoice Load()
		=> _choice;

	/// <inheritdoc/>
	public async ValueTask SaveAsync(TextRenderingChoice choice, CancellationToken cancellationToken = default)
	{
		_ = await settings.UpdateAsync(current => current with { TextRendering = choice.ToString() }, cancellationToken).ConfigureAwait(true);

		_choice = choice;
	}
}
