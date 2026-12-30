using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Features.Dialogs.FindTextures;
using TombEditor.Features.Dialogs.ReplaceObject;
using TombEditor.Features.Dialogs.RoomProperties;
using TombEditor.Features.Dialogs.Search;
using TombEditor.Navigation;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.AnimatedTextures;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.Dialogs;

/// <summary>
/// The windows that stay open while the user opens another level: they work on the level that is open now, and neither a window that was closed nor a level that was closed stays in the memory.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class OpenToolTests
{
    // Each tool with what the user does in it. The work changes the level that it gets.
    private static readonly IReadOnlyDictionary<string, Action<Workspace, FixtureHandles, object>> s_work = new Dictionary<string, Action<Workspace, FixtureHandles, object>>
    {
        ["Search"] = static (workspace, handles, model) => WorkInSearch(workspace, handles, (SearchWindowViewModel)model),
        ["SearchTextures"] = static (workspace, handles, model) => WorkInFindTextures(workspace, handles, (FindTexturesWindowViewModel)model),
        ["ApplyRoomProperties"] = static (workspace, handles, model) => WorkInRoomProperties(workspace, handles, (RoomPropertiesWindowViewModel)model),
        ["SearchAndReplaceObjects"] = static (workspace, handles, model) => WorkInReplaceObject(workspace, handles, (ReplaceObjectWindowViewModel)model),
        ["EditVolumeEventSets"] = static (workspace, handles, model) => WorkInEventSets(workspace, handles, (EventSetEditorWindowViewModel)model),
        ["EditAnimationRanges"] = static (workspace, _, model) => WorkInAnimatedTextures(workspace, (AnimatedTexturesWindowViewModel)model)
    };

    public static IEnumerable<object[]> Tools
        => s_work.Keys.Select(static command => new object[] { command });

    [TestMethod]
    [DynamicData(nameof(Tools))]
    public void AToolWorksOnTheLevelThatIsOpenNow(string command) => StaUiThread.Run(() =>
    {
        using SurfaceRig rig = CreateRig();
        using var windows = new CommandWindows(rig);
        object model = windows.Open(command).DataContext;

        s_work[command](rig.Workspace, rig.Handles, model);

        for (int pass = 0; pass < 2; pass++)
        {
            Level closed = rig.Workspace.Level;
            string before = LevelFingerprint.Of(closed);
            (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel();

            // Two of the tools were accepted, which makes their undo step.
            model = OpenAgain(model);
            rig.Workspace.Open(level);
            SurfaceRig.Pump();

            // The same two close with their level.
            model = OpenAgain(model);

            s_work[command](rig.Workspace, handles, model);
            SurfaceRig.Pump();

            Assert.AreEqual(before, LevelFingerprint.Of(closed), "The closed level stays as it is.");
        }

        object OpenAgain(object model)
        {
            if (CommandWindows.OpenViews().Any(view => ReferenceEquals(view.DataContext, model)))
                return model;

            Assert.IsTrue(command is "EditVolumeEventSets" or "EditAnimationRanges", $"{command} stays open.");

            return windows.Open(command).DataContext;
        }
    });

    [TestMethod]
    [DataRow("Search")]
    [DataRow("SearchTextures")]
    [DataRow("ApplyRoomProperties")]
    [DataRow("SearchAndReplaceObjects")]
    [DataRow("EditAnimationRanges")]
    [DataRow("EditVolumeEventSets")]
    public void AnOpenToolKeepsNoClosedLevelAlive_AndAClosedOneGoes(string command) => StaUiThread.Run(() =>
    {
        using SurfaceRig rig = CreateRig();
        using var windows = new CommandWindows(rig);

        OpenLevel(rig.Workspace);

        WeakReference tool = OpenTool(windows, command);
        WeakReference closed = WorkInTool(rig.Workspace, windows, command);

        OpenLevel(rig.Workspace);
        OpenLevel(rig.Workspace);

        Assert.IsFalse(IsAlive(closed), "The level that was closed is still there.");

        CloseTools();

        Assert.IsFalse(IsAlive(tool), "The window that was closed is still there.");
    });

    [TestMethod]
    public void NoToolTakesAServiceOfOneLevel()
    {
        var services = new ServiceCollection();

        services.AddTombEditorState();

        HashSet<Type> ofOneLevel = [.. services.Where(static service => service.Lifetime == ServiceLifetime.Scoped).Select(static service => service.ServiceType)];

        Assert.IsTrue(ofOneLevel.Contains(typeof(LevelWindows)));

        Type[] tools =
        [
            typeof(SearchWindowViewModel), typeof(FindTexturesWindowViewModel), typeof(RoomPropertiesWindowViewModel), typeof(ReplaceObjectWindowViewModel),
            typeof(EventSetEditorWindowViewModel), typeof(EventSetEditorLevel), typeof(EventSetEditorTool), typeof(TombEditorAnimatedTexturesContext), typeof(ToolWindows)
        ];

        string[] kept =
        [
            .. from tool in tools
               from constructor in tool.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
               from parameter in constructor.GetParameters()
               where ofOneLevel.Contains(parameter.ParameterType)
               select $"{tool.Name}: {parameter.ParameterType.Name}"
        ];

        CollectionAssert.AreEqual(Array.Empty<string>(), kept, "A window that stays open takes a service of a level as ICurrent<T>.");
    }

    private static SurfaceRig CreateRig()
    {
        var messages = new Mock<IMessageService>();

        messages.Setup(static service => service.ShowConfirmation(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool?>(), It.IsAny<bool>())).Returns(true);

        return SurfaceRig.Create(configure: services => services.AddSingleton(messages.Object));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void OpenLevel(Workspace workspace)
    {
        workspace.Open(FixtureLevel.CreateLevel().Level);
        SurfaceRig.Pump();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenTool(CommandWindows windows, string command)
        => new(windows.Open(command).DataContext);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference WorkInTool(Workspace workspace, CommandWindows windows, string command)
    {
        (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel();

        workspace.Open(level);
        SurfaceRig.Pump();

        object model = (CommandWindows.OpenViews().LastOrDefault() ?? windows.Open(command)).DataContext;

        s_work[command](workspace, handles, model);
        SurfaceRig.Pump();

        return new WeakReference(level);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CloseTools()
    {
        foreach (DialogView view in CommandWindows.OpenViews())
            CommandWindows.Close(view);
    }

    // WPF keeps the window that had the focus last until another one has it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FocusAnotherWindow()
    {
        var window = new Window { Content = new TextBox(), Width = 200.0, Height = 100.0 };

        window.Show();
        window.Activate();
        _ = Keyboard.Focus((TextBox)window.Content);
        SurfaceRig.Pump();
        window.Close();
        SurfaceRig.Pump();
    }

    private static bool IsAlive(WeakReference reference)
    {
        FocusAnotherWindow();
        SurfaceRig.PumpUntilIdle();

        for (int pass = 0; pass < 10 && reference.IsAlive; pass++)
        {
            SurfaceRig.Pump();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        return reference.IsAlive;
    }

    private static void WorkInSearch(Workspace workspace, FixtureHandles handles, SearchWindowViewModel model)
    {
        model.Scope = SearchWindowViewModel.ScopeMode.Rooms;
        model.SelectedRow = model.Rows.Single(row => ReferenceEquals(row.Target, handles.Annex));

        Assert.AreSame(handles.Annex, workspace.Selection.Room);

        model.Scope = SearchWindowViewModel.ScopeMode.AllObjects;
        model.SelectedRow = model.Rows.Single(row => ReferenceEquals(row.Target, handles.Door));

        Assert.AreSame(handles.Door, workspace.Selection.Object);

        model.SelectedRows = [model.SelectedRow];
        model.DeleteSelectedCommand.Execute(null);

        Assert.IsNull(handles.Door.Room);
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Document.HasUnsavedChanges);
    }

    private static void WorkInFindTextures(Workspace workspace, FixtureHandles handles, FindTexturesWindowViewModel model)
    {
        model.OnlySelectedRooms = false;
        model.SelectedSearchType = model.SearchTypes.Single(static item => item.Type == TextureSearchType.Invisible);
        model.RunSearchCommand.Execute(null);
        model.SelectedResult = model.Results.First(result => result.Room == handles.Hall);

        Assert.AreSame(handles.Hall, workspace.Selection.Room);
        Assert.AreEqual(model.SelectedResult.Position, workspace.Selection.Sectors.Start);
    }

    private static void WorkInRoomProperties(Workspace workspace, FixtureHandles handles, RoomPropertiesWindowViewModel model)
    {
        handles.Hall.Properties.FlagCold = true;
        handles.Annex.Properties.FlagCold = false;
        handles.Hall.Properties.Type = TombLib.LevelData.RoomType.Rain;
        handles.Hall.Properties.TypeStrength = 3;
        handles.Annex.Properties.TypeStrength = 1;
        workspace.Get<RoomNavigation>().SelectRooms([handles.Hall, handles.Annex]);

        foreach (RoomPropertiesWindowViewModel.PropertyRow row in model.Rows)
            row.Replace = row.Names.Contains(nameof(TombLib.LevelData.RoomProperties.FlagCold)) || row.Names.Contains(nameof(TombLib.LevelData.RoomProperties.Type));

        Assert.IsTrue(model.ApplyCommand.CanExecute(null));

        model.ApplyCommand.Execute(null);

        Assert.IsTrue(handles.Annex.Properties.FlagCold);
        Assert.AreEqual((TombLib.LevelData.RoomType.Rain, (byte)3), (handles.Annex.Properties.Type, handles.Annex.Properties.TypeStrength), "The two values of one caption go together.");
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Document.HasUnsavedChanges);
    }

    private static void WorkInReplaceObject(Workspace workspace, FixtureHandles handles, ReplaceObjectWindowViewModel model)
    {
        model.NewSearchCommand.Execute(null);
        workspace.Selection.SelectObject(handles.Statue);
        model.SelectDestCommand.Execute(null);
        workspace.Selection.SelectObject(handles.IslandStatic);
        model.SelectedRoomsOnly = false;

        uint wanted = handles.IslandStatic.WadObjectId.TypeId;

        Assert.IsTrue(model.IsReplaceEnabled);

        model.ReplaceCommand.Execute(null);

        Assert.AreEqual(wanted, handles.Statue.WadObjectId.TypeId);
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Document.HasUnsavedChanges);
    }

    private static void WorkInEventSets(Workspace workspace, FixtureHandles handles, EventSetEditorWindowViewModel model)
    {
        int count = workspace.Level.Settings.VolumeEventSets.Count;

        workspace.Selection.SelectObject(handles.BoxVolume);
        model.NewSetCommand.Execute(null);

        Assert.AreEqual(count + 1, workspace.Level.Settings.VolumeEventSets.Count);
        Assert.AreSame(model.SelectedSet, handles.BoxVolume!.EventSet);

        model.EnableVolume = !model.EnableVolume;

        Assert.IsTrue(workspace.Document.HasUnsavedChanges);

        model.OkCommand.Execute(null);
        SurfaceRig.Pump();

        Assert.IsTrue(workspace.Undo.UndoPossible);
    }

    private static void WorkInAnimatedTextures(Workspace workspace, AnimatedTexturesWindowViewModel model)
    {
        int count = workspace.Level.Settings.AnimatedTextureSets.Count;

        model.NewSetCommand.Execute(null);

        Assert.AreEqual(count + 1, workspace.Level.Settings.AnimatedTextureSets.Count);

        model.OkCommand.Execute(null);
        SurfaceRig.Pump();

        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Document.HasUnsavedChanges);
    }
}
