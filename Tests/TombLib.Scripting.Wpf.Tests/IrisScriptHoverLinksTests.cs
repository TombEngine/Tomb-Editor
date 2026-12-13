using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Windows;
using System.Windows.Documents;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The hover card of an IrisScript item (F108): it no longer tells to press F12 (which acts on the caret), and offers "Go to Definition" and "Find References" links that act on the item
/// under the pointer, with the keys of the commands as secondary text.
/// </summary>
[TestClass]
public class IrisScriptHoverLinksTests
{
	private const string Text = "[Level]\r\nCustomize= CUST_BAR, 5\r\nLegend= Hello\r\n";

	private sealed class RecordingDefinitions : IDefinitionProvider
	{
		public List<int> Offsets { get; } = [];

		public Task<DefinitionLocation?> GetDefinitionAsync(DefinitionRequest request, CancellationToken cancellationToken = default)
		{
			Offsets.Add(request.SymbolOffset ?? -1);

			return Task.FromResult<DefinitionLocation?>(null);
		}
	}

	private static string TextOf(Hyperlink link)
		=> string.Concat(link.Inlines.OfType<Run>().Select(static run => run.Text));

	private static List<Hyperlink> LinksOf(DependencyObject root)
	{
		List<Hyperlink> links = [];

		foreach (object child in LogicalTreeHelper.GetChildren(root))
		{
			if (child is Hyperlink link)
				links.Add(link);

			if (child is DependencyObject dependencyChild)
				links.AddRange(LinksOf(dependencyChild));
		}

		return links;
	}

	private static void Click(Hyperlink link)
		=> link.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));

	private static void RunWith(Func<ScriptEditorView, LanguageFeatures, RecordingDefinitions, List<int>, Task> body) => WpfTest.Run(async () =>
	{
		string root = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));
		string engine = Path.Combine(root, "Engine");
		string scripts = Path.Combine(engine, "script");

		Directory.CreateDirectory(scripts);
		File.WriteAllText(Path.Combine(engine, "Objects.h"), string.Empty);

		try
		{
			ScriptResourceLocator resources = new(AppContext.BaseDirectory);
			LanguageBinding binding = new(IrisScriptIds.Language, ".", ["*.txt"], []);
			ScriptEngineProfile profile = new(new("trng"), [binding], [], [], [], null);
			ScriptWorkspace workspace = new(root, scripts, engine, profile, resources);
			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new IrisScriptOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
			IrisScriptLanguage language = new();

			await using ILanguageFeatureSet set = language.CreateFeatures(context);

			RecordingDefinitions definitions = new();
			List<int> referenceOffsets = [];
			LanguageFeatures features = set.Features with { Definitions = definitions, References = Mock.Of<IReferenceProvider>() };

			ScriptEditorServices services = new()
			{
				IdentityPolicy = new(),
				GetHoverActionShortcut = static action => action == ScriptHoverAction.GoToDefinition ? "F12" : "Shift+F12",
				FindReferencesAtAsync = (_, offset, _) =>
				{
					referenceOffsets.Add(offset);

					return Task.CompletedTask;
				}
			};

			using ScriptEditorFixture fixture = new();
			using ScriptEditorView view = new("script.txt #1", language, resources, services);

			fixture.Show(view);
			view.Editor.Text = Text;
			view.Attach(DocumentUri.FromLocalPath(Path.Combine(scripts, "script.txt")), features);
			view.Editor.TextArea.Focus();

			await body(view, features, definitions, referenceOffsets);
		}
		finally
		{
			try
			{
				Directory.Delete(root, true);
			}
			catch (IOException) { }
		}
	});

	// The hover that the language answers at an offset, built into the card the way the popup builds it.
	private static async Task<UIElement> CardAtAsync(ScriptEditorView view, LanguageFeatures features, int offset)
	{
		Assert.IsNotNull(features.Hover);

		HoverInformation? information = await features.Hover.GetHoverAsync(new HoverRequest(view.DocumentUri!, view.Editor.Text, offset));

		Assert.IsNotNull(information, $"The language answers a hover at {offset}.");

		return view.RequireSession().Hover.Required().BuildContent(information, null, offset);
	}

	[DataTestMethod]
	[DataRow("[Level]", 3)]
	[DataRow("Customize=", 3)]
	[DataRow("CUST_BAR", 3)]
	public void TheCardOfACommandAConstantAndAHeader_OffersBothLinksWithTheirKeys_AndNeverTellsToPressF12(string word, int inside) => RunWith(async (view, features, _, _) =>
	{
		int offset = view.Editor.Text.IndexOf(word, StringComparison.Ordinal) + inside;
		UIElement card = await CardAtAsync(view, features, offset);
		string text = VisualText.Read(card);

		CollectionAssert.AreEqual(new[] { "Go to Definition", "Find References" }, LinksOf(card).Select(TextOf).ToArray());
		StringAssert.Contains(text, "(F12)");
		StringAssert.Contains(text, "(Shift+F12)");
		Assert.IsFalse(text.Contains("Press F12", StringComparison.OrdinalIgnoreCase), "The keys of a command act on the caret; the card does not tell to press them for the item under the pointer.");
	});

	[TestMethod]
	public void TheLinksOfACommandAndOfAConstant_ActOnTheHoveredItem_NotOnTheCaret() => RunWith(async (view, features, definitions, referenceOffsets) =>
	{
		int command = view.Editor.Text.IndexOf("Legend", StringComparison.Ordinal) + 2;
		int constant = view.Editor.Text.IndexOf("CUST_BAR", StringComparison.Ordinal) + 3;

		// The caret rests on the header; the pointer visits the other items.
		view.Editor.CaretOffset = 2;

		foreach (int offset in new[] { command, constant })
		{
			List<Hyperlink> links = LinksOf(await CardAtAsync(view, features, offset));
			int asked = definitions.Offsets.Count;
			int listed = referenceOffsets.Count;

			Click(links[0]);

			await WpfTest.WaitUntilAsync(() => definitions.Offsets.Count == asked + 1, because: "the definition of the hovered item to be asked for");

			Click(links[1]);

			await WpfTest.WaitUntilAsync(() => referenceOffsets.Count == listed + 1, because: "the references of the hovered item to be asked for");

			Assert.AreEqual(offset, definitions.Offsets[^1], "Go to Definition asks for the hovered item.");
			Assert.AreEqual(offset, referenceOffsets[^1], "Find References lists the hovered item.");
		}

		Assert.AreEqual(2, view.Editor.CaretOffset, "The caret did not move: the keyboard commands keep the caret, the links are for the pointer.");
	});
}
