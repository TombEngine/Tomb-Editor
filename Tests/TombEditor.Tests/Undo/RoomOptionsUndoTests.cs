using System.Reflection;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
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
        using var editor = UndoTestSupport.CreateEditor();
        var viewModel = editor.MakePanel<RoomOptionsViewModel>(new LocalizationService());
        var room = editor.SelectedRoom;

        string before = Describe(room.Properties);

        ((Action<RoomOptionsViewModel>)write)(viewModel);

        string after = Describe(room.Properties);

        Assert.AreNotEqual(before, after, name);
        Assert.IsTrue(editor.UndoManager.UndoPossible, name);

        editor.UndoManager.Undo();

        Assert.AreEqual(before, Describe(room.Properties), name);
        Assert.IsFalse(editor.UndoManager.UndoPossible, name);
        Assert.IsTrue(editor.UndoManager.RedoPossible, name);

        editor.UndoManager.Redo();

        Assert.AreEqual(after, Describe(room.Properties), name);
        Assert.IsTrue(editor.UndoManager.UndoPossible, name);
        Assert.IsFalse(editor.UndoManager.RedoPossible, name);
    }

    [DataTestMethod]
    [DynamicData(nameof(PropertyWrites))]
    public void WritingTheSameValueAgainPushesNothing(string name, object write)
    {
        using var editor = UndoTestSupport.CreateEditor();
        var viewModel = editor.MakePanel<RoomOptionsViewModel>(new LocalizationService());

        ((Action<RoomOptionsViewModel>)write)(viewModel);
        editor.UndoManager.Undo();
        editor.UndoManager.Redo();
        editor.UndoManager.UndoClear();
        editor.UndoManager.RedoClear();

        ((Action<RoomOptionsViewModel>)write)(viewModel);

        Assert.IsFalse(editor.UndoManager.UndoPossible, name);
    }

    [TestMethod]
    public void NormalizedTagsThatEqualTheCurrentTagsPushNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var viewModel = editor.MakePanel<RoomOptionsViewModel>(new LocalizationService());

        viewModel.Tags = "alpha beta";
        editor.UndoManager.UndoClear();

        viewModel.Tags = "  ALPHA   beta ";

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void FlipGroupNumberChangeUndoesBothRooms()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var viewModel = editor.MakePanel<RoomOptionsViewModel>(new LocalizationService());
        var baseRoom = editor.SelectedRoom;

        editor.Service<FlipRooms>().Make(baseRoom, 1);

        Assert.IsNotNull(baseRoom.AlternateRoom);

        // Creating the flip room is a structure step of its own; the test is about the flip group step alone.
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        editor.UndoManager.ClearAll();

        var flipRoom = baseRoom.AlternateRoom;

        Assert.AreEqual(1, baseRoom.AlternateGroup);
        Assert.AreEqual(1, flipRoom.AlternateGroup);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        viewModel.SelectedFlipMap = 4; // Group 3.

        Assert.AreEqual(3, baseRoom.AlternateGroup);
        Assert.AreEqual(3, flipRoom.AlternateGroup);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(1, baseRoom.AlternateGroup);
        Assert.AreEqual(1, flipRoom.AlternateGroup);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(3, baseRoom.AlternateGroup);
        Assert.AreEqual(3, flipRoom.AlternateGroup);
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void FlipGroupUndoIsIgnoredWhenThePairWasBroken()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var viewModel = editor.MakePanel<RoomOptionsViewModel>(new LocalizationService());
        var baseRoom = editor.SelectedRoom;

        editor.Service<FlipRooms>().Make(baseRoom, 1);

        Assert.IsNotNull(baseRoom.AlternateRoom);

        // Creating the flip room is a structure step of its own; the test is about the flip group step alone.
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        editor.UndoManager.ClearAll();

        var flipRoom = baseRoom.AlternateRoom;

        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        viewModel.SelectedFlipMap = 4;

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.Level.DeleteRoom(flipRoom);
        baseRoom.AlternateRoom = null;
        baseRoom.AlternateGroup = -1;

        editor.UndoManager.Undo();

        Assert.AreEqual(-1, baseRoom.AlternateGroup);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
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
