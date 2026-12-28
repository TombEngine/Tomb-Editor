using System.Numerics;
using TombEditor.Commands;
using TombEditor.Extensions;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using static TombEditor.Tests.ExtensionHosting.RoomEditRig;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// An edit of rooms and portals gives the level that the same work by hand gives, also after an undo and a redo.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class RoomEditsByHandTests
{
    private static readonly Dictionary<string, (Func<RoomEditRig, LevelChange[]> Edit, Action<RoomEditRig> ByHand)> s_pairs = new()
    {
        ["add"] = (
            static rig => [new AddRoom(default, 20, 20, Room.DefaultHeight)],
            static rig =>
            {
                rig.Base.Workspace.Get<RoomServices>().Add();

                // A save holds the selected room.
                rig.Base.Workspace.Selection.SelectRooms([rig.Hall]);
            }),
        ["copy"] = (
            static rig => [new CopyRoom(rig.IdOf(rig.Hall)), new CopyRoom(rig.IdOf(rig.Flipped))],
            static rig =>
            {
                rig.Base.Workspace.Get<NewRooms>().Copy(rig.Hall);
                rig.Base.Workspace.Get<NewRooms>().Copy(rig.Flipped);
            }),
        ["move two rooms with a portal between them"] = (
            static rig => [new MoveRoom(rig.IdOf(rig.Hall), From(rig.Hall, 3, 256, -2)), new MoveRoom(rig.IdOf(rig.Next), From(rig.Next, 3, 256, -2))],
            static rig => rig.Base.Workspace.Get<RoomServices>().Move([rig.Hall, rig.Next], new VectorInt3(3, 256, -2))),
        ["move a room up at its portal"] = (
            static rig => [new MoveRoom(rig.IdOf(rig.Next), From(rig.Next, 0, 512, 0))],
            static rig => rig.Base.Workspace.Get<RoomServices>().Move([rig.Next], new VectorInt3(0, 512, 0))),
        ["move by the flip room"] = (
            static rig => [new MoveRoom(rig.IdOf(rig.Flipped), From(rig.Attic, 1, 0, 1)), new MoveRoom(rig.IdOf(rig.Loft), From(rig.Loft, 1, 0, 1))],
            static rig => rig.Base.Workspace.Get<RoomServices>().Move([rig.Attic, rig.Loft], new VectorInt3(1, 0, 1))),
        ["grow with floors"] = (
            static rig => [new ResizeRoom(rig.IdOf(rig.Hall), new SectorArea(-3, -1, 23, 24)) { Fill = LevelSectorKind.Floor }],
            static rig => rig.Base.Workspace.Get<RoomCropping>().Crop(rig.Hall, new RectangleInt2(-3, -1, 19, 22), true)),
        ["crop to a part of a portal"] = (
            static rig => [new ResizeRoom(rig.IdOf(rig.Hall), new SectorArea(2, 4, 18, 12)) { WithPortals = true, WithTriggers = true }],
            static rig => rig.Base.Workspace.Get<RoomCropping>().Crop(rig.Hall, new RectangleInt2(2, 4, 19, 15), false)),
        ["crop a room with a flip room"] = (
            static rig => [new ResizeRoom(rig.IdOf(rig.Flipped), new SectorArea(2, 2, 6, 5)) { WithPortals = true, WithTriggers = true }],
            static rig => rig.Base.Workspace.Get<RoomCropping>().Crop(rig.Attic, new RectangleInt2(2, 2, 7, 6), false)),
        ["delete"] = (
            static rig => [new DeleteRoom(rig.IdOf(rig.Hall)) { WithPortals = true, WithTriggers = true }, new DeleteRoom(rig.IdOf(rig.Attic)) { WithPortals = true, WithTriggers = true }],
            static rig => rig.Base.Workspace.Get<RoomDeletion>().Delete([rig.Hall, rig.Attic])),
        ["add a flip room"] = (
            static rig => [new AddFlipRoom(rig.IdOf(rig.Hall), 2)],
            static rig => rig.Base.Workspace.Get<FlipRooms>().Make(rig.Hall, 2)),
        ["delete a flip room"] = (
            static rig => [new DeleteFlipRoom(rig.IdOf(rig.Attic))],
            static rig => rig.Base.Workspace.Get<FlipRooms>().Delete(rig.Attic)),
        ["add a portal"] = (
            static rig => [new AddPortal(rig.IdOf(rig.Hall), PortalSide.Floor, new SectorArea(9, 9, 3, 2), rig.IdOf(rig.Cellar))],
            static rig => rig.Base.Workspace.Get<SectorServices>().AddPortal(rig.Hall, new RectangleInt2(9, 9, 11, 10), rig.Cellar)),
        ["add a portal at a flip room"] = (
            static rig => [new AddPortal(rig.IdOf(rig.Loft), PortalSide.Floor, new SectorArea(5, 2, 2, 7), rig.IdOf(rig.Attic))],
            static rig => rig.Base.Workspace.Get<SectorServices>().AddPortal(rig.Loft, new RectangleInt2(5, 2, 6, 8), rig.Attic)),
        ["delete portals"] = (
            static rig => [new DeletePortal(rig.IdOf(rig.Door)), new DeletePortal(rig.IdOf(rig.Ladder)), new DeletePortal(rig.IdOf(rig.Loft.Portals.Single()))],
            static rig => rig.Base.Workspace.Get<ObjectDeletion>().Delete([rig.Door, rig.Ladder])),
        ["fill a portal"] = (
            static rig => [new ChangePortal(rig.IdOf(rig.Door)) { Opacity = LevelPortalOpacity.SolidFaces }],
            static rig => rig.Base.Workspace.Get<RoomPortals>().SetOpacity(rig.Door, PortalOpacity.SolidFaces)),
        ["settings"] = (
            static rig =>
            [
                new ChangeRoom(rig.IdOf(rig.Hall)) { Settings = new RoomSettings { AmbientLight = new Vector3(0.75f, 0.5f, 1.5f), Type = LevelRoomType.Water, Flags = LevelRoomFlags.Sky, PortalShade = LevelPortalShade.Sharp } },
                new ChangeRoom(rig.IdOf(rig.Flipped)) { Settings = new RoomSettings { Effect = LevelRoomEffect.Mist, EffectStrength = 3, Reverb = 2, IsHidden = true } }
            ],
            static rig =>
            {
                var edits = rig.Base.Workspace.Get<RoomOptionEdits>();

                edits.SetProperty(rig.Hall, static properties => properties.AmbientLight, static (properties, light) => properties.AmbientLight = light, new Vector3(0.75f, 0.5f, 1.5f));
                edits.SetType(rig.Hall, RoomType.Water, 0);
                edits.SetProperty(rig.Hall, static properties => properties.LightInterpolationMode, static (properties, shade) => properties.LightInterpolationMode = shade, RoomLightInterpolationMode.NoInterpolate);
                rig.Base.Workspace.Get<RoomPropertyServices>().ToggleFlag(rig.Hall, RoomFlag.Skybox);
                edits.SetProperty(rig.Flipped, static properties => properties.LightEffect, static (properties, effect) => properties.LightEffect = effect, RoomLightEffect.Mist);
                edits.SetProperty(rig.Flipped, static properties => properties.LightEffectStrength, static (properties, strength) => properties.LightEffectStrength = strength, (byte)3);
                edits.SetProperty(rig.Flipped, static properties => properties.Reverberation, static (properties, reverb) => properties.Reverberation = reverb, (byte)2);
                rig.Base.Workspace.Get<RoomPropertyServices>().ToggleFlag(rig.Flipped, RoomFlag.Hidden);
            }),
        ["swap the number of a flipmap"] = (
            static rig => [new ChangeRoom(rig.IdOf(rig.Flipped)) { FlipMap = 7 }],
            static rig =>
            {
                rig.Undo.PushAlternateGroupChanged(rig.Attic, rig.Flipped);
                rig.Attic.AlternateGroup = rig.Flipped.AlternateGroup = 7;
            })
    };

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnEditIsTheSameAsTheWorkByHand(TRVersion.Game version)
    {
        List<string> failures = [];

        foreach ((string name, var pair) in s_pairs)
        {
            using var edited = new RoomEditRig(version);
            using var worked = new RoomEditRig(version);

            Assert.AreEqual(edited.Save(), worked.Save(), "The levels start the same.");

            string before = edited.Show();
            LevelEditOutcome outcome = edited.Apply(pair.Edit(edited));
            string saved = edited.Save();
            string after = edited.Show();

            pair.ByHand(worked);

            string byHand = worked.Save();

            edited.Undo.Undo();

            string undone = edited.Show();
            bool isWhole = !edited.Undo.UndoPossible;

            edited.Undo.Redo();

            string redone = edited.Show();

            (string What, bool IsRight)[] results =
            [
                ($"applied: {outcome.Kind} {outcome.Reason}", outcome.Kind == LevelEditOutcomeKind.Applied),
                ("changed", before != after),
                ("as by hand", byHand == saved),
                ("drawn as by hand", worked.Show() == after),
                ("undone", before == undone),
                ("one step", isWhole),
                ("done again", after == redone),
                ("loaded again", edited.SaveAndLoad() == Describe(edited.Level))
            ];

            failures.AddRange(results.Where(static result => !result.IsRight).Select(result => $"{name}: not {result.What}"));
        }

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, failures));
    }
}
