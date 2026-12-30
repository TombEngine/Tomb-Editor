using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombLib.Extensions;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An extension as an author would write it, with the public library alone: it lays bumpy ground over the floors of a room and takes it away again.
/// </summary>
internal sealed class BumpyFloor(IOpenLevel level, ILevelAddedFaces addedFaces, ILevelEdits edits)
{
    private const int Parts = 4;
    private const int Step = 1024 / Parts;

    /// <summary>Covers each floor of a room with four by four quads whose inner corners are higher or lower.</summary>
    public async Task<LevelEditOutcome> AddAsync(RoomId room, CancellationToken cancellationToken)
    {
        if (await level.ReadSectorsAsync(room, cancellationToken) is not { } sectors)
            throw new InvalidOperationException("The room is gone.");

        LevelChange[] changes = [.. sectors.Sectors
            .Where(static sector => sector.Faces.Any(static face => face.Face.Kind == LevelFaceKind.Floor) && sector.Floor.Diagonal == SectorCorner.None)
            .Select(sector => new ChangeAddedFaces(room, sector.X, sector.Z, LevelFace.Floor, CreateGround(new Random((sector.X * 100) + sector.Z))))];

        return await edits.ApplyAsync(new LevelEdit("Add bumpy ground", changes) { ExpectedRevision = sectors.Revision }, cancellationToken);
    }

    /// <summary>Removes what this extension added to a room.</summary>
    public async Task<LevelEditOutcome> RemoveAsync(RoomId room, CancellationToken cancellationToken)
    {
        RoomAddedFaces added = await addedFaces.ReadAsync(room, cancellationToken) ?? throw new InvalidOperationException("The room is gone.");
        IEnumerable<LevelChange> changes = added.Sectors.Where(static sector => sector.IsOwn).Select(static sector => (sector.X, sector.Z, sector.Face)).Distinct()
            .Select(place => new ChangeAddedFaces(room, place.X, place.Z, place.Face, null));

        return await edits.ApplyAsync(new LevelEdit("Remove bumpy ground", [.. changes]) { ExpectedRevision = added.Revision }, cancellationToken);
    }

    private static AddedFaces CreateGround(Random random)
    {
        var corners = new List<AddedCorner>();
        var faces = new List<AddedFace>();

        for (int up = 0; up <= Parts; up++)
        {
            for (int along = 0; along <= Parts; along++)
            {
                // Those at the edge stay where they are, so that the ground meets that of the next sector.
                bool isInside = along is > 0 and < Parts && up is > 0 and < Parts;

                corners.Add(new AddedCorner(along * Step, up * Step) { OffsetY = isInside ? random.Next(-40, 80) : 0 });

                if (along == Parts || up == Parts)
                    continue;

                int first = (up * (Parts + 1)) + along;
                int above = first + Parts + 1;

                // Clockwise as seen from above.
                faces.Add(new AddedFace(first, above, above + 1, first + 1));
            }
        }

        return new AddedFaces(corners, faces) { CoversFace = true };
    }
}

/// <summary>What such an extension does to a level.</summary>
[TestClass]
[DoNotParallelize]
public sealed class BumpyFloorTests
{
    [TestMethod]
    public async Task TheGroundComesAndGoes()
    {
        using var rig = new SectorEditRig();
        var extension = new BumpyFloor(rig.Base.Extension, GetService<ILevelAddedFaces>(), GetService<ILevelEdits>());
        RoomId hall = rig.Base.IdOf(rig.Hall);

        LevelEditOutcome outcome = await extension.AddAsync(hall, CancellationToken.None);

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(0, outcome.MissingFaces.Count);

        // All eighteen by eighteen sectors but the three with a diagonal step or wall and the wall. A bent quad is two triangles.
        Assert.AreEqual(320, rig.Hall.Sectors.Cast<TombLib.LevelData.Sector>().Count(static sector => sector.Looks.AddedFaces.Length == 1));
        Assert.IsTrue(rig.Hall.Added!.Faces.Count > 320 * 16);
        Assert.IsTrue(rig.Hall.Added.Corners.All(static corner => corner.Normal.Y > 0.0f), "They are seen from above.");

        Assert.AreEqual(OutcomeKind.Done, (await extension.RemoveAsync(hall, CancellationToken.None)).Kind);
        Assert.IsNull(rig.Hall.Added);

        T GetService<T>() where T : class
            => TestSupport.ExtensionServiceAccess.GetForExtension<T>(rig.Base.Services);
    }
}
