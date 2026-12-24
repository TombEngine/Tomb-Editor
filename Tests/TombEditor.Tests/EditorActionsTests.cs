using TestSupport;
using TombEditor.Commands.Objects;
using TombEditor.Tests.RoomStructureUndo;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests;

/// <summary>
/// The commands that still live in <see cref="EditorActions"/> and that no other test class covers.
/// </summary>
[TestClass]
public sealed class EditorActionsTests
{
    [TestMethod]
    public void FindingAnImportedGeometry_PassesTheInstancesWithoutAModel()
    {
        using var scenario = new RoomStructureScenario();
        var geometry = new ImportedGeometry();
        var instance = new ImportedGeometryInstance { Model = geometry };

        scenario.Room0.AddObject(scenario.Level, new ImportedGeometryInstance());
        scenario.Room1.AddObject(scenario.Level, instance);

        ObjectInteractiveCommands.LocateImportedGeometry(scenario.Editor, geometry);

        Assert.AreSame(instance, scenario.Editor.SelectedObject);
    }

    [TestMethod]
    public void TheSoundsOfTheWads_AreThoseOfTheSettingsThatAreEdited()
    {
        using var scenario = new RoomStructureScenario();
        LevelSettings edited = scenario.Level.Settings.Clone();

        scenario.Level.Settings.Wads.Add(WadThatPlays(100));
        edited.Wads.Add(WadThatPlays(200));
        edited.SelectedSounds.Clear();

        EditorActions.AssignWadSounds(edited);

        CollectionAssert.AreEqual(new[] { 200 }, edited.SelectedSounds.ToArray(), "The wad that was added in the window counts, the one that was taken out does not.");
    }

    private static ReferencedWad WadThatPlays(short sound)
    {
        var animation = new WadAnimation();
        animation.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = sound });

        var moveable = new WadMoveable(WadMoveableId.Lara);
        moveable.Animations.Add(animation);

        var wad = new Wad2();
        wad.Moveables.Add(moveable.Id, moveable);

        return InMemoryWad.Create(wad);
    }
}
