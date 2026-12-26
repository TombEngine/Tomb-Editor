using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Surfaces;
using TombLib.Workbench.Wpf.Surfaces;

namespace TombLib.Workbench.Tests.Infrastructure;

/// <summary>Builds a command host with menu and toolbar commands, key bindings, a surface and its emitter, for the tests that need emitted controls.</summary>
internal static class SurfaceTestKit
{
    public static CommandDescriptor Cmd(
        string id,
        string title,
        string? icon,
        string menu,
        string? toolbar,
        bool beginsGroup = false,
        bool toolbarBeginsGroup = false,
        bool isChecked = false,
        bool available = true)
    {
        CommandDescriptor descriptor = CommandDescriptor
            .CreateWithoutResult(id, CommandKind.Action, (_, _) => Task.CompletedTask)
            .WithTitle(title)
            .WithAccessKey(title[0])
            .WithMenuPlacement(menu, beginsGroup);

        if (icon is not null)
            descriptor = descriptor.WithIcon(icon);

        if (toolbar is not null)
            descriptor = descriptor.WithToolbarPlacement(toolbar, toolbarBeginsGroup);

        if (isChecked)
            descriptor = descriptor.WithChecked(() => true);

        if (!available)
            descriptor = descriptor.WithAvailability(() => "Not now.");

        return descriptor;
    }

    public static void WithEmitter(Action<KeyTestKit, WorkbenchSurface, WorkbenchSurfaceEmitter> test, ICommandTextProvider? text = null)
    {
        var kit = new KeyTestKit();

        kit.CreateAsync().GetAwaiter().GetResult();

        // Commands are never registered twice, and the key bindings of the test commands come with a service created after them.
        kit.Host.Register(
            "ui",
            [
                Cmd("ui.import", "Import", "General/Import", "File", "Main"),
                Cmd("ui.export", "Export", "General/Export", "File", "Main", beginsGroup: true, toolbarBeginsGroup: true),
                Cmd("ui.disabled", "Disabled one", "Actions/Slide", "File", "Other", available: false),
                Cmd("ui.draw", "Draw objects", "Actions/DrawObjects", "File", "Main", isChecked: true),
                Cmd("ui.plain", "Plain", null, "File", null)
            ]);

        // The toolbar of the test has the import button, the export button, the checked toggle and a group break before it.
        WorkbenchKeyBindings keys = WorkbenchKeyBindings.CreateAsync(
            kit.Host,
            [WorkbenchKeyBinding.Create("ui.import", KeyScope.Global, KeyTestKit.F10), WorkbenchKeyBinding.Create("ui.export", KeyScope.Global)],
            new MemoryOverrideStore(),
            kit.Focus,
            new WorkbenchKeyBindingsOptions { Dispatcher = UiDispatcher.FromCurrent() }).GetAwaiter().GetResult();

        kit.Keys = keys;

        using var surface = new WorkbenchSurface(kit.Host, keys, text);

        test(kit, surface, new WorkbenchSurfaceEmitter(surface, new WorkbenchIconFactory()));
    }
}
