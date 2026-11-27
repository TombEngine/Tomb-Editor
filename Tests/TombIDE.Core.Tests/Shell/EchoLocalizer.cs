using Nickelony.Toolkit.Localization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// A real <see cref="Localizer"/> of the Toolkit over a made-up language file: the keys of the real <c>TombIDE.json</c>, each with its own key as the text, followed by the values of the
/// placeholders that the real text has (<c>Shell.Loading.Title(Sunken Archive)</c> for <c>"Loading {0}"</c>). A test then sees which text a view model asked for, and a key that the file
/// does not have is the last part of the key, as it is on the screen, so a view model that asks for a missing text fails its test.
/// </summary>
internal static partial class EchoLocalizer
{
	private static readonly Lazy<string> s_echoFile = new(MakeEchoFile);

	/// <summary>Makes a localizer with the echo text, language <c>en</c>.</summary>
	public static Localizer Create()
	{
		var localizer = new Localizer(new EchoSource(), new LocalizerOptions { PreloadedFiles = ["TombIDE"] });

		_ = localizer.LoadLanguage("en");

		return localizer;
	}

	/// <summary>Makes a localizer over the real language files of the repository, language <c>en</c>.</summary>
	public static Localizer CreateReal()
	{
		var localizer = new Localizer(new FolderLocalizationFileSource(LanguageFolder()), new LocalizerOptions { PreloadedFiles = ["TombIDE"] });

		_ = localizer.LoadLanguage("en");

		return localizer;
	}

	/// <summary>Gets the folder of the repository that holds one folder per language.</summary>
	public static string LanguageFolder()
		=> Path.Combine(FindRoot(), "TombLib", "TombLib.WPF", "Resources", "Localization");

	private static string FindRoot()
	{
		for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
				return directory.FullName;
		}

		throw new DirectoryNotFoundException("The repository root was not found above " + AppContext.BaseDirectory);
	}

	private static string MakeEchoFile()
	{
		string text = File.ReadAllText(Path.Combine(LanguageFolder(), "EN", "TombIDE.json"));

		using JsonDocument document = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

		using var stream = new MemoryStream();

		using (var writer = new Utf8JsonWriter(stream))
			WriteEcho(writer, document.RootElement, prefix: "TombIDE");

		return Encoding.UTF8.GetString(stream.ToArray());
	}

	private static void WriteEcho(Utf8JsonWriter writer, JsonElement element, string prefix)
	{
		if (element.ValueKind == JsonValueKind.Object)
		{
			writer.WriteStartObject();

			foreach (JsonProperty property in element.EnumerateObject())
			{
				writer.WritePropertyName(property.Name);
				WriteEcho(writer, property.Value, prefix + "." + property.Name);
			}

			writer.WriteEndObject();

			return;
		}

		string real = element.ValueKind == JsonValueKind.String ? element.GetString() ?? string.Empty : string.Empty;

		writer.WriteStringValue(prefix + PlaceholderList(real));
	}

	// The placeholders of the real text, once each and in the order of their index: {0}|{1} for "{1} of {0}".
	private static string PlaceholderList(string real)
	{
		int[] indexes = [.. Placeholder().Matches(real).Select(static match => int.Parse(match.Groups["index"].Value, System.Globalization.CultureInfo.InvariantCulture)).Distinct().Order()];

		return indexes.Length == 0 ? string.Empty : "(" + string.Join("|", indexes.Select(static index => "{" + index + "}")) + ")";
	}

	[GeneratedRegex(@"(?<!\{)\{(?<index>\d+)(:[^}]*)?\}")]
	private static partial Regex Placeholder();

	private sealed class EchoSource : ILocalizationFileSource
	{
		public bool HasLanguage(string languageTag)
			=> string.Equals(languageTag, "en", StringComparison.OrdinalIgnoreCase);

		public string? ReadFile(string languageTag, string fileName)
			=> HasLanguage(languageTag) && fileName == "TombIDE" ? s_echoFile.Value : null;
	}
}
