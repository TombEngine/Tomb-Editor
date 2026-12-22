using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.QuickPick;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.CommandPalette;
using TombEditor.Tests.Composition;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Workbench.Palette;

namespace TombEditor.Tests.CommandPalette;

/// <summary>
/// The command palette of the editor over the real command host: which commands it lists, which it leaves out or dims by the rules of the menu, and that accepting a row runs that command on the editor.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CommandPaletteTests
{
    [TestMethod]
    public void ThePaletteLeavesOutTheCommandsThatMakeNoSenseFromItAndTheOnesThatTheMenuHides()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TR4);
            using var rig = GroupHostRig.Create(editor, localized: true);
            var palette = rig.Services.GetRequiredService<PaletteHost>();

            Dictionary<string, QuickPickItem> items = List(palette);

            Assert.IsTrue(items.ContainsKey("Switch2DMode"), "A command that a run without arguments starts is listed.");
            Assert.IsFalse(items.ContainsKey(CommandPaletteCommand.Name), "The palette does not list the command that opens it.");
            Assert.IsFalse(items.Keys.Any(static id => id.StartsWith("HighlightSplit", StringComparison.Ordinal)), "A split highlight lasts while its key is held, so it is not run from the palette.");
            Assert.IsFalse(items.ContainsKey("AddBoxVolume"), "The menu hides the volumes in a level of an engine that has none.");
            Assert.IsFalse(items.Keys.Any(static id => id.StartsWith("geometry.", StringComparison.Ordinal)), "A command with required arguments never binds from the palette.");
            Assert.IsFalse(items.Keys.Any(static id => id.StartsWith("edit.", StringComparison.Ordinal) || id.StartsWith("rooms.", StringComparison.Ordinal) || id.StartsWith("objects.", StringComparison.Ordinal)),
                "The host cores that duplicate an interactive command are not listed.");
            Assert.AreEqual(items.Count, items.Values.Select(static item => item.Label).Distinct().Count(), "No two rows share a title.");
        });
    }

    [TestMethod]
    public void ThePaletteDimsTheCommandsThatTheMenuDims()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TombEngine);
            using var rig = GroupHostRig.Create(editor, localized: true);
            var palette = rig.Services.GetRequiredService<PaletteHost>();

            Dictionary<string, QuickPickItem> items = List(palette);

            Assert.IsTrue(items.ContainsKey("AddBoxVolume"), "The volumes are listed in a level of the new engine.");
            Assert.IsTrue(items["Switch2DMode"].IsEnabled);
            Assert.IsFalse(items["SmoothFloor"].IsEnabled, "The menu dims the sector commands while no sector is selected.");
            Assert.IsFalse(string.IsNullOrEmpty(items["SmoothFloor"].Detail), "A dimmed row says why.");
        });
    }

    [TestMethod]
    public void ATextWithNoPrefixListsTheCommandsAndTheListOfModesStillOpens()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TR4);
            using var rig = GroupHostRig.Create(editor, localized: true);
            var palette = rig.Services.GetRequiredService<PaletteHost>();

            // The editor has no files mode, so the empty prefix must not be left with an empty list.
            palette.Controller.Open(string.Empty);
            UiPump.WaitUntil(() => Rows(palette).ContainsKey("Switch2DMode"), "the commands to be listed for a text with no prefix");

            palette.Controller.SetText("?");
            UiPump.WaitUntil(() => Rows(palette) is { Count: > 0 } modes && !modes.ContainsKey("Switch2DMode"), "a question mark to list the modes and not the commands");
            Assert.AreEqual(1, Rows(palette).Count, "The list of modes shows the command mode once.");
        });
    }

    [TestMethod]
    public void AcceptingARowRunsThatCommandOnTheEditor()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor, localized: true);
            var palette = rig.Services.GetRequiredService<PaletteHost>();

            Assert.AreNotEqual(EditorMode.Map2D, editor.Mode);

            palette.Open(PaletteModes.Commands, "switch to 2D map");
            UiPump.WaitUntil(() => palette.Controller.State.Rows.FirstOrDefault(static row => row.Item is not null)?.Item?.Key == "Switch2DMode", "the command for the 2D map to lead the list");

            Assert.IsTrue(Accept(palette));
            UiPump.WaitUntil(() => editor.Mode == EditorMode.Map2D, "the command to run on the editor");
            Assert.IsFalse(palette.IsOpen, "Accepting closes the palette.");
        });
    }

    private static Dictionary<string, QuickPickItem> List(PaletteHost palette)
    {
        palette.Open(PaletteModes.Commands);
        UiPump.WaitUntil(() => Rows(palette).Count > 0, "the palette to list");

        return Rows(palette);
    }

    private static Dictionary<string, QuickPickItem> Rows(PaletteHost palette)
        => palette.Controller.State.Rows.Select(static row => row.Item).OfType<QuickPickItem>().ToDictionary(static item => item.Key);

    private static bool Accept(PaletteHost palette)
    {
        Task<bool> accepted = palette.Controller.AcceptAsync();

        UiPump.Await(accepted);

        return accepted.Result;
    }
}
