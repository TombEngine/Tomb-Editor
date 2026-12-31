using TestSupport;
using TombEditor.Controls.Panel3D;
using TombEditor.Features.Dialogs.Camera;
using TombEditor.Features.Dialogs.FlybyCamera;
using TombEditor.Features.FlybyTimeline;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static void AskAboutCameras(EngineTable table, EngineBench bench)
    {
        table.Section("Cameras and flybys");

        CameraWindowViewModel CameraWindow(TRVersion.Game engine)
            => bench.Open(engine).Workspace.MakeWindow<CameraWindowViewModel>(bench.Handles.Camera);

        table.Ask("camera window: the modes", engine => CameraWindow(engine).Modes.Select(static item => item.Mode));
        table.Ask("camera window: the glide out is enabled", engine => CameraWindow(engine).IsGlideOutEnabled);

        AskAboutFlybys(table, bench);
    }

    private static void AskAboutFlybys(EngineTable table, EngineBench bench)
    {
        foreach (bool converts in new[] { false, true })
        {
            string setting = converts ? "on" : "off";

            EngineBench Opened(TRVersion.Game engine)
                => bench.Open(engine, settings => settings.TrxConvertFlybysToCinematicFrames = converts);

            table.Ask($"flyby window: the flags are shown, with the conversion to cinematic frames {setting}", engine => bench.Workspace.MakeWindow<FlybyCameraWindowViewModel>(Opened(engine).Handles.FlybyFirst).ShowFlags);
        }

        table.Ask("menu: Add flyby camera", engine => PlacedBy(bench.Open(engine), "AddFlybyCamera"));
        table.Ask("flyby window: the depth of field is shown", engine => bench.Workspace.MakeWindow<FlybyCameraWindowViewModel>(bench.Open(engine).Handles.FlybyFirst).HasDepthOfField);
        table.Ask("flyby window: the texts of the flags", engine => bench.Workspace.MakeWindow<FlybyCameraWindowViewModel>(bench.Open(engine).Handles.FlybyFirst).Flags.Select(static flag => flag.Label));

        table.Ask("flyby preview: a pause is smooth", static engine => FlybyConstants.UseSmoothPause(Level.CreateSimpleLevel(engine)));
        table.Ask("depth of field is drawn for the selected flyby camera", engine => DrawsDepthOfField(bench.Open(engine)));
    }

    private static object? DrawsDepthOfField(EngineBench bench)
    {
        FlybyCameraInstance camera = bench.Handles.FlybyFirst;

        camera.DofMode = DofMode.Full;
        camera.DofStrength = 1.0f;
        bench.Workspace.Selection.SelectObject(camera);

        using Panel3D panel = TestPanels.Of(bench.Workspace).CreateViewport();

        return panel.BuildDofOverlay() is not null;
    }
}
