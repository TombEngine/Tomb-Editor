using Nickelony.Toolkit.Localization;
using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF.Services;

/// <summary>
/// The localization service of a view model: an adapter over <see cref="AppLocalization"/>, which reads the <see cref="Localizer"/> of the Toolkit.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
	private readonly AppLocalization _localization;

	/// <summary>
	/// Reads the texts of the suite, <see cref="AppLocalization.Instance"/>.
	/// </summary>
	public LocalizationService()
		: this(AppLocalization.Instance) { }

	/// <summary>
	/// Reads the texts of an adapter.
	/// </summary>
	/// <param name="localization">The adapter to read.</param>
	public LocalizationService(AppLocalization localization)
		=> _localization = localization;

	public string? NamespaceName { get; private set; }
	public string? ComponentName { get; private set; }

	public ILocalizationService WithKeysFor(INotifyPropertyChanged viewModel)
	{
		Type viewModelType = viewModel.GetType();

		NamespaceName = viewModelType.Namespace?.Split('.')[0];
		ComponentName = viewModelType.Name.Replace("ViewModel", "");

		return this;
	}

	public string this[string key]
		=> _localization[GetFullKey(key)];

	public bool TryGet(string key, [NotNullWhen(true)] out string? value)
		=> _localization.TryGet(GetFullKey(key), out value);

	// Composite formatting with the current culture, as the service always formatted; the placeholder formatter of the Toolkit reads the culture of the language.
	public string Format(string key, params object[] args)
		=> string.Format(this[key], args);

	private string GetFullKey(string key)
	{
		bool isAbsoluteKey = key.StartsWith('~');

		if (isAbsoluteKey)
			return key.TrimStart('~');

		string fullKey = key;

		if (!string.IsNullOrEmpty(ComponentName))
			fullKey = $"{ComponentName}.{fullKey}";

		if (!string.IsNullOrEmpty(NamespaceName))
			fullKey = $"{NamespaceName}.{fullKey}";

		return fullKey;
	}
}
