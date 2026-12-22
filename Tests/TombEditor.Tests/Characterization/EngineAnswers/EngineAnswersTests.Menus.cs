using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.ContextMenus;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    // What the sweep over the menu commands cannot run: they start programs, read the clipboard, or need the files or the window of the editor.
    private static readonly SkipCategory[] s_unsafeCategories = [SkipCategory.Clipboard, SkipCategory.FileSystem, SkipCategory.Process, SkipCategory.Shell];

    private static void AskAboutMenus(EngineTable table, EngineBench bench)
    {
        table.Section("Menus, toolbars and context menus");

        var states = bench.Services.GetRequiredService<InteractiveCommandStates>();

        foreach (string command in states.StatefulCommands.Order(StringComparer.Ordinal))
        {
            string title = CommandHandler.GetCommand(command).FriendlyName;

            table.AskIfDifferent($"shown: {title}", engine => Selected(bench.Open(engine), () => states.IsVisible(command)));
            table.AskIfDifferent($"enabled in the menu: {title}", engine => Selected(bench.Open(engine), () => states.IsEnabled(command, CommandSurface.Menu)));
            table.AskIfDifferent($"enabled in the toolbar: {title}", engine => Selected(bench.Open(engine), () => states.IsEnabled(command, CommandSurface.Toolbar)));
        }

        table.Ask("shown: the step height items, with step heights allowed in every engine",
            engine => bench.Open(engine).While(GeneralSettings.EnableStepHeightControlsForUnsupportedEngines, true, () => states.IsVisible("IncreaseStepHeight")));

        AskWhatTheMenuCommandsSay(table, bench);
        AskWhatTheContextMenusOffer(table, bench);
    }

    // Every command of the menus runs on the same selection in every engine, and the ones that say something else in one engine are in the table.
    private static void AskWhatTheMenuCommandsSay(EngineTable table, EngineBench bench)
    {
        foreach (CommandObj command in CommandHandler.Commands.OrderBy(static command => command.Name, StringComparer.Ordinal))
        {
            if (SkippedCommands.All.TryGetValue(command.Name, out var skipped) && s_unsafeCategories.Contains(skipped.Category))
                continue;

            table.AskIfDifferent($"runs: {command.FriendlyName} ({command.Name})", engine =>
            {
                _ = bench.Open(engine);
                Selection.InSectors.Apply(bench.Editor, bench.Handles);
                _ = bench.Place(new MoveableInstance { WadObjectId = new TombLib.Wad.WadMoveableId(10) });

                return bench.Do(() => command.Execute(new CommandArgs { Editor = bench.Editor }));
            });
        }

        foreach (string command in new[] { "ToggleClassicPortalMirror", "ToggleOpacity", "ToggleOpacity2" })
        {
            table.Ask($"runs on a portal: {CommandHandler.GetCommand(command).FriendlyName}", engine =>
            {
                _ = bench.Open(engine);
                bench.Editor.SelectedObject = bench.Handles.WallPortal;

                return bench.Do(() => CommandHandler.GetCommand(command).Execute(new CommandArgs { Editor = bench.Editor }));
            });
        }
    }

    private static void AskWhatTheContextMenusOffer(EngineTable table, EngineBench bench)
    {
        table.Ask("context menu: items that a sector adds", engine => ItemsOf(SectorWpfContextMenu.Show(bench.Open(engine).Editor, null!, bench.Handles.Hall, new VectorInt2(6, 2), default))
            .Where(static item => item.StartsWith("Add ", StringComparison.Ordinal)));

        foreach ((string name, Func<ObjectInstance> create) in s_objects)
        {
            table.Ask($"context menu: {name}", engine =>
            {
                var instance = bench.Open(engine).Place((PositionBasedObjectInstance)create());

                return ItemsOf(MaterialObjectWpfContextMenu.Show(bench.Editor, null!, instance, default));
            });
        }
    }

    // A portal is selected, so that the rules of the portal buttons only ask the engine.
    private static object Selected(EngineBench bench, Func<bool> ask)
    {
        bench.Editor.SelectedObject = bench.Handles.WallPortal;

        return ask();
    }

    private static IEnumerable<string> ItemsOf(ContextMenu menu)
    {
        menu.IsOpen = false;

        return [.. menu.Items.OfType<MenuItem>().Select(static item => item.Header?.ToString() ?? string.Empty)];
    }
}
