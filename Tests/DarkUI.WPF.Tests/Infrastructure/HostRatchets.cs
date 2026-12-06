using System.IO;
using System.Text;
using System.Text.Json;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// The ceilings of the host guard tests (R8 plan, section 2.2), kept in <c>Goldens/host-ratchets.json</c>: for each ratchet and project, the number
/// of old forms that the project still has. A project that moves to the new forms lowers its ceiling in the same commit, so a later merge that
/// brings the old form back fails. A ceiling is never raised: regenerating (<c>DARKUI_REGENERATE=1</c>) rewrites it downwards only, and a count above
/// its ceiling fails also then.
/// </summary>
internal static class HostRatchets
{
    private static readonly object s_lock = new();

    private static readonly JsonSerializerOptions s_write = new() { WriteIndented = true };

    /// <summary>The path of the file with the ceilings.</summary>
    public static string FilePath => Path.Combine(RepoPaths.Goldens, "host-ratchets.json");

    /// <summary>Checks the counts of one ratchet against its ceilings.</summary>
    /// <param name="ratchet">The name of the ratchet, the key in the file.</param>
    /// <param name="perFile">The counts by project, then by file; every project of <see cref="HostProjects.Names"/> has a row.</param>
    /// <param name="fix">What a person does to remove the old form, for the failure message.</param>
    public static void Check(string ratchet, IReadOnlyDictionary<string, SortedDictionary<string, int>> perFile, string fix)
    {
        var counts = perFile.ToDictionary(static pair => pair.Key, static pair => pair.Value.Values.Sum(), StringComparer.Ordinal);

        lock (s_lock)
        {
            var all = Read();

            all.TryGetValue(ratchet, out SortedDictionary<string, int>? ceilings);

            if (GoldenFiles.Regenerating)
            {
                ceilings ??= new SortedDictionary<string, int>(StringComparer.Ordinal);

                foreach ((string project, int count) in counts)
                    ceilings[project] = ceilings.TryGetValue(project, out int ceiling) ? Math.Min(ceiling, count) : count;

                all[ratchet] = ceilings;
                Write(all);
            }

            var problems = new List<string>();

            foreach ((string project, int count) in counts.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                if (ceilings is null || !ceilings.TryGetValue(project, out int ceiling))
                {
                    problems.Add($"{ratchet}: {project} has no ceiling in {RepoPaths.Relative(FilePath)}. {Regenerate()}");
                }
                else if (count > ceiling)
                {
                    problems.Add($"{ratchet}: {project} has {count}, the ceiling is {ceiling}. {fix}{Environment.NewLine}{Describe(perFile[project])}");
                }
                else if (count < ceiling)
                {
                    problems.Add($"{ratchet}: {project} has {count} and the ceiling is {ceiling}: lower it. {Regenerate()}");
                }
            }

            Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
        }
    }

    private static string Regenerate()
        => $"Set {GoldenFiles.RegenerateVariable}=1 and run the test class, then commit {RepoPaths.Relative(FilePath)}.";

    private static string Describe(SortedDictionary<string, int> files)
        => string.Join(Environment.NewLine, files.Select(static pair => $"  {pair.Key}: {pair.Value}"));

    private static SortedDictionary<string, SortedDictionary<string, int>> Read()
    {
        var all = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);

        if (!File.Exists(FilePath))
            return all;

        using var document = JsonDocument.Parse(File.ReadAllText(FilePath));

        foreach (JsonProperty ratchet in document.RootElement.EnumerateObject())
        {
            var ceilings = new SortedDictionary<string, int>(StringComparer.Ordinal);

            foreach (JsonProperty project in ratchet.Value.EnumerateObject())
                ceilings[project.Name] = project.Value.GetInt32();

            all[ratchet.Name] = ceilings;
        }

        return all;
    }

    private static void Write(SortedDictionary<string, SortedDictionary<string, int>> all)
    {
        string text = JsonSerializer.Serialize(all, s_write).ReplaceLineEndings("\r\n") + "\r\n";

        RepoPaths.CreateDirectoryFor(FilePath);
        File.WriteAllText(FilePath, text, new UTF8Encoding(false));
    }
}
