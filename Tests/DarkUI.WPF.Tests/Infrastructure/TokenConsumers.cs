using System.Text.RegularExpressions;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The <c>consumers</c> column of <c>darkui-tokens.json</c>: for each token and legacy token, the files of the product that read one of its keys
/// (its colour and brush keys, and the old alias keys that point to it). The scan is the one of <see cref="ResourceKeyReads"/>; the tests of
/// <c>TokenConsumersTests</c> compare the file with it and rewrite it when regenerating.
/// </summary>
internal static partial class TokenConsumers
{
    /// <summary>Scans the product for the readers of every token and legacy token of a table.</summary>
    public static SortedDictionary<string, string[]> Scan(TokenTable table)
    {
        var reads = ResourceKeyReads.ProductFiles()
            .Select(static file => (file.RelativePath, Keys: ResourceKeyReads.ReadKeys(file).ToHashSet(StringComparer.Ordinal)))
            .ToArray();

        var consumers = new SortedDictionary<string, string[]>(StringComparer.Ordinal);

        foreach (string name in table.Tokens.Select(static token => token.Name).Concat(table.LegacyTokens.Select(static token => token.Name)))
        {
            var keys = ResourceKeyReads.KeysOf(table, name);

            consumers[name] = [.. reads.Where(file => keys.Any(file.Keys.Contains)).Select(static file => file.RelativePath).Order(StringComparer.Ordinal)];
        }

        return consumers;
    }

    /// <summary>
    /// Writes the consumers into the text of the token table: the <c>consumers</c> array of each token and legacy token. The rest of the text, and
    /// its line endings, stay as they are.
    /// </summary>
    public static string Rewrite(string tokensText, IReadOnlyDictionary<string, string[]> consumers)
    {
        string newline = tokensText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string[] lines = tokensText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var result = new List<string>(lines.Length);
        string? current = null;
        int rewritten = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            var nameMatch = NameLine().Match(lines[i]);

            if (nameMatch.Success)
                current = nameMatch.Groups[1].Value;

            var start = ConsumersStart().Match(lines[i]);

            if (!start.Success || current is null)
            {
                result.Add(lines[i]);

                continue;
            }

            // The array is one line when empty, and runs to the line that holds its closing bracket otherwise.
            int end = i;

            if (!lines[i].TrimEnd().EndsWith(']') && !lines[i].TrimEnd().EndsWith("],", StringComparison.Ordinal))
            {
                while (!ConsumersEnd().IsMatch(lines[end]))
                    end++;
            }

            string comma = lines[end].TrimEnd().EndsWith(',') ? "," : string.Empty;
            string[] files = consumers[current];
            string indent = start.Groups["indent"].Value;

            if (files.Length == 0)
            {
                result.Add($"{indent}\"consumers\": []{comma}");
            }
            else
            {
                result.Add($"{indent}\"consumers\": [");

                for (int file = 0; file < files.Length; file++)
                    result.Add($"{indent}  \"{files[file]}\"{(file < files.Length - 1 ? "," : string.Empty)}");

                result.Add($"{indent}]{comma}");
            }

            rewritten++;
            i = end;
        }

        Assert.AreEqual(consumers.Count, rewritten, "Not every token and legacy token has a consumers array.");

        return string.Join(newline, result);
    }

    [GeneratedRegex("""^\s{6}"name": "([^"]+)",?$""")]
    private static partial Regex NameLine();

    [GeneratedRegex("""^(?<indent>\s+)"consumers": \[""")]
    private static partial Regex ConsumersStart();

    [GeneratedRegex("""^\s+\],?$""")]
    private static partial Regex ConsumersEnd();
}
