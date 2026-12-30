#nullable enable

using System.Collections.Generic;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>
/// What the editors offer for a number that names no engine, which only a damaged file or a file of a newer version of the suite holds. It is little more than Tomb Raider, so that the file
/// opens and can be given an engine.
/// </summary>
internal static class UnknownEngine
{
    /// <summary>Gives the spec of a number that names no engine.</summary>
    /// <param name="version">The number.</param>
    /// <returns>The spec, which answers for the limits as the catalogs do for that number.</returns>
    public static EngineSpec SpecOf(TRVersion.Game version) => Tr1.Spec with
    {
        Version = version,
        Name = version.ToString(),
        OwnLimits = new Dictionary<Limit, int>(),

        Rooms = Tr1.Spec.Rooms with
        {
            HasLightEffect = true,
            IgnoresLightEffect = false,
            MaxFlipGroup = static _ => 14,
            FlipsAllRooms = static _ => false,
            MaxFlipGroupInRoomPanel = 14,
            HasSkyAndOutside = true
        },

        Sectors = Tr1.Spec.Sectors with
        {
            HasClimbing = true
        },

        Lara = Tr1.Spec.Lara with
        {
            CanCrawl = true,
            StartsWithCrawling = true
        },

        Lights = Tr1.Spec.Lights with
        {
            RoomLightDepth = static _ => LightColorDepth.Full,
            ObjectColorDepth = LightColorDepth.Bits15
        },

        Fog = Tr1.Spec.Fog with { DistanceFormula = DistanceFogFormula.FadesByDepth },

        Textures = Tr1.Spec.Textures with
        {
            HasDoubleSidedFaces = true,
            HasFaceForEachSide = false
        },

        // What is known of the original program only.
        Objects = Tr1.Spec.Objects with
        {
            MaxStaticSlot = null,
            NeedsLightForSpritePickups = false
        },

        Triggers = Tr1.Spec.Triggers with
        {
            Types = TriggerRules.ClassicTypes,
            MisreadTypes = [],
            MaxFlipMap = null,
            FlippingEffects = [],
            FlippingSlots = [],
            CarryingSlots = [],
            HarmlessFlipEffects = null,
            NeedsFlipForEffects = false,
            IgnoresTimerOfEffects = false,
            FinishesToNextLevelOnly = false,
            HasFixedLevelOrder = false
        },

        Files = Tr1.Spec.Files with
        {
            LevelExtension = ".tr4",
            SoundCatalog = null,
            SampleFolder = null
        },

        // Nothing is known about the enemies of an engine that is not known.
        Enemies = Tr1.Spec.Enemies with { Movements = EnemyMovementTables.None }
    };
}
