using System.Collections.Generic;

namespace TombEditor.Extensions;

/// <summary>
/// What the editor found when it read the open level from a file. It tells of that moment: a problem that the user has solved since is still in it.
/// </summary>
/// <example>
/// Notes everything that a level lost, after it was imported:
/// <code>
/// if (await level.ReadAsync() is { LoadReport: { } report } content)
/// {
///     IEnumerable&lt;string&gt; files = content.Files.Where(file =&gt; file.Problem is not null).Select(file =&gt; $"{file.FileName}: {file.Problem}");
///
///     File.WriteAllLines(notes, report.Warnings.Concat(files));
/// }
/// </code>
/// </example>
public sealed record LevelLoadReport
{
    /// <summary>Gets whether a newer version of the editor has made the level. What this version does not know is missing, and the level cannot be saved.</summary>
    public bool IsFromNewerVersion { get; init; }

    /// <summary>Gets whether the file is damaged. The parts that could not be read are missing, and a save over the file loses them for good.</summary>
    public bool IsDamaged { get; init; }

    /// <summary>Gets what the editor changed because the version that saved the level used it differently, as a text for the user, or <see langword="null"/> when it changed nothing.</summary>
    public string? Repairs { get; init; }

    /// <summary>
    /// Gets what else was left out or could not be used, as texts for the user: the messages of the import of an old level, extensions with data in the level that do not run, and functions of nodes that no catalog has. The files
    /// that an opened level does not find are not here, but in <see cref="LevelContent.Files"/> with their <see cref="LevelFile.Problem"/>.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
