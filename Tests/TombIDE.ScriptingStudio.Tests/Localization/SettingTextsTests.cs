using System.Reflection;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services;

namespace TombIDE.ScriptingStudio.Tests.Localization;

/// <summary>
/// The texts of the settings (plan T43, phase 6 review #20): every setting that the studio declares has its title and description in the string table, so the
/// Options window shows the translated text and not the English fallback of the descriptor.
/// </summary>
[TestClass]
public class SettingTextsTests
{
	[TestInitialize]
	public void LoadTheTable()
		=> _ = TombLib.WPF.AppLocalization.Instance.LoadLanguage("en");

	[TestMethod]
	public void EverySetting_HasItsTitleAndDescriptionInTheStringTable_WithTheEnglishTextOfTheDescriptor()
	{
		var localization = new LocalizationService();
		var problems = new List<string>();
		SettingDescriptor[] all = [.. DeclaredSettings()];

		Assert.IsTrue(all.Length >= 9, "The settings of the studio and of every module were found.");

		foreach (SettingDescriptor descriptor in all)
		{
			foreach (LocalizedText text in new[] { descriptor.Title, descriptor.Description })
			{
				if (!localization.TryGet(text.Key, out string? value))
					problems.Add($"{descriptor.Id}: {text.Key} is missing");
				else if (value != text.English)
					problems.Add($"{descriptor.Id}: {text.Key} differs from the English text of the descriptor");
			}
		}

		Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
	}

	[TestMethod]
	public void EveryEntryOfAList_HasALabelInTheStringTable_WithTheEnglishTextOfTheDescriptor()
	{
		var localization = new LocalizationService();
		var problems = new List<string>();
		int lists = 0;

		foreach (SettingDescriptor descriptor in DeclaredSettings().Where(static descriptor => descriptor.Editor is SettingEditorHint.Choice))
		{
			var choice = (SettingEditorHint.Choice)descriptor.Editor!;

			lists++;

			if (choice.Labels is not { } labels || labels.Count != choice.Values.Count)
			{
				problems.Add($"{descriptor.Id}: the list has no label for each value");

				continue;
			}

			foreach (LocalizedText label in labels)
			{
				if (!localization.TryGet(label.Key, out string? value))
					problems.Add($"{descriptor.Id}: {label.Key} is missing");
				else if (value != label.English)
					problems.Add($"{descriptor.Id}: {label.Key} differs from the English text of the descriptor");
			}
		}

		Assert.IsTrue(lists >= 2, "The lists of the minimap were found.");
		Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
	}

	[TestMethod]
	public void TheStringTable_IsPlainAscii_SoNoEncodingCanBreakIt()
	{
		string path = System.IO.Path.Combine(FindRepositoryRoot(), "TombLib", "TombLib.WPF", "Resources", "Localization", "EN", "TombIDE.json");
		byte[] bytes = System.IO.File.ReadAllBytes(path);

		Assert.IsTrue(bytes.All(static value => value < 128), "A character outside ASCII belongs in the table as a JSON escape (\u2022).");
	}

	private static string FindRepositoryRoot()
	{
		for (var directory = new System.IO.DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			if (System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "Tomb Editor.sln")))
				return directory.FullName;
		}

		throw new System.IO.DirectoryNotFoundException("The repository root was not found.");
	}

	// Every static "All" list of settings in the studio assembly: a setting that a new module adds is checked without touching this test.
	internal static IEnumerable<SettingDescriptor> DeclaredSettings()
		=> typeof(StudioSettings).Assembly.GetTypes()
			.Select(static type => type.GetProperty("All", BindingFlags.Public | BindingFlags.Static)?.GetValue(null))
			.OfType<IReadOnlyList<SettingDescriptor>>()
			.SelectMany(static list => list);
}
