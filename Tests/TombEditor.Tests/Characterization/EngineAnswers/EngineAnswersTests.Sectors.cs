using System.Windows.Media;
using TestSupport;
using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Tests.Infrastructure;
using TombLib.Icons;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static readonly string[] s_sectorFlags =
        ["box", "death", "deathLava", "deathElectricity", "monkeyswing", "climbNorth", "climbEast", "climbSouth", "climbWest", "notWalkable", "beetle", "triggerTriggerer"];

    private static readonly (string Name, string Command)[] s_sectorFlagItems =
        [("climb north", "SetClimbPositiveZ"), ("monkey swing", "SetMonkeyswing"), ("beetle", "SetBeetleCheckpoint"), ("trigger triggerer", "SetTriggerTriggerer")];

    private static void AskAboutSectors(EngineTable table, EngineBench bench)
    {
        table.Section("Sectors and geometry");

        void Ask(string question, Func<SectorOptionsViewModel, object?> read)
            => table.Ask(question, Of(bench, static bench => bench.Workspace.MakePanel<SectorOptionsViewModel>(), static panel => panel.Cleanup(), read));

        Ask("climbing: enabled in the sector panel", static panel => panel.SupportsClimbing);
        Ask("monkey swing: enabled in the sector panel", static panel => panel.SupportsMonkeySwing);
        Ask("beetle: enabled in the sector panel", static panel => panel.SupportsBeetleCheckpoint);
        Ask("trigger triggerer: enabled in the sector panel", static panel => panel.SupportsTriggerTriggerer);
        Ask("picture of the beetle button in the sector panel", static panel => PictureName(panel.BeetleIcon, "Sectortype/Beetle", "Sectortype/MinecartRight"));
        Ask("picture of the trigger triggerer button in the sector panel", static panel => PictureName(panel.TriggerTriggererIcon, "Sectortype/TriggerTriggerer", "Sectortype/MinecartLeft"));

        foreach (string flag in s_sectorFlags)
            table.Ask($"sectors.set-flag {flag}", engine => bench.Open(engine).Command("sectors.set-flag", new { room = 0, area = Area(6, 2, 7, 2), flag }));

        foreach ((string name, string command) in s_sectorFlagItems)
        {
            table.Ask($"{name}: the menu item", engine =>
            {
                _ = bench.Open(engine);
                Selection.InSectors.Apply(bench.Workspace, bench.Handles);

                return bench.Press(command);
            });
        }
    }

    private static object Area(int x0, int z0, int x1, int z1)
        => new { x0, z0, x1, z1 };

    private static string PictureName(ImageSource picture, params string[] names)
        => names.FirstOrDefault(name => ReferenceEquals(IconSources.LoadLive(name), picture)) ?? "another picture";
}
