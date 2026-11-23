using Microsoft.Extensions.Logging;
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
/// The records are filled by reflection once per record: the setters are the <see langword="init"/> accessors of the library, the same ones a <c>with</c>
/// expression calls. Nothing here is on a hot path.
/// </para>
/// </remarks>
internal sealed class ControlStrings(ILocalizationService localization, ILogger<ControlStrings> logger)
{
	private static readonly MethodInfo s_memberwiseClone = typeof(object).GetMethod(nameof(MemberwiseClone), BindingFlags.Instance | BindingFlags.NonPublic)
		?? throw new InvalidOperationException("MemberwiseClone was not found.");

	/// <summary>
	/// Gets the key of a text of a record.
	/// </summary>
	/// <param name="group">The group, the name of the record.</param>
	/// <param name="property">The name of the text.</param>
	/// <returns>The absolute key.</returns>
	public static string KeyOf(string group, string property)
		=> "~TombIDE.Controls." + group + "." + property;

	/// <summary>
	/// Lists the texts of a record type: the properties of type <see cref="string"/> that can be set.
	/// </summary>
	/// <param name="type">The type of the record.</param>
	/// <returns>The properties, in name order.</returns>
	public static IReadOnlyList<PropertyInfo> TextsOf(Type type)
		=> [.. type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(static property => property.PropertyType == typeof(string) && property.SetMethod is not null).OrderBy(static property => property.Name, StringComparer.Ordinal)];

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
			if (!localization.TryGet(KeyOf(group, property.Name), out string? text) || string.IsNullOrEmpty(text))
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
}
