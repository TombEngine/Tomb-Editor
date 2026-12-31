#nullable enable

namespace TombLib.Wad;

/// <summary>What happened to a part of a wad or a level while it was loaded as a <see cref="Wad2"/>.</summary>
public enum WadLoadNoteKind
{
    /// <summary>The file of a picture is missing or cannot be read, so the wad shows the copy that it keeps.</summary>
    MissingPicture,

    /// <summary>An object has the slot of another one, and the names of the wad do not tell its real slot, so it was left out.</summary>
    ObjectLeftOut,

    /// <summary>An object had the slot of another one, and got the one that its name belongs to.</summary>
    ObjectRenumbered,

    /// <summary>A command of an animation could not be read, so this one and those after it were left out.</summary>
    CommandsLeftOut
}

/// <summary>
/// Something that was left out or repaired while a wad was loaded, or a file that it misses.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="Message">It in an English sentence, as in the log.</param>
public sealed record WadLoadNote(WadLoadNoteKind Kind, string Message)
{
    /// <summary>Gets the slot of the object: the one that it has in the wad, or the one that the file gives it when it was left out. It is <see langword="null"/> when it is about no object.</summary>
    public IWadObjectId? Id { get; init; }

    /// <summary>Gets the number of the animation from 0, or <see langword="null"/>.</summary>
    public int? Animation { get; init; }

    /// <summary>Gets the full path of the file that is missing, or <see langword="null"/>.</summary>
    public string? File { get; init; }
}
