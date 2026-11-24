using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The user scope of the settings service as two files (plan phase 10, phase 9 review 9): the settings that the predicate names (the agent bridge) live in the file of the Windows account,
/// and every other setting in the user file of the installation. Whatever the user file of the installation holds for an account setting is ignored, so a portable or zipped TombIDE that
/// arrives with <c>agent.enabled</c> turned on does not turn the bridge on for the account that runs it.
/// </summary>
/// <remarks>
/// <para>
/// A reload, a write and the change notices go to both files; the merged values are rebuilt after any change. Nothing is migrated from the user file of the installation: the agent bridge
/// has not shipped, so no value exists that anybody would expect to keep.
/// </para>
/// </remarks>
internal sealed class AccountRoutedSettingsStore : ISettingsStore, IDisposable
{
	private readonly ISettingsStore _installation;
	private readonly ISettingsStore _account;
	private readonly Func<string, bool> _isAccountSetting;
	private readonly ILogger? _logger;
	private readonly object _gate = new();

	private IReadOnlyDictionary<string, JsonElement>? _values;
	private bool _hasWarnedAboutIgnoredValues;

	/// <summary>
	/// Initializes a new instance of the <see cref="AccountRoutedSettingsStore"/> class.
	/// </summary>
	/// <param name="installation">The user file of the installation.</param>
	/// <param name="account">The file of the Windows account.</param>
	/// <param name="isAccountSetting">Tells whether a setting id belongs to the account file.</param>
	/// <param name="logger">The log that names an account setting that the user file of the installation holds and that is ignored, or <see langword="null"/>.</param>
	public AccountRoutedSettingsStore(ISettingsStore installation, ISettingsStore account, Func<string, bool> isAccountSetting, ILogger? logger = null)
	{
		_installation = installation;
		_account = account;
		_isAccountSetting = isAccountSetting;
		_logger = logger;

		_installation.Changed += HandleStoreChanged;
		_account.Changed += HandleStoreChanged;
	}

	/// <inheritdoc/>
	public event EventHandler? Changed;

	/// <inheritdoc/>
	public string FilePath => _installation.FilePath;

	/// <summary>
	/// Gets the full path of the file of the Windows account.
	/// </summary>
	public string AccountFilePath => _account.FilePath;

	/// <inheritdoc/>
	public IReadOnlyDictionary<string, JsonElement> Values
	{
		get
		{
			lock (_gate)
				return _values ??= Merge();
		}
	}

	/// <inheritdoc/>
	public string? RejectionReason => _installation.RejectionReason ?? _account.RejectionReason;

	/// <inheritdoc/>
	public async Task LoadAsync(CancellationToken cancellationToken = default)
	{
		await _installation.LoadAsync(cancellationToken).ConfigureAwait(false);
		await _account.LoadAsync(cancellationToken).ConfigureAwait(false);

		Invalidate();
	}

	/// <inheritdoc/>
	public async Task ReloadAsync(CancellationToken cancellationToken = default)
	{
		await _installation.ReloadAsync(cancellationToken).ConfigureAwait(false);
		await _account.ReloadAsync(cancellationToken).ConfigureAwait(false);

		Invalidate();
	}

	/// <inheritdoc/>
	public async Task<SettingsWriteResult> SetValueAsync(string id, JsonElement? value, CancellationToken cancellationToken = default)
	{
		SettingsWriteResult result = await (_isAccountSetting(id) ? _account : _installation).SetValueAsync(id, value, cancellationToken).ConfigureAwait(false);

		Invalidate();

		return result;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A batch is written to one file, in one write, so the guarantee of the interface (every value or none) holds. A batch that names settings of both files would be two writes that
	/// could end half done, so it is refused before anything is written; the caller splits it by owner. No batch of the studio mixes the two.
	/// </remarks>
	/// <exception cref="ArgumentException">The batch names settings of the account file and of the installation file.</exception>
	public async Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, JsonElement?>> values, CancellationToken cancellationToken = default)
	{
		string[] forAccount = [.. values.Select(pair => pair.Key).Where(_isAccountSetting)];
		string[] forInstallation = [.. values.Select(pair => pair.Key).Where(id => !_isAccountSetting(id))];

		if (forAccount.Length > 0 && forInstallation.Length > 0)
		{
			throw new ArgumentException(
				$"A batch of settings cannot be written to the account file and to the installation file at once, because the two writes could end half done. Account settings: {string.Join(", ", forAccount)}. Installation settings: {string.Join(", ", forInstallation)}.",
				nameof(values));
		}

		if (values.Count == 0)
			return new SettingsWriteResult(SettingsWriteOutcome.Saved);

		try
		{
			return await (forAccount.Length > 0 ? _account : _installation).SetValuesAsync(values, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			Invalidate();
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_installation.Changed -= HandleStoreChanged;
		_account.Changed -= HandleStoreChanged;
	}

	private Dictionary<string, JsonElement> Merge()
	{
		var merged = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
		var ignored = new List<string>();

		foreach (KeyValuePair<string, JsonElement> pair in _installation.Values)
		{
			if (_isAccountSetting(pair.Key))
				ignored.Add(pair.Key);
			else
				merged[pair.Key] = pair.Value;
		}

		// A person who adds agent.enabled to the file of the installation by hand sees it ignored; the log says why, once.
		if (ignored.Count > 0 && !_hasWarnedAboutIgnoredValues)
		{
			_hasWarnedAboutIgnoredValues = true;
			_logger?.LogWarning("The settings file {File} holds {Settings}, which belong to the Windows account and are ignored there; they are read from {AccountFile} only.", _installation.FilePath, string.Join(", ", ignored.Order(StringComparer.Ordinal)), _account.FilePath);
		}

		foreach (KeyValuePair<string, JsonElement> pair in _account.Values)
		{
			if (_isAccountSetting(pair.Key))
				merged[pair.Key] = pair.Value;
		}

		return merged;
	}

	private void Invalidate()
	{
		lock (_gate)
			_values = null;
	}

	private void HandleStoreChanged(object? sender, EventArgs e)
	{
		Invalidate();
		Changed?.Invoke(this, EventArgs.Empty);
	}
}
