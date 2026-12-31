using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Lights;
using TombEditor.Features.ColorEditing;
using TombEditor.Features.DockableViews.LightingPanel;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static void AskAboutLights(EngineTable table, EngineBench bench)
    {
        table.Section("Lights");

        foreach (LightType type in Enum.GetValues<LightType>())
        {
            table.Ask($"lighting panel, {type}: dynamic shadows enabled", engine => LightPanel(bench, engine, type, static panel => panel.CanCastDynamicShadows));
            table.Ask($"lighting panel, {type}: use for imported geometry enabled", engine => LightPanel(bench, engine, type, static panel => panel.CanIlluminateGeometry));
        }

        table.Ask("menu: Add fog bulb", engine => PlacedBy(bench.Open(engine), "AddFogBulb"));
        AskAboutLightColors(table, bench);
    }

    // What a menu command gives the mouse to place, or what it says instead.
    private static object? PlacedBy(EngineBench bench, string command)
    {
        bench.Workspace.Modes.SetAction(null);

        EngineAnswer answer = bench.Do(() => CommandHandler.GetCommand(command).Execute(new CommandArgs(null, bench.Workspace.Get<LevelSession>())));

        return bench.Workspace.Modes.Action is IEditorActionPlace place ? "places a " + place.CreateInstance(bench.Level, bench.Handles.Hall).GetType().Name : answer;
    }

    private static void AskAboutLightColors(EngineTable table, EngineBench bench)
    {
        foreach (LightType type in new[] { LightType.Point, LightType.FogBulb })
        {
            table.Ask($"color of a new light with a palette color of 128, 64, 32: {type}", engine =>
            {
                _ = bench.Open(engine);
                bench.Workspace.Picks.UsePaletteColor(new TombLib.Utils.ColorC(128, 64, 32));
                bench.Workspace.Get<LightInteractiveCommands>().BeginPlacement(type);

                return Color(((LightInstance)bench.Workspace.StartedAction<EditorActionPlace>().CreateInstance(bench.Level, bench.Handles.Hall)).Color);
            });
        }

        table.Ask("ambient light of the room picked as red in the color picker", engine =>
        {
            _ = bench.Open(engine);
            bench.PickedColor = new Vector3(0.75f, 0.25f, 0.25f);

            return bench.Do(() => bench.Workspace.Get<AmbientLightEditor>().EditSelected());
        });
        table.Ask("ambient light of the room picked as red in the color picker: the light of the room", engine =>
        {
            _ = bench.Open(engine);
            bench.PickedColor = new Vector3(0.75f, 0.25f, 0.25f);
            bench.Workspace.Get<AmbientLightEditor>().EditSelected();

            return Color(bench.Handles.Hall.Properties.AmbientLight);
        });
    }

    private static object? LightPanel(EngineBench bench, TRVersion.Game engine, LightType type, Func<LightingViewModel, object?> read)
        => Of(bench, opened =>
        {
            _ = opened.Place(new LightInstance(type));

            return opened.Workspace.MakePanel<LightingViewModel>();
        }, static panel => panel.Cleanup(), read)(engine);

    private static string Color(Vector3 color)
        => FormattableString.Invariant($"{color.X:0.##} {color.Y:0.##} {color.Z:0.##}");
}
