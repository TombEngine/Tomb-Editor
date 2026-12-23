#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>Which files belong to a level of an engine, and which files of the suite a new level starts with.</summary>
public sealed record FileRules
{
    /// <summary>Gets the extension of a compiled level file, with its dot.</summary>
    public required string LevelExtension { get; init; }

    /// <summary>Gets a value indicating whether a level names the folder of its script (<see cref="LevelSettings.ScriptDirectory"/>).</summary>
    public required bool HasScriptDirectory { get; init; }

    /// <summary>Gets a value indicating whether a level names its Lua script (<see cref="LevelSettings.TenLuaScriptFile"/>).</summary>
    public required bool HasLuaScript { get; init; }

    /// <summary>Gets the sound catalog that a new level gets, as a path below the folder of the catalogs, or <see langword="null"/> for none.</summary>
    public required string? SoundCatalog { get; init; }

    /// <summary>Gets the folder of the sound samples that come with the editor, as a name below the folder of the samples, or <see langword="null"/> for none.</summary>
    public required string? SampleFolder { get; init; }
}
