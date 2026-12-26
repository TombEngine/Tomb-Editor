using System.Text.Json;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.Languages;

/// <summary>
/// A language with typed options (a dialect and a tab size) that validates them like a real language does.
/// </summary>
internal sealed class FakeScriptLanguage : IScriptLanguage
{
	public ScriptLanguageId Id { get; } = new("fake");

	public string DisplayName => "Fake";

	public ScriptLanguageAssets Assets { get; } = new(
		new ScriptResourceFile(ScriptResourceArea.Configs, "Fake/language-configuration.json"),
		new ScriptResourceFile(ScriptResourceArea.Configs, "Fake/fake.tmLanguage.json"),
		"source.fake");

	public IReadOnlyList<CustomEditorContribution> CustomEditors { get; } = [];

	public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
	{
		if (options is null)
			return ScriptLanguageOptionsResult.Success(new FakeOptions());

		if (options.Value.ValueKind != JsonValueKind.Object)
			return ScriptLanguageOptionsResult.Failure([new("(root)", "The options must be an object.")]);

		var issues = new List<ScriptLanguageOptionsIssue>();
		string dialect = "tr4";
		int tabSize = 4;

		foreach (JsonProperty property in options.Value.EnumerateObject())
		{
			switch (property.Name)
			{
				case "dialect":
					string? value = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;

					if (value is "tr4" or "trng")
						dialect = value;
					else
						issues.Add(new("dialect", "The dialect must be \"tr4\" or \"trng\"."));

					break;

				case "tabSize":
					if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out int size) && size is >= 1 and <= 16)
						tabSize = size;
					else
						issues.Add(new("tabSize", "The tab size must be a whole number from 1 to 16."));

					break;

				default:
					issues.Add(new(property.Name, "Unknown option."));
					break;
			}
		}

		return issues.Count == 0
			? ScriptLanguageOptionsResult.Success(new FakeOptions(dialect, tabSize))
			: ScriptLanguageOptionsResult.Failure(issues);
	}

	public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
		=> new FakeFeatureSet(binding);

	internal sealed record FakeOptions(string Dialect = "tr4", int TabSize = 4);

	internal sealed class FakeFeatureSet(LanguageBindingContext context) : ILanguageFeatureSet
	{
		public LanguageBindingContext Context { get; } = context;

		public LanguageFeatures Features => LanguageFeatures.None;

		public bool IsDisposed { get; private set; }

		public ValueTask DisposeAsync()
		{
			IsDisposed = true;

			return ValueTask.CompletedTask;
		}
	}
}
