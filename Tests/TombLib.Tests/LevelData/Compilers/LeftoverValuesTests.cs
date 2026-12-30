using System.Collections;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>What the classic compiler makes of values that a level has from another engine, where the editor does not offer them for the engine it is built for.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class LeftoverValuesTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void AQuicksandRoomOfAnEngineWithoutQuicksand_HasNoFlagAndAWarning(TRVersion.Game version)
    {
        (int plain, _) = RoomOf(version, RoomType.Normal);
        (int quicksand, IReadOnlyList<string> warnings) = RoomOf(version, RoomType.Quicksand);

        Assert.AreEqual(plain, quicksand);
        StringAssert.Contains(warnings.Single(static text => text.Contains("quicksand", StringComparison.Ordinal)), $"'Pit' is a quicksand room, but {version} has no quicksand");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 0x80)]
    [DataRow(TRVersion.Game.TR1X, 0x80)]
    [DataRow(TRVersion.Game.TR2X, 0x80)]
    [DataRow(TRVersion.Game.TR3X, 0x80)]
    [DataRow(TRVersion.Game.TRNG, 0x04)]
    [DataRow(TRVersion.Game.TRNGCE, 0x04)]
    public void AQuicksandRoomOfAnEngineWithQuicksand_KeepsItsFlag(TRVersion.Game version, int flag)
    {
        (int plain, _) = RoomOf(version, RoomType.Normal);
        (int quicksand, IReadOnlyList<string> warnings) = RoomOf(version, RoomType.Quicksand);

        Assert.AreEqual(plain | flag, quicksand);
        Assert.IsFalse(warnings.Any(static text => text.Contains("quicksand", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 0x1, 0x3, 0x0)]
    [DataRow(TRVersion.Game.TR2, 0x1, 0x3, 0x0)]
    [DataRow(TRVersion.Game.TR3, 0x0, 0x0, 0x0)]
    [DataRow(TRVersion.Game.TR4, 0x1, 0x1, 0x0)]
    [DataRow(TRVersion.Game.TR5, 0x1, 0x3, 0x0)]
    [DataRow(TRVersion.Game.TR1X, 0x1, 0x3, 0x4)]
    [DataRow(TRVersion.Game.TR2X, 0x1, 0x3, 0x4)]
    [DataRow(TRVersion.Game.TR3X, 0x1, 0x3, 0x4)]
    [DataRow(TRVersion.Game.TRNG, 0x1, 0x3, 0x4)]
    [DataRow(TRVersion.Game.TRNGCE, 0x1, 0x3, 0x4)]
    public void ACamera_HasTheFlagsThatTheEngineReads(TRVersion.Game version, int locked, int sniper, int glidesOut)
    {
        Level level = CompileLevels.Build(static builder =>
        {
            RoomBuilder room = builder.AddRoom("Room", 8, 4);

            // The sector of a camera is its place in the list.
            room.Add(new CameraInstance { Position = Center(1), CameraMode = CameraInstanceMode.Locked });
            room.Add(new CameraInstance { Position = Center(2), CameraMode = CameraInstanceMode.Sniper });
            room.Add(new CameraInstance { Position = Center(3), GlideOut = true });
            room.Add(new CameraInstance { Position = Center(4) });
        }, version);

        string flags = CompiledLevel.Compile(level, static compiler => string.Join(' ', ((IEnumerable)CompilerStateText.RequiredField(compiler, "_cameras")).Cast<tr_camera>()
            .OrderBy(static camera => camera.X).Select(static camera => camera.Flags))).State;

        Assert.AreEqual($"{locked} {sniper} {glidesOut} 0", flags);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, true)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TR3X, false)]
    [DataRow(TRVersion.Game.TRNG, false)]
    public void AFootstepSoundThatTheEngineDoesNotHave_IsWrittenAsItIsWithAWarning(TRVersion.Game version, bool warns)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Room", 4, 4), version);
        LevelTexture texture = level.Settings.Textures.Single();

        texture.ResizeFootStepSounds(4, 4);

        for (int x = 0; x < 4; x++)
        {
            for (int y = 0; y < 4; y++)
                texture.SetFootStepSound(x, y, TextureFootStep.Type.Custom2);
        }

        CompiledLevel compiled = CompiledLevel.Compile(level, static compiler => (TheRoom(compiler).Sectors[4 + 1].BoxIndex & 0xF).ToString());

        Assert.AreEqual("15", compiled.State);
        Assert.AreEqual(warns, compiled.Warnings.Any(text => text.StartsWith($"4 sectors have a footstep sound that {version} does not have", StringComparison.Ordinal)), string.Join(" ", compiled.Warnings));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    public void ATriggerWithAFlipMapThatTheEngineHasNoRoomFor_IsWrittenAsItIsWithAWarning(TRVersion.Game version)
        => AssertWritten(version, new TriggerInstance(OneSector) { TargetType = TriggerTargetType.FlipMap, Target = new TriggerParameterUshort(12), Timer = new TriggerParameterUshort(0) },
            typeWord: 0x04, action: (3 << 10) | 12, warning: $"names the flip map 12, but {version} has room for 0 to 9 only");

    [TestMethod]
    [DataRow(17, "names the flip effect 17, which TR1 cannot run")]
    [DataRow(12, "names the flip effect 12, which does not end in TR1: Lara cannot draw a weapon")]
    [DataRow(13, "names the flip effect 13, which does not end in TR1: the rooms flip in every frame")]
    [DataRow(5, "TR1 starts a flip effect only when the same sector also flips the rooms")]
    public void AFlipEffectThatTr1DoesNotRunAsItIsMeant_IsWrittenAsItIsWithAWarning(int effect, string warning)
        => AssertWritten(TRVersion.Game.TR1, new TriggerInstance(OneSector) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort((ushort)effect), Timer = new TriggerParameterUshort(0) },
            typeWord: 0x04, action: (9 << 10) | effect, warning);

    [TestMethod]
    public void AnAntitriggerInTr1_IsWrittenAsItIsWithAWarning()
        => AssertWritten(TRVersion.Game.TR1, new TriggerInstance(OneSector) { TriggerType = TriggerType.Antitrigger, TargetType = TriggerTargetType.FlipMap, Target = new TriggerParameterUshort(2), Timer = new TriggerParameterUshort(0) },
            typeWord: 0x04 | (9 << 8), action: (3 << 10) | 2, warning: "is of the type Antitrigger, but TR1 does not have it and takes it as Trigger");

    [TestMethod]
    public void AFinishTriggerOfTr1WithTheNumberOfALevel_IsWrittenAsItIsWithAWarning()
        => AssertWritten(TRVersion.Game.TR1, new TriggerInstance(OneSector) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(3), Timer = new TriggerParameterUshort(0) },
            typeWord: 0x04, action: (7 << 10) | 3, warning: "finishes the level with the number 3, but TR1 always goes to the next level, whatever");

    [TestMethod]
    [DataRow(TriggerTargetType.FinishLevel, 7, "finishes the level with the number 3, but TR5 always goes to the next level of the script")]
    [DataRow(TriggerTargetType.Secret, 10, "has the target type Secret, but TR5 does nothing with it")]
    public void ATriggerThatTr5DoesNotReadAsItIsMeant_IsWrittenAsItIsWithAWarning(TriggerTargetType targetType, int function, string warning)
        => AssertWritten(TRVersion.Game.TR5, new TriggerInstance(OneSector) { TargetType = targetType, Target = new TriggerParameterUshort(3), Timer = new TriggerParameterUshort(0) },
            typeWord: 0x04, action: (function << 10) | 3, warning);

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, (short)9, 0)]
    [DataRow(TRVersion.Game.TR4, (short)12, 1)]
    [DataRow(TRVersion.Game.TR5, (short)12, 0)]
    [DataRow(TRVersion.Game.TRNG, (short)12, 0)]
    [DataRow(TRVersion.Game.TR1X, (short)12, 0)]
    public void ARoomWithAFlipMapThatTheEngineHasNoRoomFor_IsNamedOnce(TRVersion.Game version, short flipMap, int expected)
    {
        IReadOnlyList<string> warnings = CompiledLevel.Compile(WithFlipRooms(version, flipMap), static _ => string.Empty).Warnings;

        Assert.AreEqual(expected, warnings.Count(text => text.StartsWith($"Room 'Pit 0' has the flip map {flipMap}, but {version} has room for 0 to 9 only", StringComparison.Ordinal)), string.Join(" ", warnings));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 1)]
    [DataRow(TRVersion.Game.TR2, 1)]
    [DataRow(TRVersion.Game.TR3, 1)]
    [DataRow(TRVersion.Game.TR2X, 0)]
    [DataRow(TRVersion.Game.TR4, 0)]
    public void RoomsWithSeveralFlipMaps_AreAWarningWhereTheyAllFlipTogether(TRVersion.Game version, int expected)
    {
        Assert.AreEqual(expected, Warnings(1, 2));
        Assert.AreEqual(0, Warnings(12, 12), "One flip map, whatever its number, does what it says.");

        int Warnings(params short[] flipMaps)
            => CompiledLevel.Compile(WithFlipRooms(version, flipMaps), static _ => string.Empty).Warnings.Count(static text => text.StartsWith("The rooms have 2 different flip maps", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    public void ARoomOfTrxWithAFlipMapAboveNine_IsNamedOnlyWhereTheLevelUsesSeveral(TRVersion.Game version)
    {
        Assert.AreEqual(0, Warnings(usesSeveral: false), "All rooms flip together, whatever their number.");
        Assert.AreEqual(1, Warnings(usesSeveral: true));

        int Warnings(bool usesSeveral)
        {
            Level level = WithFlipRooms(version, 12);
            level.Settings.TrxUseAlternateGroups = usesSeveral;

            return CompiledLevel.Compile(level, static _ => string.Empty).Warnings.Count(static text => text.Contains("12", StringComparison.Ordinal) && text.StartsWith("Room 'Pit 0'", StringComparison.Ordinal));
        }
    }

    // A level with a flip pair for each flip map.
    private static Level WithFlipRooms(TRVersion.Game version, params short[] flipMaps)
        => CompileLevels.Build(builder =>
        {
            for (int i = 0; i < flipMaps.Length; i++)
                builder.AddFlipRoom(builder.AddRoom($"Pit {i}", 4, 4, new VectorInt3(i * 8, 0, 0)).Room, flipMaps[i]);
        }, version);

    private static RectangleInt2 OneSector => new(1, 1, 1, 1);

    // The trigger is the only one of its level, so its words are easy to find: the type of the trigger, its timer and its bits, and its action, which ends the list.
    private static void AssertWritten(TRVersion.Game version, TriggerInstance trigger, int typeWord, int action, string warning)
    {
        Level level = CompileLevels.Build(builder => builder.AddRoom("Room", 4, 4).Room.AddObject(builder.Level, trigger), version);
        CompiledLevel compiled = CompiledLevel.Compile(level, static compiler => string.Join(' ', ((IEnumerable)CompilerStateText.RequiredField(compiler, "_floorData")).Cast<ushort>().Select(static word => word.ToString("X4"))));

        StringAssert.Contains(compiled.State, $"{0x8000 | typeWord:X4} 3E00 {0x8000 | action:X4}");
        Assert.AreEqual(1, compiled.Warnings.Count(text => text.Contains(warning, StringComparison.Ordinal) && text.Contains("of room", StringComparison.Ordinal)), string.Join(" ", compiled.Warnings));
    }

    private static Vector3 Center(int x)
        => new((x + 0.5f) * Level.SectorSizeUnit, 512.0f, 1.5f * Level.SectorSizeUnit);

    private static (int Flags, IReadOnlyList<string> Warnings) RoomOf(TRVersion.Game version, RoomType type)
    {
        Level level = CompileLevels.Build(builder => builder.AddRoom("Pit", 4, 4).Room.Properties.Type = type, version);
        CompiledLevel compiled = CompiledLevel.Compile(level, static compiler => TheRoom(compiler).Flags.ToString());

        return (int.Parse(compiled.State), compiled.Warnings);
    }

    private static tr_room TheRoom(LevelCompiler compiler)
        => ((IDictionary)CompilerStateText.RequiredField(compiler, "_tempRooms")).Values.Cast<tr_room>().Single();
}
