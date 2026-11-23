using System.ComponentModel;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests;

/// <summary>
/// A localization service that answers every key with the key itself, so tests need no language files.
/// </summary>
internal sealed class StubLocalization : ILocalizationService
{
	public string? NamespaceName => null;

	public string? ComponentName => null;

	public ILocalizationService WithKeysFor(INotifyPropertyChanged viewModel)
		=> this;

	public string this[string key]
		=> key;

	public string Format(string key, params object[] args)
		=> string.Format(key, args);
}
