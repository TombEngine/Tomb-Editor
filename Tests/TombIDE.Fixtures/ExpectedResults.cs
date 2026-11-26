using System.Text.Json;

namespace TombIDE.Fixtures;

/// <summary>
/// Loads the expected results of the fixtures. They are JSON files in <c>Tests/TombIDE.Fixtures/Expected</c>, copied next to the test assembly, with engine ids as keys
/// and fixture-relative paths as values.
/// </summary>
public static class ExpectedResults
{
	private static readonly JsonSerializerOptions s_options = new()
	{
		PropertyNameCaseInsensitive = true,
		ReadCommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true
	};

	/// <summary>
	/// Reads <paramref name="fileName"/> from the expected-results folder.
	/// </summary>
	public static T Load<T>(string fileName)
	{
		string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Expected", fileName);

		using FileStream stream = File.OpenRead(path);

		return JsonSerializer.Deserialize<T>(stream, s_options)
			?? throw new InvalidDataException("The expected-results file is empty: " + fileName);
	}
}
