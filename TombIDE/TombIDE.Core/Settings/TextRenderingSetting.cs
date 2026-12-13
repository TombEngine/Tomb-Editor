using NLog;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Settings;

/// <summary>
/// The choice "Text rendering" of the Classic theme, kept in <see cref="IdeSettings.TextRendering"/> by name. It is the one store of the choice: the new shell and the WinForms shell both read and
/// write it, so Classic looks the same in both (decision 171). The type knows only the name, because Core has no UI types; each shell turns the name into its choice.
/// </summary>
/// <remarks>
/// Like the theme id, the name is read once at startup and handed in, because the theme is applied before the window and before any synchronization context exist.
/// </remarks>
public sealed class TextRenderingSetting
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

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

	/// <summary>Gets a value indicating whether the settings hold a choice now, so that a value of the old WinForms configuration is not read again.</summary>
	public bool SettledLegacy { get; private init; }

	/// <summary>
	/// Reads the choice for the startup of the shell, and moves a choice that only the old WinForms configuration holds into the settings, once: when the settings hold none and the old
	/// configuration holds one, the settings take it. Call it before the theme service exists, on the thread that starts the application.
	/// </summary>
	/// <param name="settings">The settings of the IDE.</param>
	/// <param name="legacyName">The name that the old WinForms configuration holds, or <see langword="null"/> or empty when it holds none (the shell that has no old configuration passes none).</param>
	/// <returns>
	/// The setting. When the settings cannot be read or written now, the old name stays in use for this run and <see cref="SettledLegacy"/> is <see langword="false"/>, so that the move is tried again at the next start.
	/// </returns>
	public static TextRenderingSetting ReadAtStartup(IIdeSettingsStore settings, string? legacyName = null)
	{
		try
		{
			string? stored = Task.Run(() => MoveAsync(settings, legacyName)).GetAwaiter().GetResult();

			return new TextRenderingSetting(settings, stored) { SettledLegacy = stored is not null };
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The choice of the text rendering could not be moved into the settings of the IDE now; the old choice stays in use.");

			return new TextRenderingSetting(settings, string.IsNullOrWhiteSpace(legacyName) ? null : legacyName);
		}
	}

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

	// The settings are read when this change has its turn, so a choice that the other shell stored in the meantime is not overwritten.
	private static async Task<string?> MoveAsync(IIdeSettingsStore settings, string? legacyName)
	{
		IdeSettings current = await settings.LoadAsync().ConfigureAwait(false);

		if (current.TextRendering is not null || string.IsNullOrWhiteSpace(legacyName))
			return current.TextRendering;

		IdeSettings updated = await settings.UpdateAsync(latest => latest.TextRendering is null ? latest with { TextRendering = legacyName } : latest).ConfigureAwait(false);

		return updated.TextRendering;
	}
}
