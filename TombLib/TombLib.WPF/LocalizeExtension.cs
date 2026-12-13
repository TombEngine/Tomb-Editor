using Nickelony.Toolkit.Localization.Wpf;
using System;
using System.Windows.Markup;
using System.Xaml;

namespace TombLib.WPF;

/// <summary>
/// The <c>Localize</c> markup extension of the suite: it binds a property to the string of a key through the <c>Localize</c> extension of the Toolkit,
/// over <see cref="AppLocalization.Instance"/>, and refreshes when the language changes.
/// </summary>
/// <remarks>
/// A key without <c>~</c> is scoped by the root object of the XAML file, as <c>{first namespace segment}.{class name}.{key}</c>, and the class name
/// then drops one suffix as <see cref="AppLocalization.ResolveKey"/> does. A key that starts with <c>~</c> is absolute.
/// </remarks>
public sealed class LocalizeExtension : MarkupExtension
{
	/// <summary>
	/// Initializes a new instance of the <see cref="LocalizeExtension"/> class.
	/// </summary>
	/// <param name="key">The localization key.</param>
	public LocalizeExtension(string key)
		=> Key = key;

	/// <summary>
	/// Gets or sets the localization key: a key inside the scope of the root object, or an absolute key that starts with <c>~</c>.
	/// </summary>
	public string Key { get; set; }

	/// <summary>
	/// Provides the binding of the property to the string.
	/// </summary>
	/// <param name="serviceProvider">The service provider from the markup extension context.</param>
	/// <returns>The value of the binding that the extension of the Toolkit provides.</returns>
	public override object ProvideValue(IServiceProvider serviceProvider)
	{
		AppLocalization localization = AppLocalization.Instance;
		string key = AppLocalization.ResolveKey(ResolveScopedKey(serviceProvider));

		return new Nickelony.Toolkit.Localization.Wpf.LocalizeExtension("~" + key) { Source = localization.Localizer }.ProvideValue(serviceProvider);
	}

	/// <summary>
	/// Returns the key of a string that a type owns, before <see cref="AppLocalization.ResolveKey"/> drops a suffix.
	/// </summary>
	/// <param name="type">The type that owns the string, such as the root of a XAML file.</param>
	/// <param name="key">The key inside the scope of the type, or an absolute key that starts with <c>~</c>.</param>
	/// <returns>The key.</returns>
	public static string ScopeKey(Type type, string key)
	{
		if (key.StartsWith('~'))
			return key.TrimStart('~');

		string keyWithComponent = $"{type.Name}.{key}";
		string? namespaceName = type.Namespace?.Split('.')[0];

		return string.IsNullOrEmpty(namespaceName) ? keyWithComponent : $"{namespaceName}.{keyWithComponent}";
	}

	private string ResolveScopedKey(IServiceProvider serviceProvider)
	{
		if (Key.StartsWith('~'))
			return Key.TrimStart('~');

		return serviceProvider.GetService(typeof(IRootObjectProvider)) is IRootObjectProvider { RootObject: { } root }
			? ScopeKey(root.GetType(), Key)
			: Key;
	}
}
