using System.Numerics;
using System.Text.Json;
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
            object Added() => new { room = 0, x = 6, z = 2, type };

            table.Ask($"lights.add {type}", engine => bench.Open(engine).Command("lights.add", Added()));
            table.Ask($"lights.add {type}: baked into the rooms", engine => bench.Open(engine).Result("lights.add", Added(), static result => result.GetProperty("support").GetProperty("bakedIntoRooms").GetBoolean()));
            table.Ask($"lights.add {type}: lights the moveables", engine => bench.Open(engine).Result("lights.add", Added(), static result => result.GetProperty("support").GetProperty("lightsMoveables").GetBoolean()));
            table.Ask($"lights.add {type}: what the answer says about the light", engine => bench.Open(engine).Result("lights.add", Added(), static result => Texts(result.GetProperty("support").GetProperty("notes"))));
            table.Ask($"lights.add {type} that casts dynamic shadows",
                engine => bench.Open(engine).Command("lights.add", new { room = 0, x = 6, z = 2, type, settings = new { castsDynamicShadows = true } }));
            table.Ask($"lights.add {type} with a color",
                engine => bench.Open(engine).Command("lights.add", new { room = 0, x = 6, z = 2, type, settings = new { color = new { r = 0.5, g = 0.25, b = 1.0 } } }));
            table.Ask($"lights.add {type} with a color: the color of the light", engine =>
            {
                EngineAnswer added = bench.Open(engine).Command("lights.add", new { room = 0, x = 6, z = 2, type, settings = new { color = new { r = 0.5, g = 0.25, b = 1.0 } } });

                return added.Text == "accepted" ? Color(bench.Handles.Hall.Objects.OfType<LightInstance>().Last().Color) : added;
            });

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

        table.Ask("lights.set-room-ambient of a red color", engine => bench.Open(engine).Command("lights.set-room-ambient", new { rooms = new[] { 0 }, color = Red }));
        table.Ask("lights.set-room-ambient of a red color: converted to gray",
            engine => bench.Open(engine).Result("lights.set-room-ambient", new { rooms = new[] { 0 }, color = Red }, static result => result.GetProperty("convertedToGray").GetBoolean()));
        table.Ask("lights.set-room-ambient of a red color: the light of the room", engine =>
        {
            _ = bench.Open(engine).Command("lights.set-room-ambient", new { rooms = new[] { 0 }, color = Red });

            return Color(bench.Handles.Hall.Properties.AmbientLight);
        });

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
        table.Ask("lights.set-room-sun", engine => bench.Open(engine).Command("lights.set-room-sun", new { rooms = new[] { 0 }, settings = new { intensity = 0.5 } }));
    }

    private static object Red { get; } = new { r = 1.5, g = 0.5, b = 0.5 };

    private static object? LightPanel(EngineBench bench, TRVersion.Game engine, LightType type, Func<LightingViewModel, object?> read)
        => Of(bench, opened =>
        {
            _ = opened.Place(new LightInstance(type));

            return opened.Workspace.MakePanel<LightingViewModel>();
        }, static panel => panel.Cleanup(), read)(engine);

    private static string Color(Vector3 color)
        => FormattableString.Invariant($"{color.X:0.##} {color.Y:0.##} {color.Z:0.##}");

    private static string[] Texts(JsonElement list)
        => [.. list.EnumerateArray().Select(static item => item.ToString())];
}
