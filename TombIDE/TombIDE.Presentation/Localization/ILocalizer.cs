using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Presentation.Localization;

/// <summary>
/// The texts of the interface, as the view models of the new TombIDE read them. A key names a section of <c>TombIDE.json</c> and a text in it (<c>Shell.CloseProjects.Title</c>),
/// so a view model never needs to know which file or language the text comes from.
/// </summary>
/// <remarks>
/// The WPF layer implements it over <c>ILocalizationService</c> of TombLib.WPF, which this project cannot reference (it has no WPF types). The views read the same keys through
/// <c>LocalizeExtension</c>.
/// </remarks>
public interface ILocalizer
{
	/// <summary>
	/// Gets the text of a key.
	/// </summary>
	/// <param name="key">The key, relative to the root of <c>TombIDE.json</c>: <c>Section.Key</c>.</param>
	/// <returns>The text, or the last part of the key when the language files have none (the behaviour of the localizer of TombLib.WPF).</returns>
	string this[string key] { get; }

	/// <summary>
	/// Gets the text of a key, telling a missing key from a found one.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <param name="value">The text, when the key exists.</param>
	/// <returns><see langword="true"/> when the key exists.</returns>
	bool TryGet(string key, [NotNullWhen(true)] out string? value);

	/// <summary>
	/// Gets the text of a key and formats it.
	/// </summary>
	/// <param name="key">The key.</param>
	/// <param name="args">The values for the placeholders of the text.</param>
	/// <returns>The formatted text.</returns>
	string Format(string key, params object[] args);
}
