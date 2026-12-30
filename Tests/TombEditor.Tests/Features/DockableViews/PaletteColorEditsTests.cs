using System.Numerics;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Tests.RoomStructureUndo;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews;

/// <summary>The color that the color picker starts with when it opens from the palette.</summary>
[TestClass]
[DoNotParallelize]
public sealed class PaletteColorEditsTests
{
    private static readonly Vector3 s_paletteColor = new(0.1f, 0.2f, 0.3f);

    // The color of an object goes up to 2, the one of the picker up to 1.
    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, 0.5f, 0.25f, 0.75f)]
    [DataRow(TRVersion.Game.TR4, 0.1f, 0.2f, 0.3f, DisplayName = "TR4: a moveable has no color for every mesh")]
    public void ThePickerStartsWithTheColorOfAMoveable(TRVersion.Game game, float red, float green, float blue)
    {
        using var scenario = new RoomStructureScenario(game);

        var moveable = new MoveableInstance { Color = new Vector3(1.0f, 0.5f, 1.5f) };
        scenario.Room1.AddObject(scenario.Level, moveable);

        AssertPickerStart(scenario, moveable, new Vector3(red, green, blue));
    }

    [TestMethod]
    public void ThePickerStartsWithTheColorOfALight()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Light.Color = new Vector3(1.0f, 0.5f, 1.5f);

        AssertPickerStart(scenario, scenario.Light, new Vector3(0.5f, 0.25f, 0.75f));
    }

    private static void AssertPickerStart(RoomStructureScenario scenario, ObjectInstance instance, Vector3 expected)
    {
        scenario.Workspace.Selection.SelectObject(instance);

        Assert.AreEqual(expected, scenario.Workspace.Get<PaletteColorEdits>().GetPickerStart(s_paletteColor));
    }
}
