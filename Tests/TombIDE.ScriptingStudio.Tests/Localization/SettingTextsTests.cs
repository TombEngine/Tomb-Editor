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
		=> _ = TombLib.WPF.Localizer.Instance.LoadLanguage("en");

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

	// Every static "All" list of settings in the studio assembly: a setting that a new module adds is checked without touching this test.
	internal static IEnumerable<SettingDescriptor> DeclaredSettings()
		=> typeof(StudioSettings).Assembly.GetTypes()
			.Select(static type => type.GetProperty("All", BindingFlags.Public | BindingFlags.Static)?.GetValue(null))
			.OfType<IReadOnlyList<SettingDescriptor>>()
			.SelectMany(static list => list);
}
