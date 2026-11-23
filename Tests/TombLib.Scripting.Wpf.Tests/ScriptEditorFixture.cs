using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Text.Json;
using System.Windows;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// A temporary program folder with the language configuration of a fake language, and the editor views built over it. The host is
/// generic, so a test needs no real language: the fake names its configuration file in its assets, as a real one does.
/// </summary>
internal sealed class ScriptEditorFixture : IDisposable
{
	public const string DefaultConfiguration = """
		{
		  "comments": { "lineComment": ";" },
		  "brackets": [["[", "]"]],
		  "autoClosingPairs": [{ "open": "[", "close": "]" }]
		}
		""";

	private readonly string _programDirectory = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));
	private readonly List<Window> _windows = [];
	private int _viewCount;

	public ScriptEditorFixture()
	{
		Resources = new ScriptResourceLocator(_programDirectory);
		Language = CreateLanguage("fake", DefaultConfiguration);
	}

	/// <summary>
	/// Gets the settings that the views of the tests start with: the defaults without the highlight of the caret line, a band of colour that
	/// would move the ink that the rendering tests measure.
	/// </summary>
	public static ScriptEditorSettings Settings { get; } = ScriptEditorSettings.Default with { HighlightCurrentLine = false };

	public IScriptResourceLocator Resources { get; }

	public FakeLanguage Language { get; }

	public DocumentUri Uri { get; } = DocumentUri.FromLocalPath(@"C:\Scripts\script.txt");

	/// <summary>
	/// Creates a language whose configuration file is written to the program folder.
	/// </summary>
	/// <param name="name">The folder name of the language below <c>Configs</c>.</param>
	/// <param name="configuration">The JSON of the language configuration file.</param>
	/// <param name="withGrammar">Whether the folder gets a grammar file, an empty one that tags nothing.</param>
	/// <param name="isCaseSensitive">Whether the names of the language differ by their letter case.</param>
	/// <param name="hasNestedBrackets">Whether the brackets of the language nest in its code.</param>
	/// <returns>The language.</returns>
	public FakeLanguage CreateLanguage(string name, string configuration, bool withGrammar = true, bool isCaseSensitive = true, bool hasNestedBrackets = true)
	{
		string folder = Path.Combine(_programDirectory, "Configs", name);

		Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, "language-configuration.json"), configuration);

		if (withGrammar)
			File.WriteAllText(Path.Combine(folder, $"{name}.tmLanguage.json"), $$"""{ "scopeName": "source.{{name}}", "patterns": [] }""");

		return new FakeLanguage(name, isCaseSensitive, hasNestedBrackets);
	}

	/// <summary>
	/// Creates an editor view for the fake language and attaches it to the document of the fixture.
	/// </summary>
	/// <param name="features">The providers of the binding.</param>
	/// <param name="text">The text of the document.</param>
	/// <param name="services">What the application supplies, or <see langword="null"/> for none.</param>
	/// <param name="settings">The settings, or <see langword="null"/> for the defaults.</param>
	/// <returns>The attached view.</returns>
	public ScriptEditorView CreateView(
		LanguageFeatures features,
		string text = "",
		ScriptEditorServices? services = null,
		ScriptEditorSettings? settings = null)
	{
		ScriptEditorView view = CreateDetachedView(services, settings);

		view.Editor.Text = text;
		view.Attach(Uri, features);

		return view;
	}

	/// <summary>
	/// Creates an editor view that is not attached to a document yet.
	/// </summary>
	/// <param name="services">What the application supplies, or <see langword="null"/> for none.</param>
	/// <param name="settings">The settings, or <see langword="null"/> for the defaults.</param>
	/// <returns>The view.</returns>
	public ScriptEditorView CreateDetachedView(ScriptEditorServices? services = null, ScriptEditorSettings? settings = null)
		=> new($"script.txt #{++_viewCount}", Language, Resources, services, settings ?? Settings);

	/// <summary>
	/// Shows a view in a window outside the screen, for the features that act on the lines that are on show (inlay hints).
	/// </summary>
	/// <param name="view">The view to show.</param>
	/// <param name="resources">Fills the resources of the window before it is shown (the theme keys of a test), or <see langword="null"/> for none.</param>
	public void Show(ScriptEditorView view, Action<ResourceDictionary>? resources = null)
	{
		Window window = new()
		{
			Content = view,
			Width = 600,
			Height = 300,
			Left = -4000,
			Top = 0,
			ShowInTaskbar = false,
			ShowActivated = false
		};

		resources?.Invoke(window.Resources);
		_windows.Add(window);
		window.Show();
		view.UpdateLayout();
	}

	public void Dispose()
	{
		foreach (Window window in _windows)
		{
			window.Content = null;
			window.Close();
		}

		if (Directory.Exists(_programDirectory))
			Directory.Delete(_programDirectory, recursive: true);
	}

	/// <summary>
	/// A language that only names its assets; the editor host reads nothing else from it.
	/// </summary>
	internal sealed class FakeLanguage(string name, bool isCaseSensitive = true, bool hasNestedBrackets = true) : IScriptLanguage
	{
		public bool IsCaseSensitive { get; } = isCaseSensitive;

		public bool HasNestedBrackets { get; } = hasNestedBrackets;

		public ScriptLanguageId Id { get; } = new(name);

		public string DisplayName => name;

		public ScriptLanguageAssets Assets { get; } = new(
			new ScriptResourceFile(ScriptResourceArea.Configs, $"{name}/language-configuration.json"),
			new ScriptResourceFile(ScriptResourceArea.Configs, $"{name}/{name}.tmLanguage.json"),
			$"source.{name}");

		public IReadOnlyList<CustomEditorContribution> CustomEditors { get; } = [];

		public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
			=> ScriptLanguageOptionsResult.Success(new object());

		public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
			=> throw new NotSupportedException("The editor host never creates the features of a language.");
	}
}
