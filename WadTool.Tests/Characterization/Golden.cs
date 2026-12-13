using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Text;

namespace WadTool.Tests.Characterization;

/// <summary>
/// Compares what a test measured with a committed golden file. A golden is rewritten only on purpose: set the environment variable
/// <c>TE_UPDATE_GOLDENS=1</c> for the run. A regeneration run writes the goldens and then fails the test, so that it is never green
/// by accident. A failing comparison never rewrites anything; it writes what it measured to a temporary folder and says where.
/// </summary>
internal static class Golden
{
    public const string UpdateVariable = "TE_UPDATE_GOLDENS";

    /// <summary>Gets a value that says whether this run rewrites the goldens instead of comparing with them.</summary>
    public static bool Updating
        => string.Equals(Environment.GetEnvironmentVariable(UpdateVariable), "1", StringComparison.Ordinal);

    /// <summary>Gets the folder of the committed goldens (in the source tree, so a regenerated file is the one to commit).</summary>
    public static string Directory => Path.Combine(FindRoot(), "WadTool.Tests", "Characterization", "Goldens");

    /// <summary>Compares a text golden, or rewrites it when regenerating.</summary>
    /// <param name="name">The case name; the golden is <c>Goldens\&lt;name&gt;.txt</c>.</param>
    /// <param name="actual">The text that the test measured.</param>
    public static void AssertMatches(string name, string actual)
    {
        string path = Path.Combine(Directory, name + ".txt");
        string normalized = Normalize(actual);

        if (Updating)
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(path, normalized.Replace("\n", "\r\n"), new UTF8Encoding(false));
            Microsoft.VisualStudio.TestTools.UnitTesting.Assert.Fail(
                $"{UpdateVariable}=1: wrote {path}. Review and commit the golden, then run the test again without the variable.");
            return;
        }

        if (!File.Exists(path))
        {
            string missingActual = WriteActual(name, normalized);
            Microsoft.VisualStudio.TestTools.UnitTesting.Assert.Fail(
                $"The golden {path} does not exist (measured: {missingActual}). {HowToRegenerate}");
        }

        string expected = Normalize(File.ReadAllText(path));

        if (string.Equals(expected, normalized, StringComparison.Ordinal))
            return;

        string actualPath = WriteActual(name, normalized);
        Microsoft.VisualStudio.TestTools.UnitTesting.Assert.Fail(
            $"{name}: the wad no longer matches {path} (measured: {actualPath})." + Environment.NewLine
            + DescribeDifference(expected, normalized) + Environment.NewLine + HowToRegenerate);
    }

    private static string HowToRegenerate
        => $"If the change is intended, set {UpdateVariable}=1, run the characterization tests (the run fails on purpose), review and commit the diff of WadTool.Tests/Characterization/Goldens.";

    private static string Normalize(string text)
        => text.Replace("\r\n", "\n").TrimEnd('\n') + "\n";

    private static string WriteActual(string name, string normalized)
    {
        string folder = Path.Combine(Path.GetTempPath(), "WadToolCharacterization");
        System.IO.Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name + ".actual.txt");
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

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository root (the folder of Tomb Editor.sln) was not found above " + AppContext.BaseDirectory);
    }
}
