using System.Diagnostics.CodeAnalysis;
using TombIDE.Presentation.Localization;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The texts of the view models (<see cref="ILocalizer"/>) over the localization service of TombLib.WPF: a key such as <c>Shell.Title</c> is the key <c>Shell.Title</c> of
/// <c>TombIDE.json</c>, the file that the other parts of the IDE read their texts from.
/// </summary>
public sealed class WpfLocalizer : ILocalizer
{
	private const string FilePrefix = "~TombIDE.";

	private readonly ILocalizationService _localization;

	/// <summary>
	/// Creates the localizer.
	/// </summary>
	/// <param name="localization">The localization service.</param>
	public WpfLocalizer(ILocalizationService localization)
		=> _localization = localization;

	/// <inheritdoc/>
	public string this[string key]
		=> _localization[FilePrefix + key];

	/// <inheritdoc/>
	public bool TryGet(string key, [NotNullWhen(true)] out string? value)
		=> _localization.TryGet(FilePrefix + key, out value);

	/// <inheritdoc/>
	public string Format(string key, params object[] args)
		=> _localization.Format(FilePrefix + key, args);
}
