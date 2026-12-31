#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks for steps between two floors that are lower than a quarter of a click at one corner and nothing at the other: the floors were meant to meet, and the game shows a thin wedge of wall texture between them.
/// </summary>
/// <remarks>
/// Such a step comes from a corner that was moved by a few units, or from two slopes that end at slightly different heights. A low step that is as high at both corners is one that somebody built, so it passes.
/// Engines whose collision knows whole clicks only are left to <see cref="WholeClicksCheck"/>, which finds every such height.
/// </remarks>
public sealed class ThinStepsCheck : ILevelCheck
{
    private static readonly FindingFormat s_found = new("ThinSteps.Found", "Two floors miss each other by less than a quarter of a click at one corner, so a thin strip of wall texture shows. The higher floor is that of {0}.");
    private static readonly FindingFormat s_level = new("ThinSteps.MakeLevel", "Give the corners of the two floors the same height there.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "thinSteps";

    private const int MaxListed = 3;
    private const float LowestStep = Level.FullClickHeight / 4.0f;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("ThinSteps.Name", "Thin steps");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("ThinSteps.Description",
        "Looks for two floors that meet at one corner of their edge and miss each other by a few units at the other, so a thin strip of wall texture shows.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        // A height between the clicks is a finding of its own in these engines.
        if (level.Settings.Engine.Sectors.HeightGrain != 1)
            return [];

        return level.ExistingRooms.Where(static room => !room.Properties.Hidden).Select(Check).OfType<LevelFinding>();
    }

    private static LevelFinding? Check(Room room)
    {
        SectorFaceIdentity[] steps = [.. FindThinSteps(room)];

        if (steps.Length == 0)
            return null;

        IReadOnlyList<LevelFindingPlace> places = LevelFindingPlace.OfSectors(steps.Select(static step => (step.Position, PlaceTexts.Face(step.Face))));
        VectorInt2[] sectors = places.Count == 0 ? [steps[0].Position] : [.. places.Select(static place => place.Sector).OfType<VectorInt2>()];

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sectors[0], s_found.With(PlaceTexts.Sectors(sectors, MaxListed)), s_level) { Places = places };
    }

    private static IEnumerable<SectorFaceIdentity> FindThinSteps(Room room)
    {
        foreach (RoomFace step in room.Plain.SortedFaces)
        {
            if (step.Id.TryGetSector(out SectorFaceIdentity face) && IsThinStep(room, face, step))
                yield return face;
        }
    }

    // The step between two floors is the lowest wall face of the higher sector. It is a triangle where the floors meet at one corner.
    private static bool IsThinStep(Room room, SectorFaceIdentity face, RoomFace step)
    {
        VectorInt2? beside = face.Face switch
        {
            SectorFace.Wall_PositiveX_QA => new VectorInt2(1, 0),
            SectorFace.Wall_NegativeX_QA => new VectorInt2(-1, 0),
            SectorFace.Wall_PositiveZ_QA => new VectorInt2(0, 1),
            SectorFace.Wall_NegativeZ_QA => new VectorInt2(0, -1),
            _ => null
        };

        if (beside is not { } offset || step.Shape != FaceShape.Triangle)
            return false;

        VectorInt2 other = face.Position + offset;

        if (room.CoordinateInvalid(other) || room.Sectors[face.Position.X, face.Position.Y].IsAnyWall || room.Sectors[other.X, other.Y].IsAnyWall
            || room.Sectors[face.Position.X, face.Position.Y].GetFaceTexture(face.Face).Texture is TextureInvisible)
            return false;

        float[] heights = [.. Enumerable.Range(step.FirstVertex, step.VertexCount).Select(vertex => room.Plain.Positions[vertex].Y)];

        return heights.Max() - heights.Min() < LowestStep;
    }
}
