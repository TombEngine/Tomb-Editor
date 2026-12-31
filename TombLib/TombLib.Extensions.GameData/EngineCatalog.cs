using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombLib.Extensions.GameData;

/// <summary>
/// Tells extensions about the engines, from the specs and the catalogs of the engines.
/// </summary>
/// <remarks>
/// TombIDE needs the catalogs for nothing else, so it does not load them at its start: they are loaded when an extension asks for the first time. The other programs have loaded them by then.
/// </remarks>
public sealed class EngineCatalog : IEngineCatalog
{
    private readonly Lazy<Dictionary<string, EngineSpec>> _specs = new(static () => LoadSpecs().ToDictionary(static spec => GetName(spec.Version)));
    private readonly Lazy<IReadOnlyList<EngineInfo>> _engines = new(static () => [.. LoadSpecs().Select(CreateInfo)]);

    /// <inheritdoc />
    public IReadOnlyList<EngineInfo> Engines => _engines.Value;

    /// <inheritdoc />
    public IReadOnlyList<EngineSlot> GetSlots(string engine)
    {
        EngineSpec spec = GetSpec(engine);

        return
        [
            .. CreateSlots(WadObjectKind.Moveable, TrCatalog.GetAllMoveables(spec.Version)),
            .. CreateSlots(WadObjectKind.Static, TrCatalog.GetAllStatics(spec.Version)),
            .. CreateSlots(WadObjectKind.SpriteSequence, TrCatalog.GetAllSpriteSequences(spec.Version))
        ];
    }

    /// <inheritdoc />
    public IReadOnlyList<EngineState> GetStates(string engine, WadSlot slot)
    {
        EngineSpec spec = GetSpec(engine);

        return slot.Kind is WadObjectKind.Moveable
            ? [.. TrCatalog.GetStateNames(spec.Version, slot.Number).Select(static state => new EngineState((int)state.Key, state.Value))]
            : [];
    }

    /// <summary>
    /// Gets the name of an engine for extensions.
    /// </summary>
    /// <param name="version">The engine.</param>
    /// <returns>The name, which extensions compare with, so it does not change.</returns>
    public static string GetName(TRVersion.Game version)
        => version.ToString();

    private EngineSpec GetSpec(string engine)
        => _specs.Value.GetValueOrDefault(engine) ?? throw new ArgumentException($"There is no engine \"{engine}\".", nameof(engine));

    private static IEnumerable<EngineSpec> LoadSpecs()
    {
        // Without the files every answer would be wrong, so the question fails and says why.
        _ = DefaultPaths.CheckCatalog(DefaultPaths.EngineCatalogsDirectory, static message => throw new DirectoryNotFoundException(message));
        TrCatalog.EnsureLoaded(DefaultPaths.EngineCatalogsDirectory);

        return EngineSpec.All;
    }

    private static EngineInfo CreateInfo(EngineSpec spec) => new(GetName(spec.Version), spec.Name)
    {
        MaxRooms = GetLimit(spec, Limit.RoomMaxCount),
        MaxRoomSize = GetLimit(spec, Limit.RoomDimensions),
        MaxLightsInRoom = GetLimit(spec, Limit.RoomLightCount),
        MaxMoveables = GetLimit(spec, Limit.ItemMaxCount)
    };

    // The catalogs answer with the largest number for "none" and with no usable number for "unknown".
    private static int? GetLimit(EngineSpec spec, Limit limit)
        => spec.LimitOf(limit) is > 0 and < int.MaxValue and int number ? number : null;

    private static IEnumerable<EngineSlot> CreateSlots(WadObjectKind kind, IDictionary<uint, string> names)
        => names.Where(static pair => pair.Value is not null).OrderBy(static pair => pair.Key).Select(pair => new EngineSlot(new WadSlot(kind, pair.Key), pair.Value));
}
