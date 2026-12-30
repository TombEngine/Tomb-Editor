using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Tests.Characterization;
using WadChange = WadTool.Extensions.WadChange;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The undo and the redo of several edits that are one step, whatever each of them changes: the file of the wad is the same to the byte.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EditGroupUndoTests
{
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_other = new(WadObjectKind.Static, 6);
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);

    /// <summary>What makes several edits one step.</summary>
    public enum Together
    {
        /// <summary>A group that an extension opens.</summary>
        Group,

        /// <summary>A run of a command of an extension.</summary>
        Command
    }

    [TestMethod]
    [DataRow(Together.Group, "light map")]
    [DataRow(Together.Group, "map light")]
    [DataRow(Together.Group, "light pack")]
    [DataRow(Together.Group, "pack light")]
    [DataRow(Together.Group, "map pack")]
    [DataRow(Together.Group, "light map unlight pack")]
    [DataRow(Together.Group, "light replace map")]
    [DataRow(Together.Command, "light map")]
    [DataRow(Together.Command, "map light")]
    [DataRow(Together.Command, "pack unlight light")]
    public async Task TheLightingAndTheTexturesOfOneMesh_AreOneStep(Together together, string work)
    {
        using ToolScope scope = Open(TRVersion.Game.TR4);
        UndoHistory history = WadHistory.Of(scope.Workspace.Destination!).History;
        byte[] start = WadBytes.Save(scope.Wads.Destination);

        // An older step of the same mesh can only be undone when the group is taken back whole.
        await RunAsync(scope, Together.Group, [[new SetTextureMapping(s_static, TextureMapping.Pages)]]);
        byte[] before = WadBytes.Save(scope.Wads.Destination);

        await RunAsync(scope, together, [.. work.Split(' ').Select(name => new[] { Create(name) })]);
        byte[] after = WadBytes.Save(scope.Wads.Destination);

        Assert.AreEqual(2, history.UndoDescriptions.Count);

        for (int i = 0; i < 2; i++)
        {
            await StepAsync(history.UndoAsync(), scope, before, "undo of the group");
            await StepAsync(history.UndoAsync(), scope, start, "undo of the older step");
            await StepAsync(history.RedoAsync(), scope, before, "redo of the older step");
            await StepAsync(history.RedoAsync(), scope, after, "redo of the group");
        }

        static WadChange Create(string name) => name switch
        {
            "light" => new SetLighting(s_static, WadLighting.Normals),
            "unlight" => new SetLighting(s_static, WadLighting.VertexColors),
            "map" => new SetTextureMapping(s_static, TextureMapping.Tiles),
            "pack" => new PackTextures([s_static]),
            _ => new ResizeObject(s_static, new Vector3(2))
        };
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 1)]
    [DataRow(TRVersion.Game.TR4, 2)]
    [DataRow(TRVersion.Game.TombEngine, 3)]
    [DataRow(TRVersion.Game.TombEngine, 4)]
    public async Task AnyMixOfEdits_IsUndoneAndRedoneToTheByte(TRVersion.Game version, int seed)
    {
        var random = new Random(seed);
        int mixed = 0;

        for (int round = 0; round < 25; round++)
        {
            using ToolScope scope = Open(version);
            UndoHistory history = WadHistory.Of(scope.Workspace.Destination!).History;
            var states = new List<(byte[] Bytes, string Work)> { (WadBytes.Save(scope.Wads.Destination), "the start") };

            for (int step = 0; step < 6; step++)
            {
                WadChange[][] edits = [.. Enumerable.Range(0, random.Next(2, 6)).Select(_ => Enumerable.Range(0, random.Next(1, 3)).Select(_ => CreateChange(random)).ToArray())];
                int steps = history.UndoDescriptions.Count;
                WadChange[] done = await RunAsync(scope, (Together)random.Next(2), edits);

                if (done.Length == 0)
                    continue;

                Assert.AreEqual(steps + 1, history.UndoDescriptions.Count, "The edits are one step.");
                states.Add((WadBytes.Save(scope.Wads.Destination), string.Join(", ", done.Select(static change => change.ToString()))));

                if (done.OfType<SetLighting>().Any() && done.Any(static change => change is SetTextureMapping or PackTextures))
                    mixed++;
            }

            // The way back and forth, from every step.
            for (int i = states.Count - 2; i >= 0; i--)
            {
                string text = $"round {round}, {states[i + 1].Work}";

                await StepAsync(history.UndoAsync(), scope, states[i].Bytes, "undo in " + text);
                await StepAsync(history.RedoAsync(), scope, states[i + 1].Bytes, "redo in " + text);
                await StepAsync(history.UndoAsync(), scope, states[i].Bytes, "second undo in " + text);
            }

            for (int i = 1; i < states.Count; i++)
                await StepAsync(history.RedoAsync(), scope, states[i].Bytes, $"last redo in round {round}, {states[i].Work}");
        }

        Assert.IsTrue(mixed > 30, $"Only {mixed} steps changed both the lighting and the textures.");
    }

    // Applies the edits as one step and tells the changes of those that did something. A random edit can be refused, for example because the object is gone.
    private static async Task<WadChange[]> RunAsync(ToolScope scope, Together together, WadChange[][] edits)
    {
        var runs = new ExtensionRuns();
        IWadEdits own = scope.CreateEdits("Painter", runs: runs);
        var done = new List<WadChange>();

        if (together is Together.Group)
            await own.RunGroupAsync("Paint", ApplyAsync);
        else
            await RunCommandAsync();

        return [.. done];

        async Task RunCommandAsync()
        {
            using ExtensionRun run = runs.BeginCommand("Paint...", "test.painter");

            await ApplyAsync();
        }

        async Task ApplyAsync()
        {
            foreach (WadChange[] changes in edits)
            {
                WadEditOutcome outcome = await own.ApplyAsync(new WadEdit("Part", changes));

                Assert.AreNotEqual(RefusalKind.Failed, outcome.Refusal, outcome.Reason);

                if (outcome.Kind == OutcomeKind.Done)
                    done.AddRange(changes);
            }
        }
    }

    private static async Task StepAsync(ValueTask<UndoResult> step, ToolScope scope, byte[] expected, string what)
    {
        UndoResult result = await step;

        Assert.AreEqual(UndoOutcome.Applied, result.Outcome, what);
        Assert.IsTrue(expected.AsSpan().SequenceEqual(WadBytes.Save(scope.Wads.Destination)), "The file differs after the " + what);
    }

    // Most of the changes go into the meshes of the same few objects.
    private static WadChange CreateChange(Random random)
    {
        WadSlot slot = random.Next(4) switch { 0 => s_other, 1 => s_moveable, _ => s_static };
        var free = new WadSlot(WadObjectKind.Static, (uint)random.Next(50, 53));

        return random.Next(16) switch
        {
            0 or 1 or 2 => new SetLighting(slot, WadLighting.Normals),
            3 or 4 or 5 => new SetLighting(slot, WadLighting.VertexColors),
            6 or 7 => new SetTextureMapping(slot, TextureMapping.Pages),
            8 or 9 => new SetTextureMapping(slot, TextureMapping.Tiles),
            10 => new PackTextures(random.Next(2) == 0 ? [slot] : [s_static, s_moveable]),
            11 => new ResizeObject(slot, new Vector3(random.Next(1, 3), 1, 1)),
            12 => new EditAnimations(s_moveable, [new ReverseFrames(random.Next(3))]),
            13 => random.Next(2) == 0 ? new CopyObjects(WadPlace.Destination, [new WadCopy(slot, slot with { Number = free.Number })]) { Replace = true } : new CreateObject(free),
            14 => random.Next(3) switch { 0 => new DeleteObject(free), 1 => new MoveObject(s_other, free), _ => new MoveObject(free, s_other) },
            _ => random.Next(3) == 0 ? new SetAnimatedTextures([]) : new SetOwnData(ExtensionData.FromText(1, "Note " + random.Next(5)))
        };
    }

    private static ToolScope Open(TRVersion.Game version)
    {
        Wad2 wad = WadFixture.Create();
        wad.GameVersion = version;

        var scope = new ToolScope { Wads = { Destination = wad } };
        scope.Wads.MarkSaved();

        return scope;
    }
}
