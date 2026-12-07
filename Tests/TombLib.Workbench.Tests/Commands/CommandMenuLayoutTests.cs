using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Surface;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Tests.Commands;

/// <summary>
/// The table of the menus (owner feedback, O21): a row gives a command its menu and its group when the host registers it, and the menus follow the order of the rows whatever order
/// the places register their commands in.
/// </summary>
[TestClass]
public class CommandMenuLayoutTests
{
    private static readonly MenuEntry[] s_rows =
    [
        new("file.new", "File", 1),
        new("file.save", "File", 2),
        new("file.saveAll", "File", 2),
        new("edit.undo", "Edit", 1),
        new("edit.cut", "Edit", 2),
        new("edit.find", "Edit", 3),
        new("file.prefs", "File/Preferences", 1),
        new("view.layout.user.*", "View/Layout", 1)
    ];

    private static CommandDescriptor Command(string id)
        => CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, (_, _) => Task.CompletedTask);

    [TestMethod]
    public void Place_GivesACommandItsMenu_AndBeginsAGroupWhereTheGroupChanges()
    {
        var layout = new CommandMenuLayout(s_rows);

        Assert.AreEqual("File", layout.Place(Command("file.new")).MenuPlacement?.Container);
        Assert.IsFalse(layout.Place(Command("file.new")).MenuPlacement!.BeginsGroup, "The first row of a menu begins no group.");
        Assert.IsTrue(layout.Place(Command("file.save")).MenuPlacement!.BeginsGroup, "The group changes from 1 to 2.");
        Assert.IsFalse(layout.Place(Command("file.saveAll")).MenuPlacement!.BeginsGroup, "The same group continues.");
        Assert.IsTrue(layout.Place(Command("edit.cut")).MenuPlacement!.BeginsGroup);
        Assert.IsFalse(layout.Place(Command("file.prefs")).MenuPlacement!.BeginsGroup, "A submenu is a path of its own, and its first row begins no group.");
        Assert.AreEqual("View/Layout", layout.Place(Command("view.layout.user.7")).MenuPlacement?.Container, "A family row takes the commands that start with its prefix.");
        Assert.IsNull(layout.Place(Command("tools.other")).MenuPlacement, "A command that no row names has no menu.");
    }

    [TestMethod]
    public void ACommandThatTheTableDoesNotName_ButThatDeclaresAMenu_IsRefused_BecauseThePlacementCannotBeTakenOff()
    {
        var layout = new CommandMenuLayout(s_rows);
        CommandDescriptor own = Command("tools.other").WithMenuPlacement("Tools");

        InvalidOperationException error = Assert.ThrowsException<InvalidOperationException>(() => layout.Place(own));

        StringAssert.Contains(error.Message, "tools.other");

        using var host = new CommandHost(new CommandHostOptions { MenuLayout = layout });

        _ = Assert.ThrowsException<InvalidOperationException>(() => host.Register("tools", [own]));

        Assert.AreEqual(0, host.Catalog.Descriptors.Count, "The catalog did not change.");
        Assert.AreEqual("Edit", layout.Place(Command("edit.undo").WithMenuPlacement("Elsewhere")).MenuPlacement?.Container, "A command that the table names takes the menu of its row, whatever it asked.");
    }

    [TestMethod]
    public void ACommandThatTheTableNamesTwice_IsRefused()
        => Assert.ThrowsException<ArgumentException>(() => _ = new CommandMenuLayout([new MenuEntry("file.new", "File"), new MenuEntry("file.new", "Edit")]));

    [TestMethod]
    public void Order_ListsTheCommandsOfTheTableInTheOrderOfTheRows_AndLeavesTheOthersWhereTheyAre()
    {
        var layout = new CommandMenuLayout(s_rows);
        CommandDescriptor[] registered = [Command("edit.find"), Command("other.a"), Command("file.save"), Command("view.layout.user.2"), Command("other.b"), Command("file.new"), Command("view.layout.user.1")];

        string[] ordered = [.. layout.Order(registered).Select(static command => command.Id)];

        CollectionAssert.AreEqual(new[] { "file.new", "other.a", "file.save", "edit.find", "other.b", "view.layout.user.2", "view.layout.user.1" }, ordered);
    }

    [TestMethod]
    public void AHostWithATable_ShowsTheMenusInTheOrderOfTheTable_WhateverTheOrderOfRegistration()
    {
        using var host = new CommandHost(new CommandHostOptions { MenuLayout = new CommandMenuLayout(s_rows) });

        // The Edit command registers first, and a File command and the layouts come later and in another order.
        _ = host.Register("one", [Command("edit.cut"), Command("file.saveAll"), Command("edit.undo")]);
        _ = host.Register("two", [Command("file.save"), Command("file.new"), Command("file.prefs"), Command("edit.find"), Command("view.layout.user.1")]);

        using var surface = new CommandSurface(host.Runner, new CommandSurfaceHooks(), reportFault: null);

        CollectionAssert.AreEqual(new[] { "File", "Edit", "View" }, surface.Menus.Select(static menu => menu.HeaderText).ToArray(), "The menus follow the first row of each.");

        string[] file = [.. surface.Menus[0].Entries.Select(static entry => entry switch { SurfaceCommand command => command.CommandId, SurfaceSeparator => "-", SurfaceMenu menu => menu.HeaderText + ">", _ => "?" })];

        CollectionAssert.AreEqual(new[] { "file.new", "-", "file.save", "file.saveAll", "Preferences>" }, file);

        string[] edit = [.. surface.Menus[1].Entries.Select(static entry => entry is SurfaceCommand command ? command.CommandId : "-")];

        CollectionAssert.AreEqual(new[] { "edit.undo", "-", "edit.cut", "-", "edit.find" }, edit);
        Assert.AreEqual(8, host.Catalog.Descriptors.Count, "The catalog itself keeps the order of registration.");
        Assert.AreEqual("edit.cut", host.Catalog.Descriptors[0].Id);
    }

    [TestMethod]
    public void AHostWithoutATable_PlacesNothing_AndKeepsTheOrderOfRegistration()
    {
        using var host = new CommandHost();

        _ = host.Register("one", [Command("b").WithMenuPlacement("File"), Command("a").WithMenuPlacement("File")]);

        CollectionAssert.AreEqual(new[] { "b", "a" }, host.Runner.Catalog.Descriptors.Select(static command => command.Id).ToArray());
        Assert.AreEqual("File", host.Catalog.Descriptors[0].MenuPlacement?.Container);
    }

    [TestMethod]
    public void ACommandThatIsNotSupported_IsHiddenWithItsDivider_AndAnUnavailableOneStaysShown()
    {
        using var host = new CommandHost(new CommandHostOptions { MenuLayout = new CommandMenuLayout(s_rows) });

        bool supported = false;

        _ = host.Register(
            "one",
            [
                Command("edit.undo"),
                Command("edit.cut").WithSupport(() => supported),
                Command("edit.find").WithAvailability(() => "Nothing to find.")
            ]);

        using var surface = new CommandSurface(host.Runner, new CommandSurfaceHooks(), reportFault: null);

        SurfaceEntry[] edit = [.. surface.Menus.Single().Entries];

        Assert.IsFalse(edit[2].IsVisible, "The unsupported command is hidden.");
        Assert.IsTrue(edit[1].IsVisible, "The divider that stood before it now divides Undo from Find.");
        Assert.IsFalse(edit[3].IsVisible, "The second divider would be doubled, so it is hidden.");
        Assert.IsTrue(edit[4].IsVisible, "The command that is only unavailable now stays shown (dimmed).");

        supported = true;
        host.RaiseCommandStateChanged();

        Assert.IsTrue(edit[2].IsVisible);
        Assert.IsTrue(edit[3].IsVisible);
    }
}
