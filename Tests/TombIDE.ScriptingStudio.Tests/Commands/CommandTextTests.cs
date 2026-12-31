using Nickelony.Toolkit.Commands;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Commands;

/// <summary>
/// <c>Localizer.TryGet</c> (a missing key told from a found one) and the command texts of the studio that rely on it.
/// </summary>
[TestClass]
public class CommandTextTests
{
	private const string ExistingKey = "TombIDE.StudioPlaceholder.Message";

	[TestInitialize]
	public void LoadTheStringTable()
		=> _ = AppLocalization.Instance.LoadLanguage("en");

	[TestMethod]
	public void TryGet_FindsAKeyOfTheStringTable()
	{
		Assert.IsTrue(AppLocalization.Instance.TryGet(ExistingKey, out string? text));
		Assert.AreEqual(AppLocalization.Instance[ExistingKey], text);
	}

	[TestMethod]
	public void TryGet_ReportsAMissingKeyWhereTheIndexerAnswersItsLastSegment()
	{
		Assert.IsFalse(AppLocalization.Instance.TryGet("TombIDE.Nowhere.NoSuchText", out string? text));
		Assert.IsNull(text);
		Assert.AreEqual("NoSuchText", AppLocalization.Instance["TombIDE.Nowhere.NoSuchText"], "The indexer keeps answering the fallback text.");
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("   ")]
	[DataRow("NoFileSegment")]
	[DataRow("NoSuchFile.Key")]
	public void TryGet_ReportsAKeyThatCannotBeResolved(string key)
	{
		Assert.IsFalse(AppLocalization.Instance.TryGet(key, out string? text));
		Assert.IsNull(text);
	}

	[TestMethod]
	public void TryGet_ReportsAnObjectInsteadOfAStringAsMissing()
	{
		// "TombIDE.StudioPlaceholder" is a section, not a text.
		Assert.IsFalse(AppLocalization.Instance.TryGet("TombIDE.StudioPlaceholder", out _));
	}

	[TestMethod]
	public void TheLocalizationService_TryGetResolvesAnAbsoluteKeyLikeTheIndexer()
	{
		ILocalizationService service = new LocalizationService();

		Assert.IsTrue(service.TryGet("~" + ExistingKey, out string? text));
		Assert.AreEqual(service["~" + ExistingKey], text);
		Assert.IsFalse(service.TryGet("~TombIDE.Nowhere.NoSuchText", out _));
	}

	[TestMethod]
	public void TheCommandTextOfAMissingEntryIsNull()
	{
		var text = new StudioCommandText(new LocalizationService());
		CommandDescriptor command = CommandDescriptor.CreateWithoutResult("nowhere.nosuchcommand", CommandKind.Action, static (_, _) => Task.CompletedTask);

		Assert.IsNull(text.GetTitle(command));
		Assert.IsNull(text.GetCategory(command));
		Assert.IsNull(text.GetMenuTitle("NoSuchMenu"));
	}

	[TestMethod]
	public void ATextThatEqualsTheLastSegmentOfItsKeyIsStillAText()
	{
		// The old heuristic read this as a missing text and dropped it.
		var text = new StudioCommandText(new FoundEverything());
		CommandDescriptor command = CommandDescriptor.CreateWithoutResult("view.save", CommandKind.Action, static (_, _) => Task.CompletedTask);

		Assert.AreEqual("save", text.GetTitle(command));
	}

	private sealed class FoundEverything : ILocalizationService
	{
		public string? NamespaceName => null;

		public string? ComponentName => null;

		public string this[string key]
			=> key[(key.LastIndexOf('.') + 1)..];

		public ILocalizationService WithKeysFor(System.ComponentModel.INotifyPropertyChanged viewModel)
			=> this;

		public bool TryGet(string key, [NotNullWhen(true)] out string? value)
		{
			value = this[key];

			return true;
		}

		public string Format(string key, params object[] args)
			=> string.Format(this[key], args);
	}
}
