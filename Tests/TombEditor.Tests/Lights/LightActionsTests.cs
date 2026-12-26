using System.Numerics;
using TombEditor.Commands.Lights;
using TombEditor.Features.DockableViews.LightingPanel;
using TombEditor.Lights;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib.LevelData;

namespace TombEditor.Tests.Lights;

/// <summary>The actions that place lights and change the selected one: what each tells, whether it relights the room, and which leave an undo step.</summary>
/// <remarks>The goldens are the files of <c>Lights/Goldens</c>.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class LightActionsTests
{
    [TestMethod]
    public void LightsToPlace()
    {
        var log = new ActionLog("Lights");

        foreach (TRVersion.Game game in new[] { TRVersion.Game.TR4, TRVersion.Game.TombEngine })
        {
            foreach (LightType type in new[] { LightType.Point, LightType.FogBulb })
            {
                log.Write($"{type} in {game}", static s => s.Workspace.Picks.UsePaletteColor(new TombLib.Utils.ColorC(128, 64, 32)), s =>
                {
                    s.Workspace.Get<LightInteractiveCommands>().BeginPlacement(type);

                    var action = s.Workspace.StartedAction<EditorActionPlace>();
                    var light = (LightInstance)action.CreateInstance(s.Level, s.Room1);

                    return $"repeats {action.Repeat}, {light.Type} {light.Color}";
                }, game);
            }
        }

        log.Verify();
    }

    [TestMethod]
    public void Values()
    {
        var log = new ActionLog("Lights");

        foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.Lighting })
        {
            log.Write($"type, mode {mode}", s => Select(s, mode), static s =>
            {
                s.Workspace.MakePanel<LightingViewModel>().SelectedLightType = (int)LightType.Spot;
                return s.Light.Type;
            });
            log.Write($"quality, mode {mode}", s => Select(s, mode), static s =>
            {
                s.Workspace.MakePanel<LightingViewModel>().SelectedLightQuality = (int)LightQuality.High;
                return s.Light.Quality;
            });

            foreach (bool relight in new[] { true, false })
            {
                foreach (bool pushUndo in new[] { true, false })
                    log.Write($"value, mode {mode}, relights {relight}, undo {pushUndo}", s => Select(s, mode), s => SetIntensity(s, s.Light.Intensity + 1.0f, pushUndo, relight));
            }
        }

        log.Write("the type that the light has", static s => Select(s, EditorMode.Lighting), static s => { s.Workspace.MakePanel<LightingViewModel>().SelectedLightType = (int)LightType.Point; });
        log.Write("the quality that the light has", static s => Select(s, EditorMode.Lighting), static s => { s.Workspace.MakePanel<LightingViewModel>().SelectedLightQuality = (int)LightQuality.Default; });
        log.Write("the value that the light has", static s => Select(s, EditorMode.Lighting), static s => SetIntensity(s, s.Light.Intensity, true, true));
        log.Write("no value", static s => Select(s, EditorMode.Lighting), static s => SetIntensity(s, null, true, true));

        log.Write("a camera is selected", static s => s.Workspace.Selection.SelectObject(s.Camera), static s =>
        {
            var panel = s.Workspace.MakePanel<LightingViewModel>();

            panel.SelectedLightType = (int)LightType.Spot;
            panel.SelectedLightQuality = (int)LightQuality.High;
            panel.Intensity = 5.0m;
            panel.EditLightColorCommand.Execute(null);
        });

        log.Verify();
    }

    [TestMethod]
    public void Colors()
    {
        var log = new ActionLog("Lights");
        var red = new Vector3(0.5f, 0.125f, 0.0f);

        foreach (EditorMode mode in new[] { EditorMode.Geometry, EditorMode.Lighting })
        {
            log.Write($"picked, mode {mode}", s => Select(s, mode), s => PickColor(s, red, red));
            log.Write($"cancelled after a try, mode {mode}", s => Select(s, mode), s => PickColor(s, red, null));
        }

        log.Write("the color that the light has, after a try", static s => Select(s, EditorMode.Lighting), s => PickColor(s, red, s.Light.Color * 0.5f));

        foreach (TRVersion.Game game in new[] { TRVersion.Game.TR4, TRVersion.Game.TombEngine })
        {
            log.Write($"fog bulb in {game}", static s =>
            {
                Select(s, EditorMode.Geometry);
                s.Light.Type = LightType.FogBulb;
            }, s => PickColor(s, red, red), game);
        }

        log.Verify();
    }

    private static void PickColor(RoomStructureScenario s, Vector3 tried, Vector3? picked)
    {
        using var services = new DialogServiceScope { TriedColor = tried, PickedColor = picked };

        s.Workspace.Get<LightEdits>().PickColor(s.Light);
    }

    private static object SetIntensity(RoomStructureScenario s, float? intensity, bool pushUndo, bool relight)
    {
        if (intensity is { } value)
            s.Workspace.Get<LightEdits>().Set(s.Light, value, static (light, value) => light.Intensity == value, static (light, value) => light.Intensity = value, pushUndo, relight);

        return s.Light.Intensity;
    }

    private static void Select(RoomStructureScenario s, EditorMode mode)
    {
        s.Workspace.Selection.SelectObject(s.Light);
        s.Workspace.Modes.SwitchMode(mode);
    }
}
