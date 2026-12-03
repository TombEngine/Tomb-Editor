using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The user file of the studio settings, under the configuration folder of the application (plan T43). One per application.
/// </summary>
/// <param name="filePath">The full path of the file.</param>
/// <param name="logger">The logger.</param>
internal sealed class UserSettingsStore(string filePath, ILogger logger) : WorkbenchSettingsStore(filePath, prepareWrite: null, logger);

/// <summary>
/// The file of the settings that belong to the Windows account (plan phase 10, phase 9 review 9): the agent bridge, which a portable or zipped TombIDE must never carry in. It is in the
/// application data folder of the account, not in the configuration folder of the installation.
/// </summary>
/// <param name="filePath">The full path of the file.</param>
/// <param name="logger">The logger.</param>
internal sealed class AccountSettingsStore(string filePath, ILogger logger) : WorkbenchSettingsStore(filePath, prepareWrite: null, logger);

/// <summary>
/// The project file of the studio settings, <c>.tide\settings.json</c> (plan T43, T46): shareable and hand-edited. One per opened project.
/// </summary>
/// <param name="filePath">The full path of the file.</param>
/// <param name="prepareWrite">Runs before a write, so the state folder exists, is hidden and ignored first.</param>
/// <param name="logger">The logger.</param>
internal sealed class ProjectSettingsStore(string filePath, Func<CancellationToken, Task>? prepareWrite, ILogger logger) : WorkbenchSettingsStore(filePath, prepareWrite, logger);

/// <summary>
/// The account store of an account that has no application data folder: it holds nothing and refuses every write, so what belongs to the account (the agent bridge) stays off and cannot be
/// turned on, instead of landing in the folder of the installation (phase 10 part A review 12).
/// </summary>
internal sealed class UnavailableSettingsStore : ISettingsStore
{
	/// <inheritdoc/>
	public event EventHandler? Changed
	{
		add { }
		remove { }
	}

	/// <inheritdoc/>
	public string FilePath => string.Empty;

	/// <inheritdoc/>
	public IReadOnlyDictionary<string, JsonElement> Values { get; } = new Dictionary<string, JsonElement>();

	/// <inheritdoc/>
	public string? RejectionReason => null;

	/// <inheritdoc/>
	public Task LoadAsync(CancellationToken cancellationToken = default)
		=> Task.CompletedTask;

	/// <inheritdoc/>
	public Task ReloadAsync(CancellationToken cancellationToken = default)
		=> Task.CompletedTask;

	/// <inheritdoc/>
	public Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default)
		=> Task.FromResult(new SettingsWriteResult(SettingsWriteOutcome.ScopeNotAvailable, "This Windows account has no application data folder, so these settings cannot be kept."));

	/// <inheritdoc/>
	public Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
		=> SetValueAsync(string.Empty, null, cancellationToken);
}
