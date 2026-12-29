using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.ContextMenus;
using TombEditor.Features.DockableViews.ObjectList;
using TombEditor.Features.DockableViews.RoomsPanel;
using TombEditor.Selection;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.ContextMenus;

/// <summary>
/// The commands of extensions in the menus of the right button: they come after the items of the editor, and what was clicked is selected when one of them runs, and not before.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ExtensionMenuTests
{
    [TestMethod]
    [Timeout(60000)]
    public void AnObjectThatWasClicked_IsSelectedWhenACommandRuns_AndNotBefore()
        => Run(LevelMenus.Object, static test =>
        {
            MemoInstance clicked = test.AddMemo();
            MemoInstance selected = test.AddMemo();

            test.Selection.SelectObject(selected);

            ContextMenu menu = test.Menus.OfObject.Show(null!, clicked, null);
            MenuItem item = test.CheckItem(menu);

            Assert.AreEqual(test.Describe(clicked), item.ToolTip.ToString()!.Split(Environment.NewLine)[^1], "The state is the one for the object that was clicked.");
            Assert.AreSame(selected, test.Selection.Object);

            test.Click(item);
            Assert.AreEqual(test.Describe(clicked), test.Seen.Single());
            Assert.AreSame(clicked, test.Selection.Object);
        });

    [TestMethod]
    [Timeout(60000)]
    public void AnObjectThatIsSelectedWithOthers_StaysSelectedWithThem()
        => Run(LevelMenus.Object, static test =>
        {
            MemoInstance first = test.AddMemo();
            MemoInstance second = test.AddMemo();

            test.Selection.SelectObjects([first, second]);
            test.Click(test.CheckItem(test.Menus.OfObject.Show(null!, second, null)));
            Assert.AreEqual(test.Describe(first, second), test.Seen.Single());
        });

    [TestMethod]
    [Timeout(60000)]
    public void TheMenuOfAnotherSector_SelectsIt_AndTheMenuOfTheSelectedOnesKeepsThem()
        => Run(LevelMenus.Sectors, static test =>
        {
            var area = new RectangleInt2(1, 1, 2, 2);

            test.Selection.SelectSectors(new SectorSelection { Region = SectorRegion.FromRectangles([area]) });
            test.Click(test.CheckItem(test.Menus.OfSelection.Show(null!, test.Room, area, new VectorInt2(2, 2), null)));
            StringAssert.EndsWith(test.Seen[^1], "1 1 2 2");

            MenuItem other = test.CheckItem(test.Menus.OfSector.Show(null!, test.Room, new VectorInt2(3, 3), null));

            Assert.AreEqual(area, test.Selection.Sectors.Bounds);
            test.Click(other);
            StringAssert.EndsWith(test.Seen[^1], "3 3 1 1");
            Assert.AreEqual(new RectangleInt2(3, 3, 3, 3), test.Selection.Sectors.Bounds);

            // The same place of another room.
            Room second = test.AddRoom();

            test.Click(test.CheckItem(test.Menus.OfSelection.Show(null!, second, new RectangleInt2(3, 3, 3, 3), new VectorInt2(3, 3), null)));
            Assert.AreSame(second, test.Selection.Room);
            StringAssert.EndsWith(test.Seen[^1], "3 3 1 1");
        });

    [TestMethod]
    [Timeout(60000)]
    public void ARoomOfTheMap_IsSelectedWhenACommandRuns_AndTheFreeSpaceHasNone()
        => Run(LevelMenus.Room, static test =>
        {
            Room second = test.AddRoom();
            RoomClipboard clipboard = test.Panels.Create<RoomClipboard>();
            var ofSpace = test.Panels.Create<Space2DMapWpfContextMenu>(clipboard);

            Assert.AreEqual(1, Close(ofSpace.Show(null!, Vector2.Zero, null, null)).Items.Count);

            test.Click(test.CheckItem(ofSpace.Show(null!, Vector2.Zero, second, null)));
            Assert.AreSame(second, test.Selection.Rooms.Single());

            test.Selection.SelectRooms([test.Room, second]);
            test.Click(test.CheckItem(test.Panels.Create<SelectedRoomWpfContextMenu>(clipboard).Show(null!, Vector2.Zero, null)));
            CollectionAssert.AreEqual(new[] { test.Room, second }, test.Selection.Rooms.ToArray());
        });

    [TestMethod]
    [Timeout(60000)]
    public void AThingThatIsGoneWhenTheItemIsChosen_IsNotSelected()
        => Run(LevelMenus.Object, static test =>
        {
            MemoInstance clicked = test.AddMemo();
            MenuItem item = test.CheckItem(test.Menus.OfObject.Show(null!, clicked, null));

            test.Room.RemoveObject(test.Rig.Workspace.Level, clicked);
            Assert.IsFalse(item.Command.CanExecute(null));
            Close((ContextMenu)item.Parent);
        });

    /// <summary>WPF can hold a menu after it has closed, so the item lets go of the object that was clicked, and with it of the level.</summary>
    [TestMethod]
    [Timeout(60000)]
    public void AMenuThatHasClosed_HoldsNothingOfWhatWasClicked()
        => Run(LevelMenus.Object, static test =>
        {
            (MenuItem item, WeakReference clicked) = ShowMenuOfAnObjectThatIsDeleted(test);

            WpfContextMenuHelper.Close((ContextMenu)item.Parent);
            SurfaceRig.Pump();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.IsFalse(clicked.IsAlive);
            Assert.IsFalse(item.Command.CanExecute(null));
        });

    // No local of the test may hold the object, so this is a call of its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (MenuItem Item, WeakReference Clicked) ShowMenuOfAnObjectThatIsDeleted(Test test)
    {
        MemoInstance clicked = test.AddMemo();
        MenuItem item = test.CheckItem(test.Menus.OfObject.Show(null!, clicked, null));

        test.Room.RemoveObject(test.Rig.Workspace.Level, clicked);

        return (item, new WeakReference(clicked));
    }

    [TestMethod]
    [Timeout(60000)]
    public void OnlyThePlacesThatACommandNames_GetAMenu()
        => Run(LevelMenus.Room, static test =>
        {
            Assert.IsNull(test.Menus.ShowOfSpace(test.Rig.Window));

            var rooms = new RoomsView();
            var objects = new ObjectListView();

            test.Panels.Attach(rooms);
            test.Panels.Attach(objects);
            Assert.AreEqual(2, rooms.RoomsList.ContextMenu.Items.Count);
            Assert.IsNull(objects.ObjectsList.ContextMenu);
            rooms.Cleanup();
            objects.Cleanup();

            ContextMenu sector = Close(test.Menus.OfSector.Show(null!, test.Room, new VectorInt2(3, 3), null));

            Assert.IsFalse(sector.Items.OfType<MenuItem>().Any(static item => item.Header as string == "Look"));
        });

    private static ContextMenu Close(ContextMenu menu)
    {
        SurfaceRig.Pump();
        menu.IsOpen = false;

        return menu;
    }

    private static void Run(ContextMenuPlace place, Action<Test> body)
        => StaUiThread.Run(() =>
        {
            Test? test = null;
            var look = new ExtensionCommand("Look", "Look", _ =>
            {
                test!.Seen.Add(test.Describe());

                return Task.CompletedTask;
            })
            {
                ContextMenus = [place]
            };
            var never = new ExtensionCommand("Never", "Never", static _ => Task.CompletedTask) { ContextMenus = [place], Unavailable = () => test?.Describe() };
            var extension = new RunningExtension(new("Test.A", "A", "1.0", "Someone", string.Empty, "A.dll"), AppContext.BaseDirectory, [look, never], []);

            using SurfaceRig rig = SurfaceRig.Create(configure: services => services.AddSingleton(new ExtensionCommands([extension])));

            rig.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            body(test = new Test(rig));
        });

    private sealed class Test(SurfaceRig rig)
    {
        private readonly ILevelSelection _shown = rig.Provider.GetRequiredService<ILevelSelection>();
        private readonly LevelIds _ids = rig.Provider.GetRequiredService<LevelIds>();

        public SurfaceRig Rig => rig;

        public DockPanels Panels { get; } = new(rig.Provider);

        public ViewportMenus Menus => Panels.CreateMenus();

        public ISelectionService Selection => rig.Workspace.Get<ISelectionService>();

        public Room Room { get; } = rig.Workspace.Get<ISelectionService>().Room!;

        /// <summary>Gets the selection that the command saw at each run.</summary>
        public List<string> Seen { get; } = [];

        public string Describe()
            => $"{string.Join(",", _shown.Rooms)} | {string.Join(",", _shown.Objects)} | {string.Join(",", _shown.Sectors.Select(static area => $"{area.X} {area.Z} {area.Width} {area.Length}"))}";

        /// <summary>Describes the selection with other objects.</summary>
        public string Describe(params ObjectInstance[] objects)
            => $"{string.Join(",", _shown.Rooms)} | {string.Join(",", objects.Select(_ids.GetId))} | {string.Join(",", _shown.Sectors.Select(static area => $"{area.X} {area.Z} {area.Width} {area.Length}"))}";

        public MemoInstance AddMemo()
        {
            var memo = new MemoInstance { Position = new Vector3(1536.0f) };

            Room.AddObject(rig.Workspace.Level, memo);
            rig.Workspace.Document.AnnounceObjectChange(memo, ObjectChangeType.Add);

            return memo;
        }

        public Room AddRoom()
        {
            var room = new Room(rig.Workspace.Level, 10, 10, Vector3.One, "Second");

            rig.Workspace.Level.AssignRoomToFree(room);

            return room;
        }

        /// <summary>Checks the end of a menu that is open.</summary>
        /// <returns>The item that can be chosen; the one after it cannot, and its tip has the selection as the command sees it at that time.</returns>
        public MenuItem CheckItem(ContextMenu menu)
        {
            SurfaceRig.Pump();

            object[] items = [.. menu.Items.Cast<object>().TakeLast(3)];

            Assert.IsInstanceOfType(items[0], typeof(Separator));

            (MenuItem look, MenuItem never) = ((MenuItem)items[1], (MenuItem)items[2]);

            Assert.AreEqual(("Look", true, false), (look.Header, look.Command.CanExecute(null), never.Command.CanExecute(null)));
            look.ToolTip = never.ToolTip;

            return look;
        }

        public void Click(MenuItem item)
        {
            item.Command.Execute(null);
            Close((ContextMenu)item.Parent);
            SurfaceRig.Pump();
        }
    }
}
