using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.WadConversion;

/// <summary>
/// The counts in a compiled animation cover exactly the entries that are written for it. A dispatch to an animation that does not exist and a command that only TombEngine knows are left
/// out, and the engine would otherwise read the entries of the next animation in their place.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationCountTests
{
    private const int Stand = 0;
    private const int Walk = 1;
    private const int Jump = 2;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR3X)]
    public void ALeftOutDispatchIsNotCounted(TRVersion.Game version)
    {
        WadStateChange broken = Change(1, new WadAnimDispatch(0, 1, 99, 0), new WadAnimDispatch(2, 3, Jump, 0));
        WadStateChange gone = Change(2, new WadAnimDispatch(0, 1, 99, 0));

        CompiledLevel level = Compile(version, lara =>
        {
            lara.Animations[Stand].StateChanges.Add(broken);
            lara.Animations[Stand].StateChanges.Add(gone);
        }, (changes, dispatches, _, _) => string.Join(' ', changes.Take(4).Select(change => change.AnimDispatch + "+" + change.NumAnimDispatches)) + " of " + dispatches.Count);

        // The two changes of the walk follow with their two dispatches and one dispatch.
        Assert.AreEqual("0+1 1+0 1+2 3+1 of 4", level.State);
        Assert.AreEqual(2, level.Warnings.Count(warning => warning.Contains("nonexistent animation 99", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR3X)]
    public void ACommandThatOnlyTombEngineKnowsIsNotCounted(TRVersion.Game version)
    {
        CompiledLevel level = Compile(version, lara =>
        {
            lara.Animations[Stand].AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.DisableInterpolation });
            lara.Animations[Stand].AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.KillEntity });
        }, (_, _, animations, commands) => string.Join(' ', animations.Take(3).Select(animation => animation.AnimCommand + "+" + animation.NumAnimCommands)) + " first " + commands[0]);

        Assert.AreEqual("0+1 1+4 12+1 first " + (short)WadAnimCommandType.KillEntity, level.State);
    }

    private static WadStateChange Change(ushort state, params WadAnimDispatch[] dispatches)
    {
        var change = new WadStateChange { StateId = state };
        change.Dispatches.AddRange(dispatches);

        return change;
    }

    private static CompiledLevel Compile(TRVersion.Game version, Action<WadMoveable> changeLara,
        Func<IReadOnlyList<tr_state_change>, IReadOnlyList<tr_anim_dispatch>, IReadOnlyList<tr_animation>, IReadOnlyList<short>, string> describe)
    {
        Level level = CompileLevels.Build("Steps", version);
        changeLara(level.Settings.WadTryGetMoveable(WadMoveableId.Lara));

        return CompiledLevel.Compile(level, compiler => describe(
            Entries<tr_state_change>(compiler, "_stateChanges"),
            Entries<tr_anim_dispatch>(compiler, "_animDispatches"),
            Entries<tr_animation>(compiler, "_animations"),
            Entries<short>(compiler, "_animCommands")));
    }

    private static IReadOnlyList<T> Entries<T>(LevelCompiler compiler, string field)
        => [.. CompilerStateText.Entries(CompilerStateText.RequiredField(compiler, field)).Cast<T>()];
}
