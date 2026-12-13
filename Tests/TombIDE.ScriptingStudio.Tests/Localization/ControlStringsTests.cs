using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.Documents.Views.FileOperations;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Controllers.WorkspaceSymbols;
using Nickelony.Toolkit.DragAndDrop;
using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.Localization;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.TreeList;
using System.Reflection;
using TombIDE.ScriptingStudio.Localization;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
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
		=> _ = TombLib.WPF.AppLocalization.Instance.LoadLanguage("en");

	private static readonly (Type Type, object Defaults)[] s_records =
	[
		(typeof(FileOperationMessages), FileOperationMessages.Default),
		(typeof(DocumentFileOperationMessages), DocumentFileOperationMessages.Default),
		(typeof(DragOptions), DragOptions.Default),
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
				if (!localization.TryGet(ControlStrings.RequiredKeyOf(type.Name, property), out _))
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

	[TestMethod]
	public void ThePluralTextsOfTheRecords_AreListedAsTexts()
	{
		string[] fileOperations = [.. ControlStrings.TextsOf(typeof(FileOperationMessages)).Where(static property => property.PropertyType == typeof(PluralText)).Select(static property => property.Name)];

		CollectionAssert.AreEqual(
			new[] { nameof(FileOperationMessages.CopyItemsLabelFormat), nameof(FileOperationMessages.DeleteItemsLabelFormat), nameof(FileOperationMessages.ItemCountFormat), nameof(FileOperationMessages.MoveItemsLabelFormat) },
			fileOperations);

		Assert.IsTrue(ControlStrings.TextsOf(typeof(DocumentFileOperationMessages)).Any(static property => property.Name == nameof(DocumentFileOperationMessages.UnsavedOthersFormat)));
	}

	[TestMethod]
	public void EveryPluralTextOfAFilledRecord_FormatsEnglishCountsFromTheTable()
	{
		var strings = new ControlStrings(new LocalizationService(), NullLogger<ControlStrings>.Instance);

		FileOperationMessages files = strings.Fill(FileOperationMessages.Default);
		DocumentFileOperationMessages documents = strings.Fill(DocumentFileOperationMessages.Default);

		Assert.AreEqual("Copy 1 item", files.CopyItemsLabelFormat.Format(1, null));
		Assert.AreEqual("Copy 5 items", files.CopyItemsLabelFormat.Format(5, null));
		Assert.AreEqual("Move 1 item", files.MoveItemsLabelFormat.Format(1, null));
		Assert.AreEqual("Delete 3 items", files.DeleteItemsLabelFormat.Format(3, null));
		Assert.AreEqual("1 item", files.ItemCountFormat.Format(1, null));
		Assert.AreEqual("2 items", files.ItemCountFormat.Format(2, null));
		Assert.AreEqual("\"a.lua\" and 1 more document have unsaved changes.", documents.UnsavedOthersFormat.Format(1, null, "a.lua"));
		Assert.AreEqual("\"a.lua\" and 4 more documents have unsaved changes.", documents.UnsavedOthersFormat.Format(4, null, "a.lua"));
		Assert.AreNotSame(FileOperationMessages.Default.CopyItemsLabelFormat, files.CopyItemsLabelFormat, "The table supplied the text, not the library default.");
	}

	[TestMethod]
	public void APluralText_TakesItsFormsFromTheTable_ByTheRuleOfTheLanguageOfTheTable()
	{
		string key = ControlStrings.KeyOf(nameof(FileOperationMessages), nameof(FileOperationMessages.CopyItemsLabelFormat));
		var strings = new ControlStrings(new FakeLocalization(new Dictionary<string, string>
		{
			[key + ".one"] = "Kopiuj {0} element",
			[key + ".few"] = "Kopiuj {0} elementy",
			[key + ".many"] = "Kopiuj {0} elementow",
			[key + ".other"] = "Kopiuj {0} elementu"
		}), NullLogger<ControlStrings>.Instance)
		{
			LanguageTag = "pl"
		};

		PluralText text = strings.Fill(FileOperationMessages.Default).CopyItemsLabelFormat;

		Assert.AreEqual("pl", text.LanguageTag);
		Assert.AreEqual("Kopiuj 1 element", text.Format(1, null));
		Assert.AreEqual("Kopiuj 3 elementy", text.Format(3, null));
		Assert.AreEqual("Kopiuj 5 elementow", text.Format(5, null));
	}

	[TestMethod]
	public void APluralTextWithoutTheFormOther_OrWithAFormTheLibraryRefuses_KeepsTheEnglishDefault()
	{
		string copy = ControlStrings.KeyOf(nameof(FileOperationMessages), nameof(FileOperationMessages.CopyItemsLabelFormat));
		string move = ControlStrings.KeyOf(nameof(FileOperationMessages), nameof(FileOperationMessages.MoveItemsLabelFormat));
		var strings = new ControlStrings(new FakeLocalization(new Dictionary<string, string>
		{
			// A translation that has the form "one" and no form "other".
			[copy + ".one"] = "Kopiuj {0} element",
			// A form with a placeholder past the arguments of its call is refused by the library.
			[move + ".other"] = "{0} {5}"
		}), NullLogger<ControlStrings>.Instance);

		FileOperationMessages filled = strings.Fill(FileOperationMessages.Default);

		Assert.AreEqual(FileOperationMessages.Default.CopyItemsLabelFormat, filled.CopyItemsLabelFormat);
		Assert.AreEqual(FileOperationMessages.Default.MoveItemsLabelFormat, filled.MoveItemsLabelFormat);
	}

	[TestMethod]
	public void AFlatStringWhereAPluralObjectIsExpected_KeepsTheEnglishDefault_AndIsLogged()
	{
		string copy = ControlStrings.KeyOf(nameof(FileOperationMessages), nameof(FileOperationMessages.CopyItemsLabelFormat));
		string move = ControlStrings.KeyOf(nameof(FileOperationMessages), nameof(FileOperationMessages.MoveItemsLabelFormat));
		var capture = new CapturingLoggerProvider();
		using var factory = LoggerFactory.Create(builder => builder.AddProvider(capture));
		var strings = new ControlStrings(new FakeLocalization(new Dictionary<string, string>
		{
			// A flat string where the table should hold the forms.
			[copy] = "Kopiuj {0} elementow",
			// A text that is only left out is not a mistake.
			[move + ".one"] = "Przenies {0} element"
		}), factory.CreateLogger<ControlStrings>());

		FileOperationMessages filled = strings.Fill(FileOperationMessages.Default);

		Assert.AreEqual(FileOperationMessages.Default.CopyItemsLabelFormat, filled.CopyItemsLabelFormat);
		Assert.IsTrue(capture.Entries.Any(static entry => entry.Level == LogLevel.Warning && entry.Message.Contains(nameof(FileOperationMessages.CopyItemsLabelFormat), StringComparison.Ordinal)), "The flat string is logged.");
		Assert.IsFalse(capture.Entries.Any(static entry => entry.Message.Contains(nameof(FileOperationMessages.MoveItemsLabelFormat), StringComparison.Ordinal)), "A text without the form other is not logged.");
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
