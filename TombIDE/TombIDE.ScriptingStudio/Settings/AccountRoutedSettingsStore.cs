using System;
using System.Collections.Generic;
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
	private readonly object _gate = new();

	private IReadOnlyDictionary<string, JsonElement>? _values;

	/// <summary>
	/// Initializes a new instance of the <see cref="AccountRoutedSettingsStore"/> class.
	/// </summary>
	/// <param name="installation">The user file of the installation.</param>
	/// <param name="account">The file of the Windows account.</param>
	/// <param name="isAccountSetting">Tells whether a setting id belongs to the account file.</param>
	public AccountRoutedSettingsStore(ISettingsStore installation, ISettingsStore account, Func<string, bool> isAccountSetting)
	{
		_installation = installation;
		_account = account;
		_isAccountSetting = isAccountSetting;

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
	public void Dispose()
	{
		_installation.Changed -= HandleStoreChanged;
		_account.Changed -= HandleStoreChanged;
	}

	private Dictionary<string, JsonElement> Merge()
	{
		var merged = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

		foreach (KeyValuePair<string, JsonElement> pair in _installation.Values)
		{
			if (!_isAccountSetting(pair.Key))
				merged[pair.Key] = pair.Value;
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
