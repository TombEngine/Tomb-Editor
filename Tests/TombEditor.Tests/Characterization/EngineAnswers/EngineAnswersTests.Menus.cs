using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    // What the sweep over the menu commands cannot run: they start programs, read the clipboard, or need the files or the window of the editor.
    private static readonly SkipCategory[] s_unsafeCategories = [SkipCategory.Clipboard, SkipCategory.FileSystem, SkipCategory.Process, SkipCategory.Shell];

    private static void AskAboutMenus(EngineTable table, EngineBench bench)
    {
        table.Section("Menus, toolbars and context menus");

        var states = bench.Services.GetRequiredService<InteractiveCommandStates>();

        string[] commands = [.. states.StatefulCommands.Order(StringComparer.Ordinal)];

        // Asking for the state of a command changes nothing, so one level answers for all commands of an engine.
        var answers = EngineTable.Engines.ToDictionary(static engine => engine, engine => new Lazy<Dictionary<string, (bool IsShown, bool InMenu, bool InToolbar)>>(() =>
        {
            SelectPortal(bench.Open(engine));

            return commands.ToDictionary(static command => command, command => (states.IsVisible(command), states.IsEnabled(command, CommandSurface.Menu), states.IsEnabled(command, CommandSurface.Toolbar)));
        }));

        foreach (string command in commands)
        {
            string title = CommandHandler.GetCommand(command).FriendlyName;

            table.AskIfDifferent($"shown: {title}", engine => answers[engine].Value[command].IsShown);
            table.AskIfDifferent($"enabled in the menu: {title}", engine => answers[engine].Value[command].InMenu);
            table.AskIfDifferent($"enabled in the toolbar: {title}", engine => answers[engine].Value[command].InToolbar);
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
                // The settings stay from one engine to the next, and the switch of the fog says something only when it goes on.
                _ = bench.Open(engine).With(ViewportSettings.ShowDistanceFog, false);
                Selection.InSectors.Apply(bench.Workspace, bench.Handles);
                _ = bench.Place(new MoveableInstance { WadObjectId = new TombLib.Wad.WadMoveableId(10) });

                return bench.Do(() => command.Execute(new CommandArgs(null, bench.Workspace.Get<LevelSession>())));
            });
        }

        foreach (string command in new[] { "ToggleClassicPortalMirror", "ToggleOpacity", "ToggleOpacity2" })
        {
            table.Ask($"runs on a portal: {CommandHandler.GetCommand(command).FriendlyName}", engine =>
            {
                _ = bench.Open(engine);
                bench.Workspace.Selection.SelectObject(bench.Handles.WallPortal);

                return bench.Do(() => CommandHandler.GetCommand(command).Execute(new CommandArgs(null, bench.Workspace.Get<LevelSession>())));
            });
        }
    }

    private static void AskWhatTheContextMenusOffer(EngineTable table, EngineBench bench)
    {
        table.Ask("context menu: items that a sector adds", engine => ItemsOf(bench.Open(engine).Workspace.MakeMenus().OfSector.Show(null!, bench.Handles.Hall, new VectorInt2(6, 2), null))
            .Where(static item => item.StartsWith("Add ", StringComparison.Ordinal)));

        foreach ((string name, Func<ObjectInstance> create) in s_objects)
        {
            table.Ask($"context menu: {name}", engine =>
            {
                var instance = bench.Open(engine).Place((PositionBasedObjectInstance)create());

                return ItemsOf(bench.Workspace.MakeMenus().OfObject.Show(null!, instance, null));
            });
        }
    }

    // A portal is selected, so that the rules of the portal buttons only ask the engine.
    private static void SelectPortal(EngineBench bench)
        => bench.Workspace.Selection.SelectObject(bench.Handles.WallPortal);

    private static IEnumerable<string> ItemsOf(ContextMenu menu)
    {
        menu.IsOpen = false;

        return [.. menu.Items.OfType<MenuItem>().Select(static item => item.Header?.ToString() ?? string.Empty)];
    }
}
