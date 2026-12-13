using System.IO;
using System.Text;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Reads and writes the golden files of the characterization tests, which live in the source tree of the test project (not next to the test assembly),
/// so a regeneration writes them where they are checked in.
/// </summary>
internal static class GoldenFiles
{
    /// <summary>The environment variable that makes a run write the goldens instead of comparing with them (and fail, so such a run is never green).</summary>
    public const string UpdateVariable = "TE_UPDATE_GOLDENS";

    /// <summary>Gets a value that says whether this run writes the goldens.</summary>
    public static bool Updating
        => string.Equals(Environment.GetEnvironmentVariable(UpdateVariable), "1", StringComparison.Ordinal);

    /// <summary>Gets the folder of the characterization tests in the source tree.</summary>
    public static string Root { get; } = FindRoot();

    /// <summary>Gets the folder of the goldens.</summary>
    public static string Goldens => Path.Combine(Root, "Goldens");

    /// <summary>Gets the folder of the goldens of the commands.</summary>
    public static string CommandGoldens => Path.Combine(Goldens, "Commands");

    /// <summary>Gets the folder of the hotkey fixtures.</summary>
    public static string HotkeyFixtures => Path.Combine(Root, "HotkeyFixtures");

    /// <summary>Checks a text against a golden file, or writes the golden when the run updates.</summary>
    /// <param name="path">The full path of the golden.</param>
    /// <param name="actual">The text that the test measured, with any line endings.</param>
    /// <param name="what">What the text is, for the failure message.</param>
    /// <param name="failWhenWritten">Whether an updating run fails the test after it wrote the file.</param>
    public static void Verify(string path, string actual, string what, bool failWhenWritten = true)
    {
        string normalized = Normalize(actual);

        if (Updating)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, normalized.Replace("\n", "\r\n", StringComparison.Ordinal), new UTF8Encoding(false));

            if (failWhenWritten)
                Assert.Fail($"{what}: the golden {Path.GetFileName(path)} was written because {UpdateVariable}=1. Run the tests again without it.");

            return;
        }

        if (!File.Exists(path))
            Assert.Fail($"{what}: the golden {path} does not exist. Set {UpdateVariable}=1 and run the tests once to write it, then review it.");

        string expected = Normalize(File.ReadAllText(path));

        if (!string.Equals(expected, normalized, StringComparison.Ordinal))
        {
            Assert.Fail($"{what} differs from {Path.GetFileName(path)}:{Environment.NewLine}{LineDiff.Describe(expected, normalized)}{Environment.NewLine}"
                + $"If the change is intended, set {UpdateVariable}=1, run the tests once, review the diff of the goldens and commit it.");
        }
    }

    /// <summary>Makes a text independent of the line endings and of a final newline.</summary>
    public static string Normalize(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n') + "\n";

    private static string FindRoot()
    {
        string? directory = AppContext.BaseDirectory;

        while (directory is not null)
        {
            string candidate = Path.Combine(directory, "TombEditor.Tests.csproj");

            if (File.Exists(candidate))
                return Path.Combine(directory, "Characterization");

            directory = Path.GetDirectoryName(directory);
        }

        throw new InvalidOperationException("The project folder of TombEditor.Tests was not found above " + AppContext.BaseDirectory + ".");
    }
}
