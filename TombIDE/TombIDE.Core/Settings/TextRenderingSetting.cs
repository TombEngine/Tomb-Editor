using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Settings;

/// <summary>
/// The choice "Text rendering" of the Classic theme, kept in <see cref="IdeSettings.TextRendering"/> by name. It is the one store of the choice (decision 171). The type knows only the name, because Core has
/// no UI types; the shell turns the name into its choice.
/// </summary>
/// <remarks>
/// Like the theme id, the name is read once at startup (with the other settings) and handed in, because the theme is applied before the window and before any synchronization context exist.
/// </remarks>
public sealed class TextRenderingSetting
{
	private readonly IIdeSettingsStore _settings;

	/// <summary>
	/// Creates the setting from a name that was already read.
	/// </summary>
	/// <param name="settings">The settings of the IDE.</param>
	/// <param name="initialName">The name that the settings held at startup, or <see langword="null"/> when the user never chose.</param>
	public TextRenderingSetting(IIdeSettingsStore settings, string? initialName)
	{
		_settings = settings;
		Name = initialName;
	}

	/// <summary>Gets the name of the choice that is stored (read at startup, or saved since), or <see langword="null"/> when the user never chose; the text is then aliased.</summary>
	public string? Name { get; private set; }

	/// <summary>
	/// Stores the choice.
	/// </summary>
	/// <param name="name">The name of the choice.</param>
	/// <param name="cancellationToken">A token that cancels the wait before the file is written.</param>
	/// <returns>A task that completes once the choice is written.</returns>
	/// <exception cref="IOException">The settings file cannot be read or written now.</exception>
	public async ValueTask SaveAsync(string name, CancellationToken cancellationToken = default)
	{
		_ = await _settings.UpdateAsync(current => current with { TextRendering = name }, cancellationToken).ConfigureAwait(false);

		Name = name;
	}
}
