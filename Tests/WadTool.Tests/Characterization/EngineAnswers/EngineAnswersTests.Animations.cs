using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Text.Json;
using TestSupport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using TombLib.WPF.Services;
using WadTool.Commands;
using WadTool.Controls;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.StateChangesEditor;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Tests.Characterization.EngineAnswers;

public sealed partial class EngineAnswersTests
{
    private static void AskAboutAnimations(EngineTable table, WadBench bench)
    {
        table.Section("Animations");

        table.Ask("animation command editor: the commands", engine => OfCommandEditor(bench, engine, static editor => editor.comboCommandType.Items));
        table.Ask("animation command editor: the conditions of a sound", engine => OfCommandEditor(bench, engine, static editor => editor.comboPlaySoundConditions.Items));
        table.Ask("animation command editor: the condition of a flip effect can be chosen", engine => OfCommandEditor(bench, engine, static editor => editor.comboFlipeffectConditions.IsEnabled));

        foreach (WadAnimCommandType type in Enum.GetValues<WadAnimCommandType>())
            table.Ask($"animation.setCommands: {type}", engine => SetCommand(bench, engine, new AnimCommandArgument(CommandNames.CamelName(type))));

        foreach (WadSoundEnvironmentType condition in Enum.GetValues<WadSoundEnvironmentType>())
            table.Ask($"animation.setCommands: a sound that plays in {condition}", engine => SetCommand(bench, engine, new AnimCommandArgument("playSound", SoundId: 1, Condition: CommandNames.CamelName(condition))));

        foreach (WadFootstepFlipeffectCondition condition in Enum.GetValues<WadFootstepFlipeffectCondition>())
            table.Ask($"animation.setCommands: an effect for {condition}", engine => SetCommand(bench, engine, new AnimCommandArgument("flipEffect", Effect: 32, Condition: CommandNames.CamelName(condition))));

        table.Ask("animation.setStateChanges", engine => SetStateChange(bench, engine, new StateChangeArgument(2, 0, 0, 0, 0)));
        table.Ask("animation.setStateChanges with nextHighFrame", engine => SetStateChange(bench, engine, new StateChangeArgument(2, 0, 0, 0, 0, NextHighFrame: 1)));
        table.Ask("animation.setStateChanges with blendFrames", engine => SetStateChange(bench, engine, new StateChangeArgument(2, 0, 0, 0, 0, BlendFrames: 4)));
        table.Ask("animation.setStateChanges with blendCurve", engine => SetStateChange(bench, engine, new StateChangeArgument(2, 0, 0, 0, 0, BlendCurve: new BlendCurveValue(0.0f, 0.0f, 1.0f, 1.0f))));

        table.Ask("animation.setStateChanges: the highest frame that the next animation starts at, with nothing about a next high frame",
            engine => Enumerable.Range(0, 200).Last(frame => SetStateChange(bench, engine, new StateChangeArgument(2, 0, 0, 0, frame)).Text == "accepted"));

        foreach (string property in new[] { "nextHighFrame", "blendFrames", "blendCurve" })
        {
            table.Ask($"animation.get: tells {property}", engine => bench.Open(engine).Result(WadToolCommandIds.AnimationGet, new AnimationSourceArgument(s_moveable, 1),
                result => result.GetProperty("stateChanges")[0].GetProperty(property).ValueKind != JsonValueKind.Null));
        }

        table.Ask("state changes window: shows the next high frame and the blend", engine => OfAnimations(bench, engine, static (_, editor) =>
        {
            var window = new StateChangesEditorWindowViewModel(editor.Editor, editor.Editor.Animations[0], localizationService: new LocalizationService());

            window.Detach();

            return window.HasBlending;
        }));

        table.Ask("animation editor: shows the blending, the root motion and the option to draw the skin", engine => OfAnimations(bench, engine, static (_, editor) => editor.HasBlending && editor.HasRootMotion && editor.HasSkinnedMeshes));

        foreach (SoundPreviewType condition in Enum.GetValues<SoundPreviewType>())
        {
            table.Ask($"animation editor: the sound condition after a restart with {condition}", engine => OfAnimations(bench, engine, (opened, _) => opened.Host.Session.Configuration.AnimationEditor_SoundPreviewType,
                () => bench.Host.Session.Configuration.AnimationEditor_SoundPreviewType = condition));

            table.Ask($"animation editor: the sound condition that a click takes after {condition}", engine => OfAnimations(bench, engine, (opened, editor) =>
            {
                opened.Host.Session.Configuration.AnimationEditor_SoundPreviewType = condition;
                editor.Sounds.CycleSoundConditionCommand.Execute(null);

                return opened.Host.Session.Configuration.AnimationEditor_SoundPreviewType;
            }));

            table.Ask($"animation editor: a footstep makes the sound of the material, with {condition}", engine =>
            {
                var animation = new WadAnimation();

                animation.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter2 = 32 });

                return AnimationSoundPreview.SoundsAt(animation, 0, condition, engine, 7).Any();
            });
        }

        foreach (ushort state in new ushort[] { 5, 86, 163, 21, 22, 2 })
        {
            table.Ask($"animation editor: how the preview moves Lara in the state {state}, with a speed of 1 2 3", engine => OfAnimations(bench, engine, (_, editor) =>
            {
                editor.Editor.CurrentAnim.WadAnimation.StateId = state;

                var velocity = (Vector3)Private(editor.Playback, "GetPreviewVelocity", new Vector3(1.0f, 2.0f, 3.0f))!;

                return $"{velocity.X} {velocity.Y} {velocity.Z}";
            }));
        }

        table.Ask("animation.fix: the name that the catalog gives the first animation of Lara", engine => bench.Open(engine, WithLara).Result(WadToolCommandIds.AnimationFix,
            new FixAnimationsArguments(new WadObjectIdArgument(WadObjectIdArgument.Moveable, 0), [0], [WadAnimationFix.Name]), _ => bench.Wad.Moveables[WadMoveableId.Lara].Animations[0].Name));
    }

    private static EngineAnswer SetCommand(WadBench bench, TRVersion.Game engine, AnimCommandArgument command)
        => bench.Open(engine).Command(WadToolCommandIds.AnimationSetCommands, new SetAnimCommandsArguments(s_moveable, 0, [command]));

    private static EngineAnswer SetStateChange(WadBench bench, TRVersion.Game engine, StateChangeArgument change)
        => bench.Open(engine).Command(WadToolCommandIds.AnimationSetStateChanges, new SetStateChangesArguments(s_moveable, 0, [change]));

    private static object? OfCommandEditor(WadBench bench, TRVersion.Game engine, Func<AnimCommandEditor, object?> read)
        => OfAnimations(bench, engine, (_, animations) =>
        {
            var editor = new AnimCommandEditor();

            editor.Initialize(animations.Editor);

            return read(editor);
        });

    // The animation editor without its window.
    private static object? OfAnimations(WadBench bench, TRVersion.Game engine, Func<WadBench, AnimationEditorWindowViewModel, object?> read, Action? before = null)
    {
        _ = bench.Open(engine);

        SoundPreviewType previous = bench.Host.Session.Configuration.AnimationEditor_SoundPreviewType;

        before?.Invoke();

        using EditorSession session = bench.Host.OpenEditor(new WadMoveableId(WadFixture.RichMoveableId));

        try
        {
            using var panel = new PanelRenderingAnimationEditor();

            var editor = new AnimationEditorWindowViewModel(session, bench.Host.Session.Configuration, new ReferenceLevel(),
                bench.Host.Provider.GetRequiredService<IMessenger>());

            SetField(panel, "_model", new AnimationPose(editor.Editor.Moveable));
            editor.AttachControls(panel, new AnimationTrackBar(), new BezierCurveEditor());

            return read(bench, editor);
        }
        finally
        {
            bench.Host.Session.Configuration.AnimationEditor_SoundPreviewType = previous;
        }
    }

    // The editor asks for a file when it needs a reference level and has none.
    private sealed class ReferenceLevel : IReferenceLevelService
    {
        public Level Level { get; } = Level.CreateSimpleLevel();

        public Level Load(string path)
            => Level;

        public bool LoadRememberedProject()
            => false;

        public void Unload() { }
    }
}
