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
/// <remarks>
/// A sum over a project hides a slice that removes forms from one file and adds as many to another, so the file has a ceiling too, in the
/// <c>Files</c> section of the same file: the count of each file at the last regeneration. A file that is not in the section has the ceiling 0, so a
/// form in a new file fails, and regenerating does not add it; a file whose count reached 0 leaves the section.
/// </remarks>
internal static class HostRatchets
{
    private static readonly object s_lock = new();

    private static readonly JsonSerializerOptions s_write = new() { WriteIndented = true };

    // The section of the per-file ceilings; the other properties of the file are ratchets, with a ceiling for each project.
    private const string FilesSection = "Files";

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
            (var all, var allFiles) = Read();

            all.TryGetValue(ratchet, out SortedDictionary<string, int>? ceilings);
            allFiles.TryGetValue(ratchet, out SortedDictionary<string, int>? fileCeilings);

            if (GoldenFiles.Regenerating)
            {
                ceilings ??= new SortedDictionary<string, int>(StringComparer.Ordinal);

                foreach ((string project, int count) in counts)
                    ceilings[project] = ceilings.TryGetValue(project, out int ceiling) ? Math.Min(ceiling, count) : count;

                all[ratchet] = ceilings;
                fileCeilings = LowerFileCeilings(fileCeilings, perFile);
                allFiles[ratchet] = fileCeilings;
                Write(all, allFiles);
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

            problems.AddRange(CheckFiles(ratchet, perFile, fileCeilings, fix));

            Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
        }
    }

    // The first regeneration of a ratchet records every file that has a count. After that a file keeps its entry while it has a count, at most the
    // recorded one, and a file that is not recorded does not get one: its form has to go, not to be blessed.
    private static SortedDictionary<string, int> LowerFileCeilings(
        SortedDictionary<string, int>? recorded, IReadOnlyDictionary<string, SortedDictionary<string, int>> perFile)
    {
        var current = perFile.Values.SelectMany(static files => files).Where(static pair => pair.Value > 0).ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        var lowered = new SortedDictionary<string, int>(StringComparer.Ordinal);

        foreach ((string file, int count) in current)
        {
            if (recorded is null)
                lowered[file] = count;
            else if (recorded.TryGetValue(file, out int ceiling))
                lowered[file] = Math.Min(ceiling, count);
        }

        return lowered;
    }

    private static List<string> CheckFiles(
        string ratchet, IReadOnlyDictionary<string, SortedDictionary<string, int>> perFile, SortedDictionary<string, int>? fileCeilings, string fix)
    {
        var problems = new List<string>();

        if (fileCeilings is null)
        {
            problems.Add($"{ratchet}: the {FilesSection} section of {RepoPaths.Relative(FilePath)} has no ceilings of the files. {Regenerate()}");

            return problems;
        }

        foreach ((string project, SortedDictionary<string, int> files) in perFile.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            foreach ((string file, int count) in files.Where(static pair => pair.Value > 0))
            {
                if (!fileCeilings.TryGetValue(file, out int ceiling))
                    problems.Add($"{ratchet}: {file} ({project}) has {count} and had none at the last regeneration: a form that moved here from another file is still a form. {fix}");
                else if (count > ceiling)
                    problems.Add($"{ratchet}: {file} ({project}) has {count}, the ceiling of the file is {ceiling}. {fix}");
            }
        }

        return problems;
    }

    private static string Regenerate()
        => $"Set {GoldenFiles.RegenerateVariable}=1 and run the test class, then commit {RepoPaths.Relative(FilePath)}.";

    private static string Describe(SortedDictionary<string, int> files)
        => string.Join(Environment.NewLine, files.Select(static pair => $"  {pair.Key}: {pair.Value}"));

    private static (SortedDictionary<string, SortedDictionary<string, int>> Projects, SortedDictionary<string, SortedDictionary<string, int>> Files) Read()
    {
        var all = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
        var files = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);

        if (!File.Exists(FilePath))
            return (all, files);

        using var document = JsonDocument.Parse(File.ReadAllText(FilePath));

        foreach (JsonProperty section in document.RootElement.EnumerateObject())
        {
            if (section.Name == FilesSection)
            {
                foreach (JsonProperty ratchet in section.Value.EnumerateObject())
                    files[ratchet.Name] = ReadCounts(ratchet.Value);
            }
            else
            {
                all[section.Name] = ReadCounts(section.Value);
            }
        }

        return (all, files);
    }

    private static SortedDictionary<string, int> ReadCounts(JsonElement element)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);

        foreach (JsonProperty entry in element.EnumerateObject())
            counts[entry.Name] = entry.Value.GetInt32();

        return counts;
    }

    private static void Write(SortedDictionary<string, SortedDictionary<string, int>> all, SortedDictionary<string, SortedDictionary<string, int>> files)
    {
        var document = new SortedDictionary<string, object>(StringComparer.Ordinal);

        foreach ((string ratchet, SortedDictionary<string, int> ceilings) in all)
            document[ratchet] = ceilings;

        document[FilesSection] = files;

        string text = JsonSerializer.Serialize(document, s_write).ReplaceLineEndings("\r\n") + "\r\n";

        RepoPaths.CreateDirectoryFor(FilePath);
        File.WriteAllText(FilePath, text, new UTF8Encoding(false));
    }
}
