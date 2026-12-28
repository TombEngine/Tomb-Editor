using System.Reflection;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class RoomOptionsUndoTests
{
    private NoApplicationScope? _headless;

    public static IEnumerable<object[]> PropertyWrites =>
    [
        Write("Skybox", static vm => vm.Skybox = true),
        Write("Wind", static vm => vm.Wind = true),
        Write("Damage", static vm => vm.Damage = true),
        Write("Cold", static vm => vm.Cold = true),
        Write("NoPathfinding", static vm => vm.NoPathfinding = true),
        Write("NoLensflare", static vm => vm.NoLensflare = true),
        Write("NoCaustics", static vm => vm.NoCaustics = true),
        Write("RoomType", static vm => vm.SelectedRoomType = 1),
        Write("Reverb", static vm => vm.SelectedReverb = 2),
        Write("PortalShade", static vm => vm.SelectedPortalShade = 1),
        Write("Effect", static vm => vm.SelectedEffect = 2),
        Write("EffectStrength", static vm => vm.EffectStrength = 3),
        Write("Tags", static vm => vm.Tags = "Alpha beta")
    ];

    // The view model asks WPFUtils for the owner window; the scope hides the application of the view tests, so that it runs headless in every run.
    [TestInitialize]
    public void HideTheApplicationOfTheViewTests()
        => _headless = new NoApplicationScope();

    [TestCleanup]
    public void ShowTheApplicationOfTheViewTests()
        => _headless?.Dispose();

    [DataTestMethod]
    [DynamicData(nameof(PropertyWrites))]
    public void PropertyWriteUndoesAndRedoes(string name, object write)
    {
        using var workspace = Workspace.Create();
        var viewModel = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());
        var room = workspace.Room;

        string before = Describe(room.Properties);

        ((Action<RoomOptionsViewModel>)write)(viewModel);

        string after = Describe(room.Properties);

        Assert.AreNotEqual(before, after, name);
        Assert.IsTrue(workspace.Undo.UndoPossible, name);

        workspace.Undo.Undo();

        Assert.AreEqual(before, Describe(room.Properties), name);
        Assert.IsFalse(workspace.Undo.UndoPossible, name);
        Assert.IsTrue(workspace.Undo.RedoPossible, name);

        workspace.Undo.Redo();

        Assert.AreEqual(after, Describe(room.Properties), name);
        Assert.IsTrue(workspace.Undo.UndoPossible, name);
        Assert.IsFalse(workspace.Undo.RedoPossible, name);
    }

    [DataTestMethod]
    [DynamicData(nameof(PropertyWrites))]
    public void WritingTheSameValueAgainPushesNothing(string name, object write)
    {
        using var workspace = Workspace.Create();
        var viewModel = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());

        ((Action<RoomOptionsViewModel>)write)(viewModel);
        workspace.Undo.Undo();
        workspace.Undo.Redo();
        workspace.Undo.UndoClear();
        workspace.Undo.RedoClear();

        ((Action<RoomOptionsViewModel>)write)(viewModel);

        Assert.IsFalse(workspace.Undo.UndoPossible, name);
    }

    /// <summary>The undo of a crop puts back the rooms beside the cropped one too, with what they had then.</summary>
    [TestMethod]
    public void OptionsOfARoomBesideACroppedOne_GoWithTheUndoOfBoth()
    {
        using var scenario = new RoomStructureScenario();
        RoomProperties properties = scenario.Room0.Properties;
        string before = Describe(properties);

        scenario.Workspace.Get<RoomCropping>().Crop(scenario.Room1, new RectangleInt2(0, 0, 14, 19), useFloor: false);
        scenario.Workspace.Undo.PushRoomPropertiesChanged(scenario.Room0);
        (properties.Locked, properties.FlagCold, properties.Tags) = (true, true, ["dark"]);

        string after = Describe(properties);

        for (int i = 0; i < 2; i++)
        {
            scenario.Workspace.Undo.Undo();
            Assert.AreEqual(before, Describe(scenario.Room0.Properties));
            scenario.Workspace.Undo.Undo();
            Assert.AreEqual(before, Describe(scenario.Room0.Properties));
            scenario.Workspace.Undo.Redo();
            Assert.AreEqual(before, Describe(scenario.Room0.Properties));
            scenario.Workspace.Undo.Redo();
            Assert.AreEqual(after, Describe(scenario.Room0.Properties));
        }
    }

    [TestMethod]
    public void NormalizedTagsThatEqualTheCurrentTagsPushNothing()
    {
        using var workspace = Workspace.Create();
        var viewModel = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());

        viewModel.Tags = "alpha beta";
        workspace.Undo.UndoClear();

        viewModel.Tags = "  ALPHA   beta ";

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void FlipGroupNumberChangeUndoesBothRooms()
    {
        using var workspace = Workspace.Create();
        var viewModel = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());
        var baseRoom = workspace.Room;

        workspace.Get<FlipRooms>().Make(baseRoom, 1);

        Assert.IsNotNull(baseRoom.AlternateRoom);

        // Creating the flip room is a structure step of its own; the test is about the flip group step alone.
        Assert.IsTrue(workspace.Undo.UndoPossible);
        workspace.Undo.ClearAll();

        var flipRoom = baseRoom.AlternateRoom;

        Assert.AreEqual(1, baseRoom.AlternateGroup);
        Assert.AreEqual(1, flipRoom.AlternateGroup);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        viewModel.SelectedFlipMap = 4; // Group 3.

        Assert.AreEqual(3, baseRoom.AlternateGroup);
        Assert.AreEqual(3, flipRoom.AlternateGroup);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(1, baseRoom.AlternateGroup);
        Assert.AreEqual(1, flipRoom.AlternateGroup);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual(3, baseRoom.AlternateGroup);
        Assert.AreEqual(3, flipRoom.AlternateGroup);
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void FlipGroupUndoIsIgnoredWhenThePairWasBroken()
    {
        using var workspace = Workspace.Create();
        var viewModel = workspace.MakePanel<RoomOptionsViewModel>(new LocalizationService());
        var baseRoom = workspace.Room;

        workspace.Get<FlipRooms>().Make(baseRoom, 1);

        Assert.IsNotNull(baseRoom.AlternateRoom);

        // Creating the flip room is a structure step of its own; the test is about the flip group step alone.
        Assert.IsTrue(workspace.Undo.UndoPossible);
        workspace.Undo.ClearAll();

        var flipRoom = baseRoom.AlternateRoom;

        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        viewModel.SelectedFlipMap = 4;

        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Level.DeleteRoom(flipRoom);
        baseRoom.AlternateRoom = null;
        baseRoom.AlternateGroup = -1;

        workspace.Undo.Undo();

        Assert.AreEqual(-1, baseRoom.AlternateGroup);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    private static object[] Write(string name, Action<RoomOptionsViewModel> write)
        => [name, write];

    // Describes every public property of the room properties, so a test compares the whole state.
    private static string Describe(RoomProperties properties)
        => string.Join(';', typeof(RoomProperties)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.GetValue(properties) is IEnumerable<string> list && property.PropertyType != typeof(string)
                ? $"{property.Name}=[{string.Join(',', list)}]"
                : $"{property.Name}={property.GetValue(properties)}"));
}
