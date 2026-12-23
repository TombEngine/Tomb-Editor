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

    /// <summary>Gets the folder of the repository (the folder of <c>Tomb Editor.slnx</c>), found from the folder of the test assembly.</summary>
    public static string RepositoryRoot => RepositoryLocator.FindRoot();

    /// <summary>Writes a golden file with CRLF line endings and no byte order mark, without failing the test.</summary>
    /// <param name="folder">The folder of the golden.</param>
    /// <param name="caseName">The case name.</param>
    /// <param name="text">The text, with any line endings.</param>
    /// <param name="extension">The extension of the file, with the dot.</param>
    public static void Write(string folder, string caseName, string text, string extension = ".txt")
    {
        ValidateCaseName(caseName);

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, caseName + extension), Normalize(text).Replace("\n", "\r\n"), new UTF8Encoding(false));
    }

    /// <summary>Compares a text golden, or rewrites it when regenerating.</summary>
    /// <param name="folder">The folder of the committed goldens (in the source tree, so a regenerated file is the one to commit).</param>
    /// <param name="caseName">The case name; the golden is <c>&lt;folder&gt;\&lt;caseName&gt;&lt;extension&gt;</c>.</param>
    /// <param name="actual">The text that the test measured.</param>
    /// <param name="extension">The extension of the golden file, with the dot.</param>
    public static void Verify(string folder, string caseName, string actual, string extension = ".txt")
    {
        ValidateCaseName(caseName);

        string path = Path.Combine(folder, caseName + extension);
        string normalized = Normalize(actual);

        if (Updating)
        {
            Write(folder, caseName, normalized, extension);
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

    /// <summary>
    /// Compares a golden that is written on another machine than the ones that run the tests (for example only on Windows), or rewrites it when
    /// regenerating. While the golden does not exist yet, the test ends inconclusive instead of failing, with a message that says where it is written.
    /// </summary>
    /// <param name="folder">The folder of the committed goldens.</param>
    /// <param name="caseName">The case name; the golden is <c>&lt;folder&gt;\&lt;caseName&gt;&lt;extension&gt;</c>.</param>
    /// <param name="actual">The text that the test measured.</param>
    /// <param name="extension">The extension of the golden file, with the dot.</param>
    /// <param name="whereWritten">Where the golden is written, for the message, for example "on Windows".</param>
    public static void VerifyOnceWritten(string folder, string caseName, string actual, string extension, string whereWritten)
    {
        ValidateCaseName(caseName);

        string path = Path.Combine(folder, caseName + extension);

        if (!Updating && !File.Exists(path))
            Assert.Inconclusive($"The golden {path} is not written yet; write it {whereWritten} with {UpdateVariable}=1, then review and commit it.");

        Verify(folder, caseName, actual, extension);
    }

    /// <summary>
    /// Compares a golden that has one file per platform, because what it measures comes from the platform (a decoder of the operating system, for
    /// example), or rewrites the one of this platform when regenerating. The golden is <c>&lt;caseName&gt;.&lt;platform&gt;.txt</c>, where the
    /// platform is <c>Windows</c>, <c>Linux</c> or <c>Other</c>. While the golden of this platform does not exist yet, the test ends inconclusive.
    /// </summary>
    /// <param name="folder">The folder of the committed goldens.</param>
    /// <param name="caseName">The case name without the platform.</param>
    /// <param name="actual">The text that the test measured.</param>
    public static void VerifyForPlatform(string folder, string caseName, string actual)
        => VerifyOnceWritten(folder, caseName + "." + PlatformName, actual, ".txt", "on this platform");

    private static string PlatformName
    {
        get
        {
            if (OperatingSystem.IsWindows())
                return "Windows";

            return OperatingSystem.IsLinux() ? "Linux" : "Other";
        }
    }

    private static void ValidateCaseName(string caseName)
    {
        if (caseName.Length == 0 || caseName.Contains("..", StringComparison.Ordinal) || caseName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException($"The case name \"{caseName}\" is no plain file name (no path separators, no \"..\").", nameof(caseName));
    }

    private static string HowToRegenerate
        => $"If the change is intended, set {UpdateVariable}=1 and run the tests of the project (the run fails on purpose), then review and commit the diff of the golden folder.";

    /// <summary>Makes a text independent of the line endings and of the final line feeds: LF only (a lone CR counts as a line ending), exactly one final LF.</summary>
    /// <param name="text">The text.</param>
    public static string Normalize(string text)
        => text.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n') + "\n";

    private static string WriteActual(string caseName, string normalized)
    {
        string folder = Path.Combine(Path.GetTempPath(), "GoldenActual", typeof(Golden).Assembly.GetName().Name ?? "tests");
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
