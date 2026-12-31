using System.Globalization;
using System.Numerics;
using System.Windows;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Commands.CopyPaste;

/// <summary>Cut, Copy, Paste and Paste textures only: what each refuses, tells, changes and leaves on the clipboard of the system.</summary>
/// <remarks>The goldens are the files of <c>Commands/CopyPaste/Goldens</c>.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class ClipboardActionsTests
{
    [TestMethod]
    public void CopyAndCut()
        => StaUiThread.Run(() =>
        {
            var log = new ActionLog("Commands/CopyPaste");

            foreach (string command in new[] { "Copy", "Cut" })
            {
                Log(log, command, "nothing", static _ => { });
                Log(log, command, "a camera", static s => s.Workspace.Selection.SelectObject(s.Camera));
                Log(log, command, "a trigger", static s => s.Workspace.Selection.SelectObject(s.TriggerInRoom1));
                Log(log, command, "a portal", static s => s.Workspace.Selection.SelectObject(s.Room1.Portals.First()));
                Log(log, command, "two objects", static s => s.Workspace.Undo.Selection.SelectObjects([s.Camera, s.Light]));
                Log(log, command, "an imported geometry without a model", static s => s.Workspace.Selection.SelectObject(AddGeometry(s)));
                Log(log, command, "a group with an imported geometry without a model", static s => s.Workspace.Undo.Selection.SelectObjects([s.Camera, AddGeometry(s)]));
                Log(log, command, "two ghost blocks", static s => s.Workspace.Undo.Selection.SelectObjects([AddGhostBlock(s, 3), AddGhostBlock(s, 4)]));
                Log(log, command, "sectors", static s => SelectSectors(s, new RectangleInt2(2, 2, 3, 4)));
                Log(log, command, "sectors of another shape", static s => s.Workspace.Selection.SelectSectors(Corner()));
            }

            Log(log, "Copy", "rooms", static s => s.Workspace.Modes.SwitchMode(EditorMode.Map2D));
            log.Verify();
        });

    [TestMethod]
    public void CopyOfTheContextMenu()
        => StaUiThread.Run(() =>
        {
            var log = new ActionLog("Commands/CopyPaste");

            log.Write("no object is selected", static _ => Clipboard.Clear(), static s => s.Workspace.Get<ClipboardInteractiveCommands>().TryCopyObject(s.Camera) + Describe());
            log.Write("another object is selected", static s =>
            {
                Clipboard.Clear();
                s.Workspace.Selection.SelectObject(s.TriggerInRoom1);
            }, static s => s.Workspace.Get<ClipboardInteractiveCommands>().TryCopyObject(s.Camera) + Describe());
            log.Verify();
        });

    [TestMethod]
    public void Paste()
        => StaUiThread.Run(() =>
        {
            var log = new ActionLog("Commands/CopyPaste");

            foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.Map2D })
            {
                log.Write($"an empty clipboard, mode {mode}", s =>
                {
                    Clipboard.Clear();
                    s.Workspace.Modes.SwitchMode(mode);
                    SelectSectors(s, new RectangleInt2(2, 2, 3, 3));
                }, static s => Run(s, "Paste"));
            }

            log.Write("a camera", static s => Take(s, s.Camera), static s => Run(s, "Paste"));
            log.Write("a trigger without a selection", static s => Take(s, s.TriggerInRoom1), static s => Run(s, "Paste"));
            log.Write("a trigger over sectors", static s =>
            {
                Take(s, s.TriggerInRoom1);
                SelectSectors(s, new RectangleInt2(2, 2, 3, 4));
            }, static s => Run(s, "Paste"));
            log.Write("a trigger over another shape", static s =>
            {
                Take(s, s.TriggerInRoom1);
                s.Workspace.Selection.SelectSectors(Corner());
            }, static s => Run(s, "Paste"));

            log.Write("sectors without a selection", static s => TakeSectors(s, SectorSelection.None), static s => Run(s, "Paste"));
            log.Write("sectors on one", static s => TakeSectors(s, Rectangle(new RectangleInt2(6, 6, 6, 6))), static s => PasteSectors(s));
            log.Write("sectors on fewer", static s => TakeSectors(s, Rectangle(new RectangleInt2(6, 6, 7, 6))), static s => PasteSectors(s));
            log.Write("sectors on another shape", static s => TakeSectors(s, Corner()), static s => PasteSectors(s));
            log.Write("sectors that reach over the border of the room", static s => TakeSectors(s, Rectangle(new RectangleInt2(18, 18, 18, 18))), static s => PasteSectors(s));
            log.Write("sectors on the border", static s => TakeSectors(s, Rectangle(new RectangleInt2(19, 19, 19, 19))), static s => PasteSectors(s));
            log.Verify();
        });

    [TestMethod]
    public void PasteTextures()
        => StaUiThread.Run(() =>
        {
            var log = new ActionLog("Commands/CopyPaste");

            log.Write("an empty clipboard", static s =>
            {
                Clipboard.Clear();
                SelectSectors(s, new RectangleInt2(2, 2, 3, 3));
            }, static s => Run(s, "PasteTextures"));
            log.Write("an object", static s =>
            {
                Take(s, s.Camera);
                SelectSectors(s, new RectangleInt2(2, 2, 3, 3));
            }, static s => Run(s, "PasteTextures"));
            log.Write("the 2D map", static s =>
            {
                TakeTextures(s, Rectangle(new RectangleInt2(6, 6, 6, 6)));
                s.Workspace.Modes.SwitchMode(EditorMode.Map2D);
            }, static s => Run(s, "PasteTextures"));
            log.Write("no selection", static s => TakeTextures(s, SectorSelection.None), static s => Run(s, "PasteTextures"));
            log.Write("on one sector", static s => TakeTextures(s, Rectangle(new RectangleInt2(6, 6, 6, 6))), static s => Run(s, "PasteTextures"));
            log.Write("on another shape", static s => TakeTextures(s, Corner()), static s => Run(s, "PasteTextures"));
            log.Write("on the border", static s => TakeTextures(s, Rectangle(new RectangleInt2(19, 19, 19, 19))), static s => Run(s, "PasteTextures"));
            log.Write("without textures", static s => TakeSectors(s, Rectangle(new RectangleInt2(6, 6, 6, 6))), static s => Run(s, "PasteTextures"));
            log.Verify();
        });

    private static void Log(ActionLog log, string command, string title, Action<RoomStructureScenario> select)
        => log.Write($"{command}: {title}", s =>
        {
            Clipboard.Clear();
            select(s);
        }, s => Run(s, command));

    private static string Run(RoomStructureScenario scenario, string command)
    {
        CommandHandler.GetCommand(command).Execute(new CommandArgs(UndoTestSupport.Owner, scenario.Workspace.Get<LevelSession>()));

        return Describe();
    }

    private static string PasteSectors(RoomStructureScenario scenario)
    {
        Run(scenario, "Paste");

        return string.Join(" ", from x in Enumerable.Range(0, 20) from z in Enumerable.Range(0, 20) where scenario.Room1.Sectors[x, z].Floor.Max != 0
            select string.Create(CultureInfo.InvariantCulture, $"{x},{z}:{scenario.Room1.Sectors[x, z].Floor.Max}"));
    }

    // Copies an object that is not selected afterwards.
    private static void Take(RoomStructureScenario scenario, ObjectInstance instance)
    {
        scenario.Workspace.Selection.SelectObject(instance);
        Run(scenario, "Copy");
        scenario.Workspace.Selection.SelectObject(null);
    }

    // Copies three sectors by three with an invisible floor.
    private static void TakeTextures(RoomStructureScenario scenario, SectorSelection target)
    {
        var area = new RectangleInt2(1, 1, 3, 3);

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                scenario.Room1.Sectors[x, z].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        }

        SelectSectors(scenario, area);
        Run(scenario, "Copy");
        scenario.Workspace.Selection.SelectSectors(target);
    }

    // Copies three sectors by three, each of another height, and sets them back.
    private static void TakeSectors(RoomStructureScenario scenario, SectorSelection target)
    {
        var area = new RectangleInt2(1, 1, 3, 3);

        ForEach((x, z) => 256 * ((3 * x) + z));
        SelectSectors(scenario, area);
        Run(scenario, "Copy");
        ForEach(static (_, _) => 0);
        scenario.Workspace.Selection.SelectSectors(target);

        void ForEach(Func<int, int, int> getHeight)
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                    scenario.Room1.Sectors[x, z].Floor.SetHeight(getHeight(x, z));
            }
        }
    }

    private static string Describe()
        => "clipboard" + (ClipboardHelper.Get<ObjectClipboardData>() is not null ? " objects" : null)
            + (ClipboardHelper.Get<SectorsClipboardData>() is { } sectors ? string.Create(CultureInfo.InvariantCulture, $" sectors {sectors.Width}x{sectors.Height}") : null)
            + (ClipboardHelper.Contains<RoomClipboardData>() ? " rooms" : null);

    private static void SelectSectors(RoomStructureScenario scenario, RectangleInt2 area)
        => scenario.Workspace.Selection.SelectSectors(Rectangle(area));

    private static SectorSelection Rectangle(RectangleInt2 area)
        => new() { Region = area };

    private static SectorSelection Corner()
        => new() { Region = SectorRegion.FromRectangles([new(6, 6, 6, 7), new(7, 6, 7, 6)]) };

    private static ImportedGeometryInstance AddGeometry(RoomStructureScenario scenario)
    {
        var instance = new ImportedGeometryInstance { Position = new Vector3(1536.0f, 0.0f, 1536.0f) };

        scenario.Room1.AddObject(scenario.Level, instance);

        return instance;
    }

    private static GhostBlockInstance AddGhostBlock(RoomStructureScenario scenario, int x)
    {
        var instance = new GhostBlockInstance { SectorPosition = new VectorInt2(x, 3) };

        scenario.Room1.AddObject(scenario.Level, instance);

        return instance;
    }
}
