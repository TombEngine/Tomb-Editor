using TombEditor.Commands;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// A command that gives a room another size or its sectors other heights names the room and its geometry, also when it is undone, so an extension that keeps sectors knows which ones are old.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class RoomChangesTests
{
    private static readonly Dictionary<string, Action<RoomEditRig>> s_commands = new()
    {
        ["crop"] = static rig => rig.Base.Workspace.Get<RoomCropping>().Crop(rig.Hall, new RectangleInt2(2, 2, 19, 15), false),
        ["grow"] = static rig => rig.Base.Workspace.Get<RoomCropping>().Crop(rig.Hall, new RectangleInt2(-3, -1, 19, 22), true),
        ["crop with a flip room"] = static rig => rig.Base.Workspace.Get<RoomCropping>().Crop(rig.Flipped, new RectangleInt2(2, 2, 7, 6), false),
        ["merge"] = static rig => rig.Base.Workspace.Get<RoomMerging>().Merge([rig.Hall, rig.Next], static _ => true, static (_, _) => true),
        ["merge with a flip room"] = static rig => rig.Base.Workspace.Get<RoomMerging>().Merge([rig.Attic, rig.Loft], static _ => true, static (_, _) => true),
        ["split"] = static rig => rig.Base.Workspace.Get<RoomSplitting>().Split(rig.Hall, new RectangleInt2(8, 5, 12, 11)),
        ["split with a flip room"] = static rig => rig.Base.Workspace.Get<RoomSplitting>().Split(rig.Attic, new RectangleInt2(1, 1, 3, 3)),
        ["room below, which flattens the floor"] = static rig => rig.Base.Workspace.Get<AdjoiningRooms>().Make(
            rig.Hall, new SectorSelection { Region = new RectangleInt2(2, 2, 6, 4) }, PortalDirection.Floor, false, 1024, flattenArea: true),
        ["move"] = static rig => rig.Base.Workspace.Get<RoomServices>().Move([rig.Hall, rig.Next], new VectorInt3(3, 256, -2)),
        ["move at a portal"] = static rig => rig.Base.Workspace.Get<RoomServices>().Move([rig.Next], new VectorInt3(0, 512, 0)),
        ["rotate"] = static rig => rig.Base.Workspace.Get<RoomTransforms>().Transform([rig.Next], new RectTransformation { QuadrantRotation = 1 }, static _ => true),
        ["mirror"] = static rig => rig.Base.Workspace.Get<RoomTransforms>().Transform([rig.Attic], new RectTransformation { MirrorX = true }, static _ => true),
        ["delete"] = static rig => rig.Base.Workspace.Get<RoomDeletion>().Delete([rig.Next]),
        ["delete at a flip room"] = static rig => rig.Base.Workspace.Get<RoomDeletion>().Delete([rig.Loft])
    };

    [TestMethod]
    public void SectorsThatAreOthers_AreNamed()
        => Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, s_commands.SelectMany(static command => FindUnnamed(command.Key, command.Value))));

    private static List<string> FindUnnamed(string name, Action<RoomEditRig> run)
    {
        using var rig = new RoomEditRig();
        var unnamed = new List<string>();

        Check(name, () => run(rig));
        Check(name + ", undone", rig.Undo.Undo);
        Check(name + ", done again", rig.Undo.Redo);

        return unnamed;

        void Check(string step, Action act)
        {
            long revision = rig.Base.Extension.Revision;
            Dictionary<RoomId, string> before = ReadSectors(rig);

            act();

            LevelChanges changes = rig.Base.Extension.GetChangesSinceAsync(revision).Result!;

            foreach ((RoomId room, string now) in ReadSectors(rig))
            {
                if (before.TryGetValue(room, out string? was) && was != now && !(changes.Parts.HasFlag(LevelParts.RoomGeometry) && changes.Rooms.Contains(room)))
                    unnamed.Add($"{step}: {rig.Level.ExistingRooms.Single(existing => rig.IdOf(existing) == room).Name}, only {changes.Parts}");
            }
        }
    }

    // What the part for the geometry stands for.
    private static Dictionary<RoomId, string> ReadSectors(RoomEditRig rig)
        => rig.Level.ExistingRooms.ToDictionary(rig.IdOf, room =>
        {
            RoomSectors sectors = rig.Sectors.Read(room);

            return $"{sectors.Width} {sectors.Length} " + string.Join(' ', sectors.Sectors.Select(static sector => $"{sector.Kind} {sector.Floor} {sector.Ceiling} {string.Join(' ', sector.Faces.Select(static face => face.Face))}"));
        });
}
