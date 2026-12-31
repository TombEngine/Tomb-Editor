using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Wpf.Extensions;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Keeps what the user chose about the extensions in the settings of the IDE (<c>IdeSettings.json</c>). The extensions read their options at any time, so the settings are read once and kept.
/// </summary>
/// <param name="settings">The settings of the IDE.</param>
public sealed class TombIdeExtensionSettings(IIdeSettingsStore settings) : IExtensionSettings, IExtensionWindowSettings
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private static readonly IReadOnlyDictionary<string, string> s_nothing = new Dictionary<string, string>();

	// One change after the other, so the settings that are kept are always the newest.
	private readonly SemaphoreSlim _turn = new(1, 1);

	private volatile IdeSettings? _current;

	/// <inheritdoc/>
	public event Action? OptionsChanged;

	/// <inheritdoc/>
	public event Action? HiddenStatusItemsChanged;

	/// <inheritdoc/>
	public IReadOnlyList<string> TurnedOn => Current.ExtensionsTurnedOn ?? [];

	/// <inheritdoc/>
	public IReadOnlyList<string> HiddenStatusItems => Current.ExtensionsHiddenInStatusBar ?? [];

	/// <inheritdoc/>
	public IReadOnlyDictionary<string, string> Options => Current.ExtensionOptions ?? s_nothing;

	/// <inheritdoc/>
	public IReadOnlyDictionary<string, string> Windows => Current.ExtensionWindows ?? s_nothing;

	// The file is small, and the wait has no context to come back to.
	private IdeSettings Current => _current ??= Task.Run(() => settings.LoadAsync()).GetAwaiter().GetResult();

	/// <inheritdoc/>
	/// <remarks>Nobody waits for this while the IDE starts, so a failure is logged: the extension that failed is then tried again with the next start.</remarks>
	public Task SetTurnedOnAsync(IReadOnlyList<string> ids)
		=> TryUpdateAsync(current => current with { ExtensionsTurnedOn = ids });

	/// <inheritdoc/>
	/// <remarks>Nobody waits for this either: after a failure, which is logged, the item is as it was.</remarks>
	public async Task SetHiddenStatusItemsAsync(IReadOnlyList<string> ids)
	{
		await TryUpdateAsync(current => current with { ExtensionsHiddenInStatusBar = ids }).ConfigureAwait(false);
		HiddenStatusItemsChanged?.Invoke();
	}

	/// <inheritdoc/>
	public void SetWindow(string key, string value)
		=> _ = TryUpdateAsync(current => current with { ExtensionWindows = new Dictionary<string, string>(current.ExtensionWindows ?? s_nothing) { [key] = value } });

	private async Task TryUpdateAsync(Func<IdeSettings, IdeSettings> change)
	{
		try
		{
			await UpdateAsync(change).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The choice of the extensions could not be saved.");
		}
	}

	/// <inheritdoc/>
	public async Task ChangeOptionsAsync(Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>> change)
	{
		await UpdateAsync(current => current with { ExtensionOptions = change(current.ExtensionOptions ?? s_nothing) }).ConfigureAwait(false);
		OptionsChanged?.Invoke();
	}

	/// <summary>
	/// Stores the switches and the options of the page of the extensions. It is called on the UI thread.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>A task that ends when they are stored.</returns>
	/// <exception cref="IOException">The settings cannot be written now.</exception>
	/// <exception cref="UnauthorizedAccessException">The settings cannot be written.</exception>
	public async Task StoreAsync(ExtensionsViewModel page)
	{
		// The page belongs to the UI thread and the change runs on another one, so the page is read before.
		IdeSettings stored = await settings.LoadAsync().ConfigureAwait(true);
		IReadOnlyList<string> turnedOn = page.GetTurnedOn(stored.ExtensionsTurnedOn ?? []);
		IReadOnlyList<string> hidden = page.GetHiddenStatusItems(stored.ExtensionsHiddenInStatusBar ?? []);
		IReadOnlyList<(string, ExtensionOption, object)> options = page.Options.GetChanges();

		page.Options.ApplyForThisRun();

		await UpdateAsync(current => current with
		{
			ExtensionsTurnedOn = turnedOn,
			ExtensionsHiddenInStatusBar = hidden,
			ExtensionOptions = ExtensionOptionValues.Write(current.ExtensionOptions ?? s_nothing, options)
		}).ConfigureAwait(false);

		OptionsChanged?.Invoke();
		HiddenStatusItemsChanged?.Invoke();
	}

	private async Task UpdateAsync(Func<IdeSettings, IdeSettings> change)
	{
		await _turn.WaitAsync().ConfigureAwait(false);

		try
		{
			_current = await settings.UpdateAsync(change).ConfigureAwait(false);
		}
		finally
		{
			_turn.Release();
		}
	}
}
