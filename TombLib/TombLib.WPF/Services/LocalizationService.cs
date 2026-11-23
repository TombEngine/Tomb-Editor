using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF.Services;

public sealed class LocalizationService : ILocalizationService
{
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
		=> Localizer.Instance[GetFullKey(key)];

	public bool TryGet(string key, [NotNullWhen(true)] out string? value)
		=> Localizer.Instance.TryGet(GetFullKey(key), out value);

	public string Format(string key, params object[] args)
		=> string.Format(this[key], args);

	private string GetFullKey(string key)
	{
		bool isAbsoluteKey = key.StartsWith('~');

		if (isAbsoluteKey)
			key = key.TrimStart('~');

		string fullKey = key;

		if (!string.IsNullOrEmpty(ComponentName))
			fullKey = $"{ComponentName}.{fullKey}";

		if (!string.IsNullOrEmpty(NamespaceName))
			fullKey = $"{NamespaceName}.{fullKey}";

		return fullKey;
	}
}
