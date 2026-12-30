using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Something that was missing, left out or repaired when WadTool loaded a wad (<see cref="OpenWad.LoadProblems"/>).
/// </summary>
/// <param name="Kind">
/// What happened, as a fixed name that an extension can go by: <c>NewerVersion</c> and <c>Damaged</c> for the whole file, <c>MissingPicture</c>, <c>ObjectLeftOut</c> for one that has the slot of another one,
/// <c>ObjectRenumbered</c> for such a one that went to the slot of its name, or <c>CommandsLeftOut</c> for commands of an animation. A later version can have more of them.
/// </param>
/// <param name="Message">What happened, in an English sentence.</param>
/// <example>
/// Asks before a save that would lose for good what could not be read:
/// <code>
/// OpenWad? wad = await wads.ReadAsync(WadPlace.Destination);
/// string[] lost = [.. wad?.LoadProblems.Where(problem =&gt; problem.Kind is not "MissingPicture").Select(problem =&gt; problem.Message) ?? []];
/// </code>
/// </example>
public sealed record WadLoadProblem(string Kind, string Message)
{
    /// <summary>Gets the slot of the object: the one that it has in the wad, or the one that the file gives it when it was left out. It is <see langword="null"/> when it is about no object.</summary>
    public WadSlot? Slot { get; init; }

    /// <summary>Gets the number of the animation from 0, or <see langword="null"/> when it is not about one.</summary>
    public int? Animation { get; init; }

    /// <summary>Gets the full path of the file that is missing, or <see langword="null"/>.</summary>
    public string? File { get; init; }
}
