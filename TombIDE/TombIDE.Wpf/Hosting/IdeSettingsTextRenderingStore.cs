using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Settings;
using TombLib.Theming.Wpf;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// Keeps the choice "Text rendering" in <see cref="IdeSettings.TextRendering"/>, which is the store of the application (<see cref="AppThemeOptions.TextRendering"/>) and the same store that the
/// WinForms shell reads and writes, by the name of the choice.
/// </summary>
/// <remarks>
/// Like the theme id, the choice is read once at startup and handed in (<see cref="TextRenderingSetting.ReadAtStartup"/>), because the theme is applied before the window and before any
/// synchronization context exist.
/// </remarks>
/// <param name="setting">The setting of the IDE that holds the name of the choice.</param>
internal sealed class IdeSettingsTextRenderingStore(TextRenderingSetting setting) : ITextRenderingStore
{
	/// <inheritdoc/>
	public TextRenderingChoice Load()
		=> TextRenderingStore.Parse(setting.Name);

	/// <inheritdoc/>
	public ValueTask SaveAsync(TextRenderingChoice choice, CancellationToken cancellationToken = default)
		=> setting.SaveAsync(choice.ToString(), cancellationToken);
}
