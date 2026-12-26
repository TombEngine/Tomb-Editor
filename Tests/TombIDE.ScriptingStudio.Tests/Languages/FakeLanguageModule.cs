using System.Text.Json;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// A language module with no editor tooling, that records what the studio did to it, for the tests of the activation.
/// </summary>
internal sealed class FakeLanguageModule : IStudioLanguageModule
{
	private readonly FakeLanguage _language;

	public FakeLanguageModule(string id, List<string>? log = null, Func<LanguageFeatures>? features = null, IReadOnlyList<CustomEditorContribution>? customEditors = null)
	{
		LanguageId = new ScriptLanguageId(id);
		_language = new FakeLanguage(LanguageId, features, customEditors ?? []);
		Log = log ?? [];
	}

	public List<string> Log { get; }

	public bool ThrowOnRegister { get; init; }

	public bool ThrowOnActivate { get; init; }

	public int RegisterCount { get; private set; }

	public List<IReadOnlyList<ActiveBinding>> RegisteredBindings { get; } = [];

	public List<ActiveBinding> ActivatedBindings { get; } = [];

	public int FeaturesCreated => _language.FeaturesCreated;

	public ScriptLanguageId LanguageId { get; }

	public IScriptLanguage Language => _language;

	public IDisposable Register(StudioModuleContext context)
	{
		RegisterCount++;
		RegisteredBindings.Add(context.Bindings);
		Log.Add($"register {LanguageId}");

		if (ThrowOnRegister)
			throw new InvalidOperationException("The module cannot register.");

		return new Handle(Log, $"unregister {LanguageId}");
	}

	public IDisposable Activate(ActiveBinding binding)
	{
		ActivatedBindings.Add(binding);
		Log.Add($"activate {binding.Key}");

		if (ThrowOnActivate)
			throw new InvalidOperationException("The module cannot activate.");

		return new Handle(Log, $"deactivate {binding.Key}");
	}

	private sealed class Handle(List<string> log, string message) : IDisposable
	{
		public void Dispose()
			=> log.Add(message);
	}

	private sealed class FakeLanguage(ScriptLanguageId id, Func<LanguageFeatures>? features, IReadOnlyList<CustomEditorContribution> customEditors) : IScriptLanguage
	{
		public int FeaturesCreated { get; private set; }

		public ScriptLanguageId Id => id;

		public string DisplayName => id.Value;

		public ScriptLanguageAssets Assets => ScriptLanguageAssets.None;

		public IReadOnlyList<CustomEditorContribution> CustomEditors => customEditors;

		public ScriptLanguageOptionsResult ParseOptions(JsonElement? options)
			=> options is { ValueKind: JsonValueKind.Object } && options.Value.EnumerateObject().Any()
				? ScriptLanguageOptionsResult.Success(new FakeOptions(options.Value.GetRawText()))
				: ScriptLanguageOptionsResult.Success(new FakeOptions(string.Empty));

		public ILanguageFeatureSet CreateFeatures(LanguageBindingContext binding)
		{
			FeaturesCreated++;

			return new LanguageFeatureSet(features?.Invoke() ?? LanguageFeatures.None);
		}
	}

	internal sealed record FakeOptions(string Text);
}
