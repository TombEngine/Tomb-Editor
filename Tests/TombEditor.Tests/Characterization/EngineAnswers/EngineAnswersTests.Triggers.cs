using TestSupport;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Features.DockableViews.TriggerList;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static void AskAboutTriggers(EngineTable table, EngineBench bench)
    {
        table.Section("Triggers");

        TriggerWindowViewModel Window(TRVersion.Game engine)
            => bench.Open(engine).Workspace.MakeWindow<TriggerWindowViewModel>(bench.Handles.SwitchTrigger, bench.Level);

        table.Ask("trigger window: the title", engine => Window(engine).Title);
        table.Ask("trigger window: the plugin and the script export of TRNG are shown", engine => Same(Window(engine).HasPlugins, Window(engine).HasScriptText));
        table.Ask("trigger list: the title", Of(bench, static opened => opened.Workspace.MakePanel<TriggerListViewModel>(), static list => list.Cleanup(), static list => list.Title));
        table.Ask("trigger list: the title after a level of the engine was opened", engine =>
        {
            var list = bench.Workspace.MakePanel<TriggerListViewModel>();

            try
            {
                _ = bench.Open(engine);

                return list.Title;
            }
            finally
            {
                list.Cleanup();
            }
        });

        table.Ask("trigger window gives a target without a script id one", engine =>
        {
            CameraInstance camera = bench.Open(engine).Place(new CameraInstance());
            var window = bench.Workspace.MakeWindow<TriggerWindowViewModel>(new TriggerInstance(s_oneSector), bench.Level);

            window.SetCurrentParameters(TriggerType.Trigger, TriggerTargetType.Camera, null, camera, null, null);
            window.AllocateNewScriptIds();

            return camera.ScriptId is not null;
        });

        AskWhatANewTriggerIs(table, bench);
    }

    // What the trigger window of Add trigger starts with, for the object that is selected.
    private static void AskWhatANewTriggerIs(EngineTable table, EngineBench bench)
    {
        foreach ((string name, Func<ObjectInstance> create) in s_objects.Where(static item => item.Name is not ("sound source" or "room sprite" or "light" or "fog bulb" or "memo" or "imported geometry")))
        {
            table.Ask($"new trigger for the selected object: {name}", engine =>
            {
                var instance = bench.Open(engine).Place((PositionBasedObjectInstance)create());

                if (instance is VolumeInstance volume)
                    volume.EventSet = bench.LevelSettings.VolumeEventSets.FirstOrDefault() as VolumeEventSet;

                _ = bench.Do(() => bench.Workspace.Get<TriggerDialog>().Add(s_oneSector, instance, null));

                return bench.TriggerWindow?.Trigger is { } trigger ? $"{trigger.TriggerType}, {trigger.TargetType}, {Target(trigger)}" : "no window";
            });
        }
    }

    private static string Target(TriggerInstance trigger)
        => trigger.Target switch
        {
            null => "no target",
            TriggerParameterUshort number => number.Key.ToString(System.Globalization.CultureInfo.InvariantCulture),
            TriggerParameterString text => text.Value ?? string.Empty,
            _ => "the object"
        };
}
