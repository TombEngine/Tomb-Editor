using TestSupport;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Features.DockableViews.TriggerList;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    private static readonly TriggerTargetType[] s_targetsWithANumber = [TriggerTargetType.FinishLevel, TriggerTargetType.PlayAudio, TriggerTargetType.FlipEffect, TriggerTargetType.Secret];

    private static void AskAboutTriggers(EngineTable table, EngineBench bench)
    {
        table.Section("Triggers");

        TriggerWindowViewModel Window(TRVersion.Game engine)
            => new(bench.Open(engine).Handles.SwitchTrigger, bench.Level);

        table.Ask("trigger window: the title", engine => Window(engine).Title);
        table.Ask("trigger window: the plugin and the script export of TRNG are shown", engine => Same(Window(engine).HasPlugins, Window(engine).HasScriptText));
        table.Ask("trigger list: the title", Of(bench, static opened => opened.Editor.MakePanel<TriggerListViewModel>(), static list => list.Cleanup(), static list => list.Title));
        table.Ask("trigger list: the title after a level of the engine was opened", engine =>
        {
            var list = bench.Editor.MakePanel<TriggerListViewModel>();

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

        table.Ask("triggers.options: the trigger types", engine => bench.Open(engine).Result("triggers.options", new { }, static result => Texts(result.GetProperty("types"))));

        foreach (TriggerType type in new[] { TriggerType.Trigger, TriggerType.Heavy, TriggerType.ConditionNg })
        {
            table.Ask($"triggers.options: the target types of {type}",
                engine => bench.Open(engine).Result("triggers.options", new { type }, static result => Texts(result.GetProperty("targetTypes"))));
        }

        foreach (TriggerType type in Enum.GetValues<TriggerType>())
        {
            table.Ask($"triggers.add of the type {type}", engine =>
                bench.Open(engine).Command("triggers.add", new { room = 0, area = OneSector, type, targetType = "object", target = new { @object = bench.Target(bench.Handles.Door) } }));
        }

        foreach (TriggerTargetType targetType in s_targetsWithANumber)
        {
            table.Ask($"triggers.add with the target type {targetType}",
                engine => bench.Open(engine).Command("triggers.add", new { room = 0, area = OneSector, type = "trigger", targetType, target = new { number = 1 } }));
        }

        table.Ask("triggers.add with a volume event", engine => bench.Open(engine).Command("triggers.add",
            new { room = 0, area = OneSector, type = "trigger", targetType = "volumeEvent", target = new { text = "Trap events" }, timer = new { number = 0 } }));
        table.Ask("triggers.add with a plugin", engine => bench.Open(engine).Command("triggers.add",
            new { room = 0, area = OneSector, type = "trigger", targetType = "flipEffect", target = new { number = 1 }, plugin = new { number = 0 } }));
        table.Ask("triggers.add gives a target without a script id one", engine =>
        {
            CameraInstance camera = bench.Open(engine).Place(new CameraInstance());

            _ = bench.Command("triggers.add", new { room = 0, area = OneSector, type = "trigger", targetType = "camera", target = new { @object = bench.Target(camera) } });

            return camera.ScriptId is not null;
        });
        table.Ask("trigger window gives a target without a script id one", engine =>
        {
            CameraInstance camera = bench.Open(engine).Place(new CameraInstance());
            var window = new TriggerWindowViewModel(new TriggerInstance(s_oneSector), bench.Level);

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

                _ = bench.Do(() => TriggerDialog.Add(bench.Editor, bench.Handles.Hall, s_oneSector, instance, null));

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

    private static object OneSector { get; } = new { x0 = 6, z0 = 2, x1 = 6, z1 = 2 };
}
