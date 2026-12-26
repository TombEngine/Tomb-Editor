#nullable enable

using System;

namespace TombLib.LevelData.Texturing;

/// <summary>The kinds of faces of a sector.</summary>
[Flags]
public enum FaceSurfaces
{
    /// <summary>No face.</summary>
    None = 0,

    /// <summary>The two triangles of the floor.</summary>
    Floor = 1,

    /// <summary>The two triangles of the ceiling.</summary>
    Ceiling = 2,

    /// <summary>The wall faces.</summary>
    Wall = 4,

    /// <summary>Every face.</summary>
    All = Floor | Ceiling | Wall
}

/// <summary>Which floor and ceiling faces a rule takes by their slope.</summary>
public enum FaceSlope
{
    /// <summary>Every face, flat or sloped.</summary>
    Any,

    /// <summary>The flat faces: every corner at the same height.</summary>
    Flat,

    /// <summary>The sloped faces, steep or not.</summary>
    Sloped,

    /// <summary>
    /// The steep faces, on which Lara slides: tilted by more than two clicks (512 units) along X or along Z across one sector (1024 units), in TombEngine by 36 degrees or more.
    /// </summary>
    Steep
}

/// <summary>Which floor and ceiling faces a rule takes by the portal under or over them.</summary>
public enum FaceOpening
{
    /// <summary>Every face.</summary>
    Any,

    /// <summary>The faces that open into another room: the water surface of a pool, for example.</summary>
    Portal,

    /// <summary>The faces that do not, the solid triangle beside a portal that covers only half a sector among them.</summary>
    Solid
}

/// <summary>Which of the two triangles of a floor or a ceiling a rule takes.</summary>
public enum FaceHalf
{
    /// <summary>Both.</summary>
    Any,

    /// <summary>The higher one, only where one is higher: the top of a triangular step on a floor.</summary>
    Higher,

    /// <summary>The lower one, only where one is lower.</summary>
    Lower
}

/// <summary>The parts of a wall, from the floor up.</summary>
[Flags]
public enum WallParts
{
    /// <summary>No part.</summary>
    None = 0,

    /// <summary>The step of the floor: the QA face and the faces of the extra floor splits.</summary>
    FloorStep = 1,

    /// <summary>The face between the floor and the ceiling: the face of a wall.</summary>
    Middle = 2,

    /// <summary>The step of the ceiling: the WS face and the faces of the extra ceiling splits.</summary>
    CeilingStep = 4,

    /// <summary>Every part.</summary>
    All = FloorStep | Middle | CeilingStep
}

/// <summary>The sides of a sector that a wall face can be on.</summary>
[Flags]
public enum WallSides
{
    /// <summary>No side.</summary>
    None = 0,

    /// <summary>The side towards positive Z (north on the 2D map).</summary>
    PositiveZ = 1,

    /// <summary>The side towards negative Z (south).</summary>
    NegativeZ = 2,

    /// <summary>The side towards positive X (east).</summary>
    PositiveX = 4,

    /// <summary>The side towards negative X (west).</summary>
    NegativeX = 8,

    /// <summary>The diagonal of a diagonal wall or step.</summary>
    Diagonal = 16,

    /// <summary>Every side.</summary>
    All = PositiveZ | NegativeZ | PositiveX | NegativeX | Diagonal
}

/// <summary>
/// A rule that picks faces of the sectors of a room for texturing: the kinds of faces, and for the floors and the ceilings their slope, their portals and their halves, for the walls their parts and sides.
/// </summary>
/// <param name="Surfaces">The kinds of faces.</param>
/// <param name="Slope">Which floor and ceiling faces to take by their slope.</param>
/// <param name="Parts">Which parts of the walls to take.</param>
/// <param name="Sides">Which sides of the walls to take.</param>
/// <param name="Opening">Which floor and ceiling faces to take by their portal.</param>
/// <param name="Half">Which triangles of the floors and the ceilings to take.</param>
public sealed record FaceRule(
    FaceSurfaces Surfaces,
    FaceSlope Slope = FaceSlope.Any,
    WallParts Parts = WallParts.All,
    WallSides Sides = WallSides.All,
    FaceOpening Opening = FaceOpening.Any,
    FaceHalf Half = FaceHalf.Any);
