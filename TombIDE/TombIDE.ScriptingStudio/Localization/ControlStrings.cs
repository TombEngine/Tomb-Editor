using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Localization;

/// <summary>
/// Fills the texts of the Nickelony controls and services (the records of labels and messages that their options take) from the string table of the
/// studio (plan T3).
/// </summary>
/// <remarks>
/// <para>
/// A library keeps its texts in an immutable record with English defaults (<c>FileOperationMessages</c>, <c>FindBarLabels</c>, ...). The key of one text is
/// <c>~TombIDE.Controls.&lt;Group&gt;.&lt;Property&gt;</c>, where the group names the record. A text the string table lacks, or that the library refuses (a
/// format with a placeholder past the arguments of its call), keeps the English default, so a translation can start with any subset. A test lists every text
/// of every filled record against the table, so a new library version that adds a text is noticed.
/// </para>
/// <para>
/// A text that holds a count is a <see cref="PluralText"/>. Its key is the key of the property, and the table holds an object of the CLDR forms there
/// (<c>one</c>, <c>few</c>, <c>many</c>, <c>other</c>, ...), so the form <c>other</c> lives at <c>&lt;key&gt;.other</c>. The forms are written in the
/// language of the string table, and that language picks the form of a count. A plural text without the form <c>other</c> keeps the English default.
/// </para>
/// <para>
/// The records are filled by reflection once per record: the setters are the <see langword="init"/> accessors of the library, the same ones a <c>with</c>
/// expression calls. Nothing here is on a hot path.
/// </para>
/// </remarks>
internal sealed class ControlStrings(ILocalizationService localization, ILogger<ControlStrings> logger)
{
	private const string RequiredPluralForm = "other";

	private static readonly MethodInfo s_memberwiseClone = typeof(object).GetMethod(nameof(MemberwiseClone), BindingFlags.Instance | BindingFlags.NonPublic)
		?? throw new InvalidOperationException("MemberwiseClone was not found.");

	/// <summary>
	/// Gets the language tag that the forms of a plural text are written in; defaults to the language of the loaded string table.
	/// </summary>
	public string? LanguageTag { get; init; }

	/// <summary>
	/// Gets the key of a text of a record.
	/// </summary>
	/// <param name="group">The group, the name of the record.</param>
	/// <param name="property">The name of the text.</param>
	/// <returns>The absolute key.</returns>
	public static string KeyOf(string group, string property)
		=> "~TombIDE.Controls." + group + "." + property;

	/// <summary>
	/// Gets the key that a text of a record must have in the string table: the key of the text, or for a plural text the key of its form <c>other</c>,
	/// which every plural text needs.
	/// </summary>
	/// <param name="group">The group, the name of the record.</param>
	/// <param name="property">The text, a property from <see cref="TextsOf"/>.</param>
	/// <returns>The absolute key.</returns>
	public static string RequiredKeyOf(string group, PropertyInfo property)
		=> property.PropertyType == typeof(PluralText) ? KeyOf(group, property.Name) + "." + RequiredPluralForm : KeyOf(group, property.Name);

	/// <summary>
	/// Lists the texts of a record type: the properties of type <see cref="string"/> or <see cref="PluralText"/> that can be set.
	/// </summary>
	/// <param name="type">The type of the record.</param>
	/// <returns>The properties, in name order.</returns>
	public static IReadOnlyList<PropertyInfo> TextsOf(Type type)
		=> [.. type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(static property => property.PropertyType == typeof(string) || property.PropertyType == typeof(PluralText)).Where(static property => property.SetMethod is not null).OrderBy(static property => property.Name, StringComparer.Ordinal)];

	/// <summary>
	/// Returns a copy of a record whose texts come from the string table where the table has them.
	/// </summary>
	/// <typeparam name="T">The type of the record.</typeparam>
	/// <param name="defaults">The record with the English texts of the library.</param>
	/// <returns>The filled copy; <paramref name="defaults"/> itself is not changed.</returns>
	public T Fill<T>(T defaults)
		where T : class
	{
		string group = typeof(T).Name;
		var copy = s_memberwiseClone.Invoke(defaults, null) as T ?? throw new InvalidOperationException("The record could not be copied.");

		foreach (PropertyInfo property in TextsOf(typeof(T)))
		{
			object? text = property.PropertyType == typeof(PluralText) ? ReadPlural(KeyOf(group, property.Name)) : ReadText(KeyOf(group, property.Name));

			if (text is null)
				continue;

			try
			{
				property.SetValue(copy, text);
			}
			catch (TargetInvocationException exception) when (exception.InnerException is ArgumentException)
			{
				logger.LogWarning("The text {Group}.{Property} of the string table is not usable (a format that the library refuses), so the English text is kept.", group, property.Name);
			}
		}

		return copy;
	}

	private string? ReadText(string key)
		=> localization.TryGet(key, out string? text) && !string.IsNullOrEmpty(text) ? text : null;

	private PluralText? ReadPlural(string key)
	{
		// FromForms refuses a text without the form "other", which a translation may leave out.
		if (ReadText(key + "." + RequiredPluralForm) is null)
		{
			// A flat string where the table should hold an object of forms is a mistake of the translation, not a text that is left out.
			if (ReadText(key) is not null)
				logger.LogWarning("The text {Key} of the string table is a flat string where an object of plural forms with the form 'other' is expected, so the English text is kept.", key);

			return null;
		}

		string languageTag = LanguageTag ?? TombLib.WPF.AppLocalization.Instance.LanguageTag?.ToLowerInvariant() ?? "en";

		return PluralText.FromForms(languageTag, form => ReadText(key + "." + form));
	}
}
