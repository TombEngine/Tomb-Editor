namespace SoundTool.Extensions;

/// <summary>
/// One change of a catalog. A later version can add some.
/// </summary>
public abstract record SoundChange
{
    private protected SoundChange()
    { }
}

/// <summary>
/// Adds a sound.
/// </summary>
/// <param name="Sound">The sound. No other sound may have its id after the edit.</param>
public sealed record AddSound(CatalogSound Sound) : SoundChange;

/// <summary>
/// Gives a sound other values. Change a copy of the sound that <see cref="IOpenCatalog.ReadAsync"/> gave; a value outside of its limits is refused, unless the sound has it already.
/// </summary>
/// <param name="Sound">The sound with its new values, and the id that it has.</param>
public sealed record SetSound(CatalogSound Sound) : SoundChange;

/// <summary>
/// Gives a sound another id.
/// </summary>
/// <param name="Id">The id that the sound has.</param>
/// <param name="NewId">The id that it gets. No other sound may have it after the edit.</param>
public sealed record ChangeSoundId(int Id, int NewId) : SoundChange;

/// <summary>
/// Deletes a sound. Its samples stay on the disk.
/// </summary>
/// <param name="Id">The id of the sound.</param>
public sealed record DeleteSound(int Id) : SoundChange;
