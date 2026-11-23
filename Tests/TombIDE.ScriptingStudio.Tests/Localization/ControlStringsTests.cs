using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.Documents.Views.FileOperations;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Controllers.WorkspaceSymbols;
using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.TreeList;
using System.Reflection;
using TombIDE.ScriptingStudio.Localization;
using TombLib.WPF.Services;

namespace TombIDE.ScriptingStudio.Tests.Localization;

/// <summary>
/// The texts of the library records (plan T3): every text of a filled record has a key in the string table, and a text that the table lacks or that the library
/// refuses keeps its English default.
/// </summary>
[TestClass]
public class ControlStringsTests
{
	[TestInitialize]
	public void LoadTheTable()
		=> _ = TombLib.WPF.Localizer.Instance.LoadLanguage("en");

	private static readonly (Type Type, object Defaults)[] s_records =
	[
		(typeof(FileOperationMessages), FileOperationMessages.Default),
		(typeof(DocumentFileOperationMessages), DocumentFileOperationMessages.Default),
		(typeof(TreeListControllerOptions), TreeListControllerOptions.Default),
		(typeof(FindBarLabels), FindBarLabels.Default),
		(typeof(DocumentSymbolQuickPickOptions), new DocumentSymbolQuickPickOptions()),
		(typeof(GoToLineQuickPickOptions), GoToLineQuickPickOptions.Default),
		(typeof(WorkspaceSymbolQuickPickOptions), new WorkspaceSymbolQuickPickOptions()),
		(typeof(OpenEditorsQuickPickOptions), new OpenEditorsQuickPickOptions())
	];

	[TestMethod]
	public void EveryTextOfAFilledRecord_HasAKeyInTheStringTable()
	{
		var localization = new LocalizationService();
		var missing = new List<string>();

		foreach ((Type type, _) in s_records)
		{
			foreach (PropertyInfo property in ControlStrings.TextsOf(type))
			{
				if (!localization.TryGet(ControlStrings.KeyOf(type.Name, property.Name), out _))
					missing.Add(type.Name + "." + property.Name);
			}
		}

		Assert.AreEqual(0, missing.Count, "Keys missing in TombIDE.json (Controls): " + string.Join(", ", missing));
	}

	[TestMethod]
	public void FilledRecords_CarryTheTextsOfTheTable_AndTheDefaultsKeepTheirs()
	{
		var strings = new ControlStrings(new LocalizationService(), NullLogger<ControlStrings>.Instance);

		FileOperationMessages filled = strings.Fill(FileOperationMessages.Default);

		Assert.AreEqual(FileOperationMessages.Default.BlankName, filled.BlankName, "The English table holds the English defaults.");
		Assert.AreNotSame(FileOperationMessages.Default, filled);
	}

	[TestMethod]
	public void ATextThatTheTableLacks_OrThatTheLibraryRefuses_KeepsTheEnglishDefault()
	{
		var strings = new ControlStrings(new FakeLocalization(new Dictionary<string, string>
		{
			[ControlStrings.KeyOf(nameof(FileOperationMessages), nameof(FileOperationMessages.BlankName))] = "Leer",
			// A format with a placeholder past the arguments of its call is refused by the library.
			[ControlStrings.KeyOf(nameof(FileOperationMessages), nameof(FileOperationMessages.InvalidNameFormat))] = "{0} {5}"
		}), NullLogger<ControlStrings>.Instance);

		FileOperationMessages filled = strings.Fill(FileOperationMessages.Default);

		Assert.AreEqual("Leer", filled.BlankName);
		Assert.AreEqual(FileOperationMessages.Default.InvalidNameFormat, filled.InvalidNameFormat);
		Assert.AreEqual(FileOperationMessages.Default.NulCharacter, filled.NulCharacter);
	}

	private sealed class FakeLocalization(Dictionary<string, string> texts) : TombLib.WPF.Services.Abstract.ILocalizationService
	{
		public string? NamespaceName => null;

		public string? ComponentName => null;

		public TombLib.WPF.Services.Abstract.ILocalizationService WithKeysFor(System.ComponentModel.INotifyPropertyChanged viewModel)
			=> this;

		public string this[string key]
			=> texts.GetValueOrDefault(key, key);

		public bool TryGet(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
			=> texts.TryGetValue(key, out value);

		public string Format(string key, params object[] args)
			=> string.Format(this[key], args);
	}
}
