#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines.Specs;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines;

/// <summary>
/// What one engine can do, by topic. Code that depends on the engine asks its spec by the name of the question, and does not compare game versions.
/// </summary>
/// <remarks>
/// Each engine has a file in <c>Specs/</c>. Every answer is <see langword="required"/>, so a new question does not compile until TR1 to TR5 and Tomb Engine have answered it; an engine that builds
/// on another one names only what it does differently. An answer that depends on the options of the level takes the level settings.
/// </remarks>
public sealed record EngineSpec
{
    /// <summary>Gets the engine that this is the spec of.</summary>
    public required TRVersion.Game Version { get; init; }

    /// <summary>Gets the name of the engine in a text for the user.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the file of <c>docs/engine-guides</c> that tells an agent what the engine can do, or <see langword="null"/> without one.</summary>
    public required string? AgentGuide { get; init; }

    /// <summary>Gets what the rooms can have.</summary>
    public required RoomRules Rooms { get; init; }

    /// <summary>Gets what the sectors can have, and how the collision holds them.</summary>
    public required SectorRules Sectors { get; init; }

    /// <summary>Gets what Lara can do by herself.</summary>
    public required LaraRules Lara { get; init; }

    /// <summary>Gets what the lights do.</summary>
    public required LightRules Lights { get; init; }

    /// <summary>Gets what the cameras, the flyby cameras and the sinks can have.</summary>
    public required CameraRules Cameras { get; init; }

    /// <summary>Gets what the textures can have.</summary>
    public required TextureRules Textures { get; init; }

    /// <summary>Gets which options of the level settings do anything.</summary>
    public required OptionRules Options { get; init; }

    /// <summary>Gets what the moveables, static meshes, room sprites and portals can have.</summary>
    public required ObjectRules Objects { get; init; }

    /// <summary>Gets what the objects of a wad can have, and which slots are known by number.</summary>
    public required WadRules Wads { get; init; }

    /// <summary>Gets what the triggers can be.</summary>
    public required TriggerRules Triggers { get; init; }

    /// <summary>Gets what the sounds need in a level.</summary>
    public required SoundRules Sounds { get; init; }

    /// <summary>Gets which files belong to a level.</summary>
    public required FileRules Files { get; init; }

    /// <summary>Gets how the enemies find their way.</summary>
    public required EnemyRules Enemies { get; init; }

    /// <summary>
    /// Gets the engine whose level file this one reads. TRX reads the file of the game that it extends, and what it adds to that game travels beside the file, so the code that writes a level file asks
    /// this engine what the file can hold. Every other engine has a file of its own.
    /// </summary>
    public EngineSpec LevelFileEngine
        => Version.IsTRX() ? Of(Version.Native()) : this;

    /// <summary>
    /// Gets the limits that the spec names itself. They count before the number of the engine catalogs, whose files are not edited here: <see cref="TrCatalog.GetLimit"/> gives a TRX game the
    /// limits of its classic game where the catalog of TRX has none.
    /// </summary>
    public IReadOnlyDictionary<Limit, int> OwnLimits { get; init; } = new Dictionary<Limit, int>();

    /// <summary>Gets the limits that a level is built against: <see cref="OwnLimits"/>, and the engine catalogs for the rest, which must be loaded. A limit that the engine does not have is <see langword="null"/>.</summary>
    public EngineLimits Limits
        => EngineLimits.Read(this);

    /// <summary>Gets a limit as a number, from <see cref="OwnLimits"/> or else from the engine catalogs, for code that compares with it or checks sizes against it.</summary>
    /// <param name="limit">The limit.</param>
    /// <returns>The number; <see cref="int.MaxValue"/> where the engine has none.</returns>
    public int LimitOf(Limit limit)
        => OwnLimits.TryGetValue(limit, out int own) ? own : TrCatalog.GetLimit(Version, limit);

    /// <summary>Tells whether the moveables of a wad get other slots in a wad of this engine, because only one of the two engines has the slots of Tomb Engine.</summary>
    /// <param name="source">The game version of the wad that the moveables come from.</param>
    /// <returns><see langword="true"/> when <see cref="FindMoveableSlots"/> tells the slots.</returns>
    public bool RemapsSlotsOf(TRVersion.Game source)
        => Wads.HasTombEngineSlots != OfOrUnknown(source).Wads.HasTombEngineSlots;

    /// <summary>Finds the slots of this engine that the catalogs name for a moveable of another engine, when <see cref="RemapsSlotsOf"/> is true for that engine.</summary>
    /// <param name="source">The game version of the wad that the moveable comes from.</param>
    /// <param name="slot">The slot of the moveable there.</param>
    /// <returns>The slots, of which the first is the usual one. There are none when this engine has no such object.</returns>
    public IReadOnlyList<uint> FindMoveableSlots(TRVersion.Game source, uint slot)
        => Wads.HasTombEngineSlots ? TrCatalog.GetMoveableTombEngineSlots(source, slot) : TrCatalog.GetMoveableSlotsOfTombEngine(Version, slot);

    /// <summary>Tells whether a level of this engine is made for the wads of a game version. TRX takes the wads of the game that it extends, and TRNG those of TR4.</summary>
    /// <param name="wad">The game version of the wad.</param>
    /// <returns><see langword="true"/> when both belong to the same game.</returns>
    public bool TakesWadsOf(TRVersion.Game wad)
        => Version.Native() == wad.Native();

    /// <summary>Gets the specs of all engines, in the order of their numbers.</summary>
    public static IEnumerable<EngineSpec> All
        => TRVersion.AllVersions.Select(Of);

    /// <summary>Gives the spec of an engine.</summary>
    /// <param name="version">The engine.</param>
    /// <returns>The spec; the same object on every call.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value names no engine; ask <see cref="OfOrUnknown"/> for a value that was read from a file.</exception>
    public static EngineSpec Of(TRVersion.Game version) => version switch
    {
        TRVersion.Game.TR1 => Tr1.Spec,
        TRVersion.Game.TR2 => Tr2.Spec,
        TRVersion.Game.TR3 => Tr3.Spec,
        TRVersion.Game.TR4 => Tr4.Spec,
        TRVersion.Game.TR5 => Tr5.Spec,
        TRVersion.Game.TR1X => Tr1X.Spec,
        TRVersion.Game.TR2X => Tr2X.Spec,
        TRVersion.Game.TR3X => Tr3X.Spec,
        TRVersion.Game.TRNG => Trng.Spec,
        TRVersion.Game.TRNGCE => TrngCommunityEdition.Spec,
        TRVersion.Game.TombEngine => TombEngine.Spec,
        _ => throw new ArgumentOutOfRangeException(nameof(version), version, "No engine has this number.")
    };

    /// <summary>Gives the spec of a version that was read from a file, which can hold any number: a level or a wad that is damaged or comes from a newer version of the suite still opens.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The spec of the engine, or what the editors offer for a number that names none.</returns>
    public static EngineSpec OfOrUnknown(TRVersion.Game version)
        => Enum.IsDefined(version) ? Of(version) : UnknownEngine.SpecOf(version);
}
