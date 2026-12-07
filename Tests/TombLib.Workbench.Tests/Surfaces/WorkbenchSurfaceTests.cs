using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Commands.Surface;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Surfaces;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Surfaces;

[TestClass]
public class WorkbenchSurfaceTests
{
    [TestMethod]
    public async Task Surface_ListsTheCatalogByPlacementWithTheShortcutOfTheKeyBindings()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        kit.Host.Register("ui", [Placed("ui.save", "Save", "File"), Placed("ui.close", "Close", "File", beginsGroup: true)]);
        keys = await RecreateWithBindingsAsync(kit, WorkbenchKeyBinding.Create("ui.save", KeyScope.Global, KeyTestKit.F10));

        using var surface = new WorkbenchSurface(kit.Host, keys);

        SurfaceMenu file = surface.Surface.Menus.Single();
        SurfaceCommand[] commands = [.. file.Entries.OfType<SurfaceCommand>()];

        Assert.AreEqual("File", file.HeaderText);
        Assert.AreEqual(2, commands.Length);
        Assert.AreEqual("F10", commands[0].ShortcutText);
        Assert.AreEqual(string.Empty, commands[1].ShortcutText);
        Assert.IsInstanceOfType(file.Entries[1], typeof(SurfaceSeparator), "A command that begins a group puts a separator before it.");
    }

    [TestMethod]
    public async Task Surface_RefreshesTheShortcutWhenABindingChanges()
    {
        var kit = new KeyTestKit();
        await kit.CreateAsync();

        kit.Host.Register("ui", [Placed("ui.save", "Save", "File")]);

        WorkbenchKeyBindings keys = await RecreateWithBindingsAsync(kit, WorkbenchKeyBinding.Create("ui.save", KeyScope.Global, KeyTestKit.F10));

        using var surface = new WorkbenchSurface(kit.Host, keys);

        SurfaceCommand save = surface.Surface.Menus.Single().Entries.OfType<SurfaceCommand>().Single();
        var changed = 0;

        save.Changed += (_, _) => changed++;

        Assert.AreEqual("F10", save.ShortcutText);

        KeyBindingOutcome outcome = await keys.Service.ApplyAsync("ui.save", [new KeyChord(KeyTestKit.F9)]);

        Assert.AreEqual(KeyBindingOutcome.Succeeded, outcome);
        Assert.AreEqual("F9", save.ShortcutText, "A shortcut shown in a menu is the shortcut that works.");
        Assert.IsTrue(changed > 0);

        await keys.Service.ResetAsync("ui.save");

        Assert.AreEqual("F10", save.ShortcutText, "A reset refreshes the surface too.");
    }

    [TestMethod]
    public async Task Surface_StopsFollowingTheBindingsOnceItIsDisposed()
    {
        var kit = new KeyTestKit();
        await kit.CreateAsync();

        kit.Host.Register("ui", [Placed("ui.save", "Save", "File")]);

        WorkbenchKeyBindings keys = await RecreateWithBindingsAsync(kit, WorkbenchKeyBinding.Create("ui.save", KeyScope.Global, KeyTestKit.F10));
        var text = new CountingText();
        var surface = new WorkbenchSurface(kit.Host, keys, text);

        await keys.Service.ApplyAsync("ui.save", [new KeyChord(KeyTestKit.F9)]);

        int whileAlive = text.TitleCalls;

        surface.Dispose();
        surface.Dispose();

        await keys.Service.ApplyAsync("ui.save", [new KeyChord(KeyTestKit.F8)]);

        Assert.IsTrue(whileAlive > 0, "A rebinding makes the surface read every entry again.");
        Assert.AreEqual(whileAlive, text.TitleCalls, "A disposed surface reads nothing.");
    }

    [TestMethod]
    public async Task Surface_ShowsTheTranslatedTitleAndMenuHeaderAfterARefresh()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        kit.Host.Register("ui", [Placed("ui.save", "Save", "File")]);

        var text = new CountingText { Language = "en" };

        using var surface = new WorkbenchSurface(kit.Host, keys, text);

        SurfaceCommand save = surface.Surface.Menus.Single().Entries.OfType<SurfaceCommand>().Single();

        Assert.AreEqual("Save (en)", save.Title);
        Assert.AreEqual("File (en)", surface.Surface.Menus.Single().HeaderText);

        text.Language = "de";
        surface.RefreshText();

        Assert.AreEqual("Save (de)", save.Title, "A language switch refreshes the titles.");

        surface.Rebuild();

        Assert.AreEqual("File (de)", surface.Surface.Menus.Single().HeaderText, "The menu names need a rebuild.");
    }

    [TestMethod]
    public async Task Surface_FollowsTheAvailabilityOfACommand()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();
        bool available = false;

        kit.Host.Register("ui", [Placed("ui.save", "Save", "File").WithAvailability(() => available ? null : "Nothing to save.")]);

        using var surface = new WorkbenchSurface(kit.Host, keys);

        SurfaceCommand save = surface.Surface.Menus.Single().Entries.OfType<SurfaceCommand>().Single();

        Assert.IsFalse(save.IsEnabled);
        Assert.AreEqual("Nothing to save.", save.UnavailableReason);

        available = true;
        kit.Host.RaiseCommandStateChanged("ui.save");

        Assert.IsTrue(save.IsEnabled);
    }

    [TestMethod]
    public async Task Surface_RefreshesOnTheDispatcherWhenTheBindingChangesOffTheUiThread()
    {
        var kit = new KeyTestKit();
        await kit.CreateAsync();

        kit.Host.Register("ui", [Placed("ui.save", "Save", "File")]);

        WorkbenchKeyBindings keys = await RecreateWithBindingsAsync(kit, WorkbenchKeyBinding.Create("ui.save", KeyScope.Global, KeyTestKit.F10));
        var dispatcher = new QueueingDispatcher();

        using var surface = new WorkbenchSurface(kit.Host, keys, dispatcher: dispatcher);

        SurfaceCommand save = surface.Surface.Menus.Single().Entries.OfType<SurfaceCommand>().Single();

        await keys.Service.ApplyAsync("ui.save", [new KeyChord(KeyTestKit.F9)]);

        Assert.IsTrue(dispatcher.Posted.Count >= 1, "The rebinding came from a pool thread, so the refresh is posted to the UI thread and not run there.");
        Assert.AreEqual("F10", save.ShortcutText, "Nothing touched the surface off the UI thread.");

        dispatcher.RunPosted();

        Assert.AreEqual("F9", save.ShortcutText);
    }

    [TestMethod]
    public async Task Surface_DoesNotRefreshAfterItWasDisposedWhileARefreshWasPosted()
    {
        var kit = new KeyTestKit();
        await kit.CreateAsync();

        kit.Host.Register("ui", [Placed("ui.save", "Save", "File")]);

        WorkbenchKeyBindings keys = await RecreateWithBindingsAsync(kit, WorkbenchKeyBinding.Create("ui.save", KeyScope.Global, KeyTestKit.F10));
        var dispatcher = new QueueingDispatcher();
        var surface = new WorkbenchSurface(kit.Host, keys, dispatcher: dispatcher);

        await keys.Service.ApplyAsync("ui.save", [new KeyChord(KeyTestKit.F9)]);

        surface.Dispose();
        dispatcher.RunPosted();
    }

    [TestMethod]
    public async Task Surface_ListsACommandThatIsRegisteredLater()
    {
        var kit = new KeyTestKit();
        WorkbenchKeyBindings keys = await kit.CreateAsync();

        using var surface = new WorkbenchSurface(kit.Host, keys);

        Assert.AreEqual(0, surface.Surface.Menus.Count);

        IDisposable module = kit.Host.Register("lua", [Placed("lua.restart", "Restart Lua server", "Lua")]);

        Assert.AreEqual("Lua", surface.Surface.Menus.Single().HeaderText, "A module that activates adds its menu.");

        module.Dispose();

        Assert.AreEqual(0, surface.Surface.Menus.Count, "A module that deactivates takes its menu away.");
    }

    // A dispatcher that is never the calling thread: it queues what is posted until the test runs it.
    private sealed class QueueingDispatcher : IUiDispatcher
    {
        public List<Action> Posted { get; } = [];

        public bool CheckAccess()
            => false;

        public void VerifyAccess()
        {
        }

        public void Invoke(Action callback)
            => callback();

        public TResult Invoke<TResult>(Func<TResult> callback)
            => callback();

        public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);

            callback();

            return Task.CompletedTask;
        }

        public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
            => Posted.Add(callback);

        public IDisposable Schedule(TimeSpan delay, Action callback)
            => throw new NotSupportedException();

        public void RunPosted()
        {
            foreach (Action callback in Posted.ToArray())
                callback();

            Posted.Clear();
        }
    }

    private static async Task<WorkbenchKeyBindings> RecreateWithBindingsAsync(KeyTestKit kit, params WorkbenchKeyBinding[] extra)
    {
        // The catalog of a service is fixed, so the bindings of a command that the test registers later come with a new service.
        var store = new MemoryOverrideStore();
        WorkbenchKeyBinding[] declarations = [WorkbenchKeyBinding.Create("build.run", KeyScope.Global, KeyTestKit.F5), .. extra];

        return await WorkbenchKeyBindings.CreateAsync(kit.Host, declarations, store, kit.Focus);
    }

    private static CommandDescriptor Placed(string id, string title, string menu, bool beginsGroup = false)
        => CommandDescriptor
            .CreateWithoutResult(id, CommandKind.Action, (_, _) => Task.CompletedTask)
            .WithTitle(title)
            .WithMenuPlacement(menu, beginsGroup);

    private sealed class CountingText : ICommandTextProvider
    {
        public string Language { get; set; } = string.Empty;

        public int TitleCalls { get; private set; }

        public string? GetTitle(CommandDescriptor command)
        {
            TitleCalls++;

            return Language.Length == 0 ? null : $"{command.Title} ({Language})";
        }

        public string? GetMenuTitle(string menuPath)
            => Language.Length == 0 ? null : $"{menuPath} ({Language})";

        public char? GetMenuAccessKey(string menuPath)
            => null;
    }
}
