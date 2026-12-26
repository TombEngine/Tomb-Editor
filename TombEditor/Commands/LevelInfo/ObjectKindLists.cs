#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;

namespace TombEditor.Commands.LevelInfo;

/// <summary>What <c>portals.list</c> answers.</summary>
/// <param name="Portals">The portals, by room and then by index.</param>
/// <param name="Total">The number of portals of the room or the level, on every page.</param>
/// <param name="Offset">The number of portals skipped before the page.</param>
/// <param name="Remaining">The number of portals after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record PortalListResult(
    [property: Description("The portals, by room in the order of the slots and then by index. A portal between two rooms is listed in each of them, once from each side.")] IReadOnlyList<PortalEntry> Portals,
    [property: Description("The number of portals of the room, or of the level without a room, on every page.")] int Total,
    [property: Description("The number of portals skipped before this page.")] int Offset,
    [property: Description("The number of portals after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>What <c>triggers.list</c> answers.</summary>
/// <param name="Triggers">The triggers, by room and then by index.</param>
/// <param name="Total">The number of triggers of the room or the level, on every page.</param>
/// <param name="Offset">The number of triggers skipped before the page.</param>
/// <param name="Remaining">The number of triggers after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record TriggerListResult(
    [property: Description("The triggers, by room in the order of the slots and then by index.")] IReadOnlyList<TriggerEntry> Triggers,
    [property: Description("The number of triggers of the room, or of the level without a room, on every page.")] int Total,
    [property: Description("The number of triggers skipped before this page.")] int Offset,
    [property: Description("The number of triggers after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>What <c>lights.list</c> answers.</summary>
/// <param name="Lights">The lights, by room and then by index.</param>
/// <param name="Total">The number of lights of the room or the level, on every page.</param>
/// <param name="Offset">The number of lights skipped before the page.</param>
/// <param name="Remaining">The number of lights after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record LightListResult(
    [property: Description("The lights, by room in the order of the slots and then by index.")] IReadOnlyList<LightEntry> Lights,
    [property: Description("The number of lights of the room, or of the level without a room, on every page.")] int Total,
    [property: Description("The number of lights skipped before this page.")] int Offset,
    [property: Description("The number of lights after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>What <c>volumes.list</c> answers.</summary>
/// <param name="Volumes">The volumes, by room and then by index.</param>
/// <param name="Total">The number of volumes of the room or the level, on every page.</param>
/// <param name="Offset">The number of volumes skipped before the page.</param>
/// <param name="Remaining">The number of volumes after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record VolumeListResult(
    [property: Description("The volumes, by room in the order of the slots and then by index.")] IReadOnlyList<VolumeEntry> Volumes,
    [property: Description("The number of volumes of the room, or of the level without a room, on every page.")] int Total,
    [property: Description("The number of volumes skipped before this page.")] int Offset,
    [property: Description("The number of volumes after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
