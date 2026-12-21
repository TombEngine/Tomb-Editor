using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Commands;

namespace WadTool.Tests;

/// <summary>
/// The state changes and the animation commands of an animation through the command host: <c>animation.get</c> answers them in the shape that <c>animation.setStateChanges</c> and
/// <c>animation.setCommands</c> take, an edit is one step of the history, and a value that the editors would not accept is refused before anything changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolAnimationDetailTests
{
    private static readonly WadObjectIdArgument s_lara = new(WadObjectIdArgument.Moveable, 35);

    [TestMethod]
    public void TheStateChangesOfAnAnimationRoundTrip_AndValuesPastTheFramesAreRefused()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Tool.DestinationWad = WadFixture.Create();
            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            var walk = Get(host, 1);

            Assert.AreEqual(3, walk.StateChanges.Count, "One row per dispatch.");
            Assert.AreEqual(2, walk.StateChanges[0].StateId);
            Assert.AreEqual(2, walk.StateChanges[1].StateId);
            Assert.AreEqual(0, walk.StateChanges[2].StateId);
            Assert.IsNull(walk.StateChanges[1].NextHighFrame, "A wad of TR4 has no next high frame.");

            // The rows read back go back unchanged: no step.
            int steps = host.History.UndoDescriptions.Count;
            var rows = walk.StateChanges.Select(static row => new StateChangeArgument(row.StateId, row.LowFrame, row.HighFrame, row.NextAnimation, row.NextLowFrame)).ToList();

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.AnimationSetStateChanges, new SetStateChangesArguments(s_lara, 1, rows, walk.Fingerprint)).Outcome);
            Assert.AreEqual(steps, host.History.UndoDescriptions.Count);

            // A state that comes back later joins the state change of its first row.
            rows.Add(new StateChangeArgument(2, 5, 6, 2, 7));

            var edited = Run(host, WadToolCommandIds.AnimationSetStateChanges, new SetStateChangesArguments(s_lara, 1, rows, walk.Fingerprint)).ReadValue<AnimationDetails>()
                ?? throw new AssertFailedException("animation.setStateChanges answered nothing.");
            var animation = host.Tool.DestinationWad.Moveables[new WadMoveableId(35)].Animations[1];

            Assert.AreEqual(4, edited.StateChanges.Count);
            Assert.AreEqual(2, animation.StateChanges.Count);
            Assert.AreEqual(3, animation.StateChanges[0].Dispatches.Count);
            Assert.AreEqual(7, animation.StateChanges[0].Dispatches[2].NextLowFrame);
            Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count, "The edit is one step.");

            // Walk has 6 game frames and Jump 7: a high frame of 7 or a next low frame of 8 is past them, a next animation of 3 names nothing, and TR4 has no blend.
            AssertRefused(host, rows, new StateChangeArgument(2, 0, 7, 2, 0));
            AssertRefused(host, rows, new StateChangeArgument(2, 0, 6, 2, 8));
            AssertRefused(host, rows, new StateChangeArgument(2, 0, 6, 3, 0));
            AssertRefused(host, rows, new StateChangeArgument(2, 0, 6, 2, 0, BlendFrames: 2));
            Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count, "A refusal changes nothing.");

            // The undo puts the state changes back.
            Assert.AreEqual(UndoOutcome.Applied, host.History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);

            Assert.AreEqual(3, Get(host, 1).StateChanges.Count);

            // A wad of TombEngine has the next high frame and the blend, whose handles stay in the unit square as the curve editor keeps them.
            host.Tool.DestinationWad.GameVersion = TRVersion.Game.TombEngine;

            var blend = new StateChangeArgument(2, 1, 3, 2, 0, NextHighFrame: 4, BlendFrames: 2, BlendCurve: new(0.5f, 0.0f, 0.5f, 1.0f));
            var blended = Run(host, WadToolCommandIds.AnimationSetStateChanges, new SetStateChangesArguments(s_lara, 1, [blend])).ReadValue<AnimationDetails>()
                ?? throw new AssertFailedException("animation.setStateChanges answered nothing.");

            Assert.AreEqual(1, blended.StateChanges.Count);
            Assert.AreEqual(4, blended.StateChanges[0].NextHighFrame);
            Assert.AreEqual(2, blended.StateChanges[0].BlendFrames);
            Assert.AreEqual(0.5f, blended.StateChanges[0].BlendCurve?.StartHandleX);
            AssertRefused(host, [], blend with { BlendCurve = new(1.5f, 0.0f, 0.5f, 1.0f) });
            AssertRefused(host, [], blend with { NextHighFrame = 8 });
            Assert.AreEqual(0, host.Dialogs.Calls);
            Assert.AreEqual(0, host.Messages.Calls);
        });
    }

    [TestMethod]
    public void TheCommandsOfAnAnimationRoundTrip_AndOnlyWhatTheEditorOffersIsTaken()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Tool.DestinationWad = WadFixture.Create();
            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            var walk = Get(host, 1);

            CollectionAssert.AreEqual(new[] { "setPosition", "playSound", "flipEffect", "emptyHands" }, walk.Commands.Select(static command => command.Type).ToArray());
            Assert.AreEqual(-20, walk.Commands[0].Y);
            Assert.AreEqual(5, walk.Commands[1].SoundId);
            Assert.AreEqual("land", walk.Commands[1].Condition);
            Assert.AreEqual("leftFoot", walk.Commands[2].Condition);
            Assert.IsNull(walk.Commands[3].Frame);

            int steps = host.History.UndoDescriptions.Count;
            var commands = walk.Commands.Select(static command => new AnimCommandArgument(
                command.Type, command.Frame, command.X, command.Y, command.Z, command.Horizontal, command.Vertical, command.SoundId, command.Effect, command.Condition)).ToList();

            commands.RemoveAt(3);
            commands.Add(new AnimCommandArgument("setJumpDistance", Horizontal: 25, Vertical: -40));
            commands.Add(new AnimCommandArgument("playSound", Frame: 4, SoundId: 12));

            var edited = Run(host, WadToolCommandIds.AnimationSetCommands, new SetAnimCommandsArguments(s_lara, 1, commands, walk.Fingerprint)).ReadValue<AnimationDetails>()
                ?? throw new AssertFailedException("animation.setCommands answered nothing.");

            CollectionAssert.AreEqual(new[] { "setPosition", "playSound", "flipEffect", "setJumpDistance", "playSound" }, edited.Commands.Select(static command => command.Type).ToArray());
            Assert.AreEqual(-40, edited.Commands[3].Vertical);
            Assert.AreEqual("always", edited.Commands[4].Condition);
            Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count);

            // TR4 has no interpolation command and no sound under water; a type takes only its own fields; a frame is not negative.
            AssertRefused(host, new AnimCommandArgument("disableInterpolation", Frame: 1));
            AssertRefused(host, new AnimCommandArgument("playSound", Frame: 1, SoundId: 3, Condition: "underwater"));
            AssertRefused(host, new AnimCommandArgument("emptyHands", Frame: 1));
            AssertRefused(host, new AnimCommandArgument("flipEffect", Frame: -1, Effect: 3));
            AssertRefused(host, new AnimCommandArgument("teleport"));
            Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count, "A refusal changes nothing.");

            // A wad of TombEngine has them, and its effects have no foot condition.
            host.Tool.DestinationWad.GameVersion = TRVersion.Game.TombEngine;

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.AnimationSetCommands, new SetAnimCommandsArguments(s_lara, 2, [new("disableInterpolation", Frame: 1)])).Outcome);
            AssertRefused(host, new AnimCommandArgument("flipEffect", Frame: 1, Effect: 3, Condition: "rightFoot"));
        });
    }

    private static void AssertRefused(WadToolTestHost host, IReadOnlyList<StateChangeArgument> rows, StateChangeArgument bad)
    {
        var result = Run(host, WadToolCommandIds.AnimationSetStateChanges, new SetStateChangesArguments(s_lara, 1, [.. rows, bad]));

        Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome, result.Message);
    }

    private static void AssertRefused(WadToolTestHost host, AnimCommandArgument bad)
    {
        var result = Run(host, WadToolCommandIds.AnimationSetCommands, new SetAnimCommandsArguments(s_lara, 2, [bad]));

        Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome, result.Message);
    }

    private static AnimationDetails Get(WadToolTestHost host, int index)
        => Run(host, WadToolCommandIds.AnimationGet, new AnimationSourceArgument(s_lara, index)).ReadValue<AnimationDetails>() ?? throw new AssertFailedException("animation.get answered nothing.");

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);
}
