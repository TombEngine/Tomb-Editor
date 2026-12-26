#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Spatial;
using TombLib.LevelData.Building;

namespace TombEditor.Commands.Building;

/// <summary>What <c>build.stairs</c> and <c>build.slope</c> answer: the ramp as it was built. Heights are relative to the y of the room, as <c>sectors.get</c> gives them.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors of the ramp.</param>
/// <param name="Kind">What the ramp is.</param>
/// <param name="Up">The direction in which it rises.</param>
/// <param name="Rows">The number of rows along the way up.</param>
/// <param name="RisePerRow">The rise of each row.</param>
/// <param name="Base">The height it starts from.</param>
/// <param name="Top">The height it ends at.</param>
/// <param name="ApproachFloor">The floor just before the first row.</param>
/// <param name="ExitFloor">The floor just past the last row.</param>
/// <param name="LeastClearance">The least room between the new floor and the ceiling.</param>
/// <param name="Notes">What Lara meets at the ends, and what else to know.</param>
/// <param name="Limits">The movement limits the ramp was checked by.</param>
/// <param name="Fingerprint">The fingerprint of the sectors of the area.</param>
/// <param name="UntexturedFaces">The faces that the run left without a texture, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="ResizedFaces">The walls that kept their texture and got another size, and the squares that kept the half tile of a triangle, or <see langword="null"/> (then left out of the answer) when there are none.</param>
public sealed record RampAnswer(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors of the ramp, in the room.")] SectorRect Area,
    [property: Description("What the ramp is: stairs (flat steps Lara walks up), slope (an even slope she walks) or slideSlope (an even slope she slides down).")] RampKind Kind,
    [property: Description("The direction in which the ramp rises.")] Heading Up,
    [property: Description("The number of rows of sectors along the way up: one step each for stairs.")] int Rows,
    [property: Description("The rise of each row, in world units (256 per click): the height of a step, or the rise of the slope over one sector.")] int RisePerRow,
    [property: Description("The height that the ramp starts from, in world units relative to the y of the room: the floor before the first step, or the low edge of the slope.")] int Base,
    [property: Description("The height of the top step or of the high edge, in world units relative to the y of the room.")] int Top,
    [property: Description("The highest floor corner on the edge just before the first row, in world units relative to the y of the room; null when a wall or the border is there.")] int? ApproachFloor,
    [property: Description("The highest floor corner on the edge just past the last row, in world units relative to the y of the room; null when a wall or the border is there.")] int? ExitFloor,
    [property: Description("The least room between the new floor and the ceiling over the area, in world units; null when every sector is open upward through a ceiling portal.")] int? LeastClearance,
    [property: Description("What Lara meets at the ends of the ramp (steps that are climbs or drops) and what else to know, such as objects that kept their heights; empty when nothing.")] IReadOnlyList<string> Notes,
    [property: Description("The movement limits of Lara that the ramp was checked by.")] MovementLimits Limits,
    [property: Description("The fingerprint of the sectors of the area after the change, the same that sectors.get answers for the area.")] string Fingerprint,
    [property: Description(FaceTextureWatch.UntexturedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? UntexturedFaces = null,
    [property: Description(FaceTextureWatch.ResizedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? ResizedFaces = null);

/// <summary>What <c>build.pit</c> answers: the pit as it was built. Heights are relative to the y of the room.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors of the pit.</param>
/// <param name="Bottom">The height of the bottom.</param>
/// <param name="Depth">The depth below the floor around the pit.</param>
/// <param name="RimLowest">The lowest floor corner around the pit.</param>
/// <param name="RimHighest">The highest floor corner around the pit.</param>
/// <param name="CanClimbOut">Whether Lara can climb out.</param>
/// <param name="FallHurts">Whether a fall into the pit hurts Lara.</param>
/// <param name="Deadly">Whether the bottom kills Lara.</param>
/// <param name="Notes">What else to know.</param>
/// <param name="Limits">The movement limits the pit was judged by.</param>
/// <param name="Fingerprint">The fingerprint of the sectors of the area.</param>
/// <param name="UntexturedFaces">The faces that the run left without a texture, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="ResizedFaces">The walls that kept their texture and got another size, and the squares that kept the half tile of a triangle, or <see langword="null"/> (then left out of the answer) when there are none.</param>
public sealed record PitAnswer(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors of the pit, in the room.")] SectorRect Area,
    [property: Description("The height of the flat bottom, in world units relative to the y of the room.")] int Bottom,
    [property: Description("How far the bottom is below the lowest floor corner around the pit, in world units.")] int Depth,
    [property: Description("The lowest floor corner around the pit, in world units relative to the y of the room; null when no open floor is around it.")] int? RimLowest,
    [property: Description("The highest floor corner around the pit, in world units relative to the y of the room; null when no open floor is around it.")] int? RimHighest,
    [property: Description("Whether Lara can climb from the bottom onto the lowest floor around the pit.")] bool CanClimbOut,
    [property: Description("Whether a fall from the lowest floor around the pit to the bottom hurts Lara.")] bool FallHurts,
    [property: Description("Whether the bottom kills Lara (the death flag of its sectors).")] bool Deadly,
    [property: Description("What else to know, such as objects that kept their heights; empty when nothing.")] IReadOnlyList<string> Notes,
    [property: Description("The movement limits of Lara that the pit was judged by.")] MovementLimits Limits,
    [property: Description("The fingerprint of the sectors of the area after the change, the same that sectors.get answers for the area.")] string Fingerprint,
    [property: Description(FaceTextureWatch.UntexturedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? UntexturedFaces = null,
    [property: Description(FaceTextureWatch.ResizedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? ResizedFaces = null);

/// <summary>What <c>build.ledge</c> answers: the ledge as it was built. Heights are relative to the y of the room.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors of the ledge.</param>
/// <param name="Top">The height of the top.</param>
/// <param name="Height">The height above the floor around the ledge.</param>
/// <param name="Clearance">The least room over the top.</param>
/// <param name="Crawl">Whether Lara crawls on top.</param>
/// <param name="GetUp">What getting onto the ledge is for Lara.</param>
/// <param name="Notes">What else to know.</param>
/// <param name="Limits">The movement limits the ledge was checked by.</param>
/// <param name="Fingerprint">The fingerprint of the sectors of the area.</param>
/// <param name="UntexturedFaces">The faces that the run left without a texture, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="ResizedFaces">The walls that kept their texture and got another size, and the squares that kept the half tile of a triangle, or <see langword="null"/> (then left out of the answer) when there are none.</param>
public sealed record LedgeAnswer(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors of the ledge, in the room.")] SectorRect Area,
    [property: Description("The height of the flat top, in world units relative to the y of the room.")] int Top,
    [property: Description("How far the top is above the lowest floor corner around the ledge, in world units.")] int Height,
    [property: Description("The least room between the top and the ceiling, in world units; null when every sector is open upward through a ceiling portal.")] int? Clearance,
    [property: Description("Whether Lara has to crawl on top, the room there being less than her headroom.")] bool Crawl,
    [property: Description("What getting from the lowest floor around the ledge onto the top is for Lara: step (she walks up), climb, or tooHigh (out of her reach from the floor).")] FloorChange GetUp,
    [property: Description("What else to know, such as objects that kept their heights; empty when nothing.")] IReadOnlyList<string> Notes,
    [property: Description("The movement limits of Lara that the ledge was checked by.")] MovementLimits Limits,
    [property: Description("The fingerprint of the sectors of the area after the change, the same that sectors.get answers for the area.")] string Fingerprint,
    [property: Description(FaceTextureWatch.UntexturedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? UntexturedFaces = null,
    [property: Description(FaceTextureWatch.ResizedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? ResizedFaces = null);

/// <summary>What <c>build.corridor</c> answers: the new corridor room and the portals that join it.</summary>
/// <param name="Corridor">The corridor room as <c>rooms.get</c> reads it.</param>
/// <param name="Along">The direction from the first room to the second.</param>
/// <param name="Length">The length of the corridor.</param>
/// <param name="Width">The width of the corridor.</param>
/// <param name="Floor">The world height of its floor.</param>
/// <param name="Ceiling">The world height of its ceiling.</param>
/// <param name="FromOpening">The height of the opening into the first room.</param>
/// <param name="ToOpening">The height of the opening into the second room.</param>
/// <param name="Crawl">Whether Lara crawls through it.</param>
/// <param name="FromPortal">The portal of the first room into the corridor.</param>
/// <param name="ToPortal">The portal of the second room into the corridor.</param>
/// <param name="Notes">What Lara meets at the ends, and what else to know.</param>
/// <param name="Limits">The movement limits the corridor was checked by.</param>
/// <param name="UntexturedFaces">The faces that the run left without a texture, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="ResizedFaces">The walls that kept their texture and got another size, and the squares that kept the half tile of a triangle, or <see langword="null"/> (then left out of the answer) when there are none.</param>
public sealed record CorridorAnswer(
    [property: Description("The new corridor room as rooms.get reads it: its slot, position, size, portals and fingerprint. It takes the room type, ambient light and flags of the first room, as rooms.create-adjoining does.")] RoomDetailsResult Corridor,
    [property: Description("The direction from the first room to the second.")] Heading Along,
    [property: Description("The number of open sectors of the corridor along its way.")] int Length,
    [property: Description("The number of open sectors of the corridor across its way.")] int Width,
    [property: Description("The world height of the flat floor of the corridor (Y up, 256 per click).")] int Floor,
    [property: Description("The world height of the flat ceiling of the corridor.")] int Ceiling,
    [property: Description("The height of the opening between the first room and the corridor, in world units.")] int FromOpening,
    [property: Description("The height of the opening between the corridor and the second room, in world units.")] int ToOpening,
    [property: Description("Whether Lara has to crawl through the corridor.")] bool Crawl,
    [property: Description("The new portal of the first room into the corridor, with its address.")] PortalEntry FromPortal,
    [property: Description("The new portal of the second room into the corridor, with its address.")] PortalEntry ToPortal,
    [property: Description("What Lara meets at the ends (a step up or down between a room and the corridor) and what else to know; empty when nothing.")] IReadOnlyList<string> Notes,
    [property: Description("The movement limits of Lara that the corridor was checked by.")] MovementLimits Limits,
    [property: Description(FaceTextureWatch.UntexturedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? UntexturedFaces = null,
    [property: Description(FaceTextureWatch.ResizedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? ResizedFaces = null);

/// <summary>What <c>build.connect-rooms</c> answers: the portal on both sides.</summary>
/// <param name="Portal">The new portal of the first room.</param>
/// <param name="Opposite">The new portal of the second room.</param>
/// <param name="OpeningLowest">The least opening or gap over the portal.</param>
/// <param name="OpeningHighest">The greatest opening or gap over the portal.</param>
/// <param name="Notes">What Lara meets at the portal, and what else to know.</param>
/// <param name="Limits">The movement limits the portal was judged by.</param>
/// <param name="UntexturedFaces">The faces that the run left without a texture, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="ResizedFaces">The walls that kept their texture and got another size, and the squares that kept the half tile of a triangle, or <see langword="null"/> (then left out of the answer) when there are none.</param>
public sealed record ConnectRoomsAnswer(
    [property: Description("The new portal of the first room, with its address, direction and destination.")] PortalEntry Portal,
    [property: Description("The new portal of the second room, the other side of the same opening.")] PortalEntry Opposite,
    [property: Description("For a wall portal, the least height of the opening between the rooms over its rows, in world units; for a floor or ceiling portal, the least gap between the floor of the upper room and the ceiling of the lower one (0 where they meet).")] int OpeningLowest,
    [property: Description("For a wall portal, the greatest height of the opening; for a floor or ceiling portal, the greatest gap, in world units.")] int OpeningHighest,
    [property: Description("Whether Lara gets through the opening, gaps between the rooms, a water surface, and what else to know; empty when nothing.")] IReadOnlyList<string> Notes,
    [property: Description("The movement limits of Lara that the opening was judged by.")] MovementLimits Limits,
    [property: Description(FaceTextureWatch.UntexturedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? UntexturedFaces = null,
    [property: Description(FaceTextureWatch.ResizedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? ResizedFaces = null);

/// <summary>What <c>build.door</c> answers: the door, what opens it and the triggers.</summary>
/// <param name="Door">The new door.</param>
/// <param name="Opener">The new switch or key hole.</param>
/// <param name="Triggers">The new triggers.</param>
/// <param name="RotationY">The rotation of the door.</param>
/// <param name="Blocked">The sector that the door closes while shut.</param>
/// <param name="BlockedIsPortal">Whether that sector is a wall portal.</param>
/// <param name="Notes">What else to know.</param>
/// <param name="Limits">The movement limits the doorway was checked by.</param>
public sealed record DoorAnswer(
    [property: Description("The new door object with its address (room, index and the fingerprint of the object list of its room).")] ObjectResult Door,
    [property: Description("The new switch or key hole with its address; null for the opener trigger.")] ObjectResult? Opener,
    [property: Description("The new triggers with their addresses, types and targets: for a switch or a key hole, a switch or key trigger on its sector for the object itself, then a trigger for the door.")] IReadOnlyList<TriggerEntry> Triggers,
    [property: Description("The rotation of the door around the vertical axis, in degrees.")] float RotationY,
    [property: Description("The sector next to the door that the door closes while it is shut.")] SectorRef Blocked,
    [property: Description("Whether that sector is a wall portal, so the door closes the matching sector of the room beyond too.")] bool BlockedIsPortal,
    [property: Description("What else to know; empty when nothing.")] IReadOnlyList<string> Notes,
    [property: Description("The movement limits of Lara that the doorway was checked by.")] MovementLimits Limits);
