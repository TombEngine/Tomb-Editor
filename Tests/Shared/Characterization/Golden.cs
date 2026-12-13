using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Text;

namespace TestSupport;

/// <summary>
/// Compares what a test measured with a committed golden text file. A golden is rewritten only on purpose: set the environment variable
/// <c>TE_UPDATE_GOLDENS=1</c> for the run. A regeneration run writes the goldens and then fails the test, so that it is never green by
/// accident. A failing comparison never rewrites anything; it writes what it measured to a temporary folder and says where.
/// </summary>
public static class Golden
{
    /// <summary>The environment variable that makes a run write the goldens instead of comparing with them.</summary>
    public const string UpdateVariable = "TE_UPDATE_GOLDENS";

    /// <summary>Gets a value that says whether this run rewrites the goldens instead of comparing with them.</summary>
    public static bool Updating
        => string.Equals(Environment.GetEnvironmentVariable(UpdateVariable), "1", StringComparison.Ordinal);

    /// <summary>Compares a text golden, or rewrites it when regenerating.</summary>
    /// <param name="folder">The folder of the committed goldens (in the source tree, so a regenerated file is the one to commit).</param>
    /// <param name="caseName">The case name; the golden is <c>&lt;folder&gt;\&lt;caseName&gt;.txt</c>.</param>
    /// <param name="actual">The text that the test measured.</param>
    public static void Verify(string folder, string caseName, string actual)
    {
        string path = Path.Combine(folder, caseName + ".txt");
        string normalized = Normalize(actual);

        if (Updating)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, normalized.Replace("\n", "\r\n"), new UTF8Encoding(false));
            Assert.Fail($"{UpdateVariable}=1: wrote {path}. Review and commit the golden, then run the test again without the variable.");
            return;
        }

        if (!File.Exists(path))
        {
            string missingActual = WriteActual(caseName, normalized);
            Assert.Fail($"The golden {path} does not exist (measured: {missingActual}). {HowToRegenerate}");
        }

        string expected = Normalize(File.ReadAllText(path));

        if (string.Equals(expected, normalized, StringComparison.Ordinal))
            return;

        string actualPath = WriteActual(caseName, normalized);
        Assert.Fail($"{caseName}: the result no longer matches {path} (measured: {actualPath})." + Environment.NewLine
            + DescribeDifference(expected, normalized) + Environment.NewLine + HowToRegenerate);
    }

    private static string HowToRegenerate
        => $"If the change is intended, set {UpdateVariable}=1 and run the tests of the project (the run fails on purpose), then review and commit the diff of the golden folder.";

    private static string Normalize(string text)
        => text.Replace("\r\n", "\n").TrimEnd('\n') + "\n";

    private static string WriteActual(string caseName, string normalized)
    {
        string folder = Path.Combine(Path.GetTempPath(), "GoldenActual");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, caseName + ".actual.txt");
        File.WriteAllText(path, normalized, new UTF8Encoding(false));
        return path;
    }

    private static string DescribeDifference(string expected, string actual)
    {
        string[] expectedLines = expected.Split('\n');
        string[] actualLines = actual.Split('\n');
        int count = Math.Max(expectedLines.Length, actualLines.Length);
        var builder = new StringBuilder();
        int shown = 0;

        for (int i = 0; i < count && shown < 6; i++)
        {
            string left = i < expectedLines.Length ? expectedLines[i] : "<end>";
            string right = i < actualLines.Length ? actualLines[i] : "<end>";

            if (left == right)
                continue;

            builder.AppendLine($"  line {i + 1}: expected [{left}]");
            builder.AppendLine($"  line {i + 1}: actual   [{right}]");
            shown++;
        }

        return builder.ToString().TrimEnd();
    }
}
