using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombEditor.Controls.Panel3D;
using TombEditor.Features.Dialogs.Camera;
using TombEditor.Features.Dialogs.FlybyCamera;
using TombEditor.Features.FlybyTimeline;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static void AskAboutCameras(EngineTable table, EngineBench bench)
    {
        table.Section("Cameras and flybys");

        CameraWindowViewModel CameraWindow(TRVersion.Game engine)
            => new(bench.Open(engine).Handles.Camera);

        table.Ask("camera window: the modes", engine => CameraWindow(engine).Modes.Select(static item => item.Mode));
        table.Ask("camera window: the move timer is enabled", engine => CameraWindow(engine).IsMoveTimerEnabled);
        table.Ask("camera window: the glide out is enabled", engine => CameraWindow(engine).IsGlideOutEnabled);

        void Edit(string question, Func<object, object> arguments)
            => table.Ask(question, engine =>
            {
                CameraInstance camera = bench.Open(engine).Place(new CameraInstance());

                return bench.Command("cameras.edit", arguments(bench.Target(camera)));
            });

        foreach (CameraInstanceMode mode in new[] { CameraInstanceMode.Locked, CameraInstanceMode.Sniper })
            Edit($"cameras.edit mode {mode}", camera => new { camera, mode });

        Edit("cameras.edit move timer", static camera => new { camera, moveTimer = 5 });
        Edit("cameras.edit glide out", static camera => new { camera, glideOut = true });

        AskAboutFlybys(table, bench);
    }

    private static void AskAboutFlybys(EngineTable table, EngineBench bench)
    {
        foreach (bool converts in new[] { false, true })
        {
            string setting = converts ? "on" : "off";

            EngineBench Opened(TRVersion.Game engine)
                => bench.Open(engine, settings => settings.TrxConvertFlybysToCinematicFrames = converts);

            table.Ask($"flybys.list: the game plays flybys, with the conversion to cinematic frames {setting}",
                engine => Opened(engine).Result("flybys.list", new { }, static result => result.GetProperty("available").GetBoolean()));
            table.Ask($"flybys.add, with the conversion to cinematic frames {setting}", engine => Opened(engine).Command("flybys.add", new { room = 0, x = 6, z = 2, sequence = 9 }));
            table.Ask($"flyby window: the flags are shown, with the conversion to cinematic frames {setting}", engine => new FlybyCameraWindowViewModel(Opened(engine).Handles.FlybyFirst, bench.Editor).ShowFlags);
        }

        table.Ask("menu: Add flyby camera", engine => PlacedBy(bench.Open(engine), "AddFlybyCamera"));
        table.Ask("flyby window: the depth of field is shown", engine => new FlybyCameraWindowViewModel(bench.Open(engine).Handles.FlybyFirst, bench.Editor).HasDepthOfField);
        table.Ask("flyby window: the texts of the flags", engine => new FlybyCameraWindowViewModel(bench.Open(engine).Handles.FlybyFirst, bench.Editor).Flags.Select(static flag => flag.Label));

        foreach (int flag in new[] { 1, 4, 12, 13 })
        {
            table.Ask($"flybys.list: the meaning of flag {flag}",
                engine => bench.Open(engine).Result("flybys.list", new { }, result => result.GetProperty("flags").EnumerateArray().ElementAt(flag).GetProperty("meaning").GetString()));
        }

        void Edit(string question, Func<object, object> arguments)
            => table.Ask(question, engine => bench.Open(engine).Command("flybys.edit", arguments(bench.Target(bench.Handles.FlybyFirst))));

        Edit("flybys.edit speed", static camera => new { camera, speed = 2.5 });
        Edit("flybys.edit flags", static camera => new { camera, setFlags = new[] { 3 } });
        Edit("flybys.edit depth of field", static camera => new { camera, depthOfField = new { mode = "full", distance = 2, range = 4, strength = 0.5 } });

        table.Ask("flyby preview: a pause is smooth", static engine => FlybyConstants.UseSmoothPause(Level.CreateSimpleLevel(engine)));
        table.Ask("depth of field is drawn for the selected flyby camera", engine => DrawsDepthOfField(bench.Open(engine)));
    }

    private static object? DrawsDepthOfField(EngineBench bench)
    {
        FlybyCameraInstance camera = bench.Handles.FlybyFirst;

        camera.DofMode = DofMode.Full;
        camera.DofStrength = 1.0f;
        bench.Editor.SelectedObject = camera;

        using var panel = ActivatorUtilities.CreateInstance<Panel3D>(bench.Services, static (ObjectInstance _, IWindowOwner _) => { });

        return panel.BuildDofOverlay() is not null;
    }
}
