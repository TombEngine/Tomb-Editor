using System.Numerics;
using System.Reflection;
using TestSupport;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.NG;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The settings of the animated texture sets in the file of a TRNG level, which the triggers count as animation ranges.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class TrngAnimationRangesTests
{
    private const ushort RangesTag = 0x8002;
    private const ushort NumbersTag = 0x8018;
    private const int Capacity = 40;

    // Two sets that change frames, one before and one behind a set that scrolls, and a last one that no face shows.
    [TestMethod]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void EachSetHasOneEntry_AndThoseThatScrollComeFirst(TRVersion.Game version)
    {
        (ushort[] words, IReadOnlyList<string> warnings) = Compile(version, static level =>
        {
            AnimatedTextureSet water = AddSet(level, "Water", AnimatedTextureAnimationType.PFrames, 0);
            _ = AddSet(level, "Fall", AnimatedTextureAnimationType.UVRotate, 1);
            _ = AddSet(level, "Lamp", AnimatedTextureAnimationType.PFrames, 2);
            _ = AddSet(level, "Unused", AnimatedTextureAnimationType.Frames, 3);

            // The first set needs a second sequence for its additive faces.
            Show(level, 1, water.Frames[0], BlendMode.Normal);
            Show(level, 2, water.Frames[0], BlendMode.Additive);
            Show(level, 3, level.Settings.AnimatedTextureSets[1].Frames[0], BlendMode.Normal);
            Show(level, 4, level.Settings.AnimatedTextureSets[2].Frames[0], BlendMode.Normal);
        });

        Assert.AreEqual(0x0101, words[0], "One set scrolls; the low byte says that there are settings.");
        Assert.AreEqual(4, words[1]);
        CollectionAssert.AreEqual(new ushort[] { 0x8A03, 0x4000, 0x4000, 0x0064, 0 }, words[2..7], "10 frames per second are 100 milliseconds.");
        CollectionAssert.AreEqual(new ushort[] { 1, 0, 2, 3, 0 }, words[(2 + Capacity)..(7 + Capacity)]);
        CollectionAssert.AreEqual(new ushort[] { 1, 0, 2, 3, 0 }, words[(2 + (2 * Capacity))..(7 + (2 * Capacity))]);
        Assert.IsFalse(warnings.Any(static text => text.Contains("animated texture sets", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ManySequencesOfOneSet_NeedOneEntryAndNoWarning()
    {
        (ushort[] words, IReadOnlyList<string> warnings) = Compile(TRVersion.Game.TRNG, static level =>
        {
            AnimatedTextureSet water = AddSet(level, "Water", AnimatedTextureAnimationType.Frames, 0);
            float part = 64.0f / 45;

            // 45 faces that show a part of the frame each, as the group texturing tools make them.
            for (int i = 0; i < 45; i++)
                Show(level, i, PartOf(water.Frames[0], i * part, part));
        });

        Assert.AreEqual(1, words[1]);
        Assert.IsFalse(warnings.Any(static text => text.Contains("animated texture", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void MoreSetsThanTheEngineHasSettingsFor_AreAWarning_AndTheUnusedOnesGoFirst()
    {
        (ushort[] words, IReadOnlyList<string> warnings) = Compile(TRVersion.Game.TRNG, static level =>
        {
            for (int i = 0; i < 42; i++)
                _ = AddSet(level, "Set " + i, AnimatedTextureAnimationType.PFrames, i % 4, i / 4);

            Show(level, 1, level.Settings.AnimatedTextureSets[41].Frames[0], BlendMode.Normal);
        });

        Assert.AreEqual(Capacity, words[1]);
        Assert.AreEqual(38, words[1 + Capacity + Capacity - 1], "The last sets that no face shows have no entry.");
        Assert.AreEqual(41, words[1 + Capacity + Capacity]);
        StringAssert.Contains(warnings.Single(static text => text.Contains("animated texture sets", StringComparison.Ordinal)), "Level has 42 animated texture sets");
    }

    [TestMethod]
    [DataRow(BlendMode.Additive, false)]
    [DataRow(BlendMode.Normal, true)]
    public void AScrollingSetThatIsOnlyShownAdditiveOrMirrored_AlsoHasAPlainSequence_AsTheLastOne(BlendMode blendMode, bool mirrored)
    {
        IReadOnlyList<ushort[]> sequences = SequencesOf(TRVersion.Game.TRNG, level => ShowFall(level, 1, blendMode, mirrored), out IReadOnlyList<(int BlendMode, bool Mirrored)> textures);

        Assert.AreEqual(2, sequences.Count);
        Assert.IsTrue(sequences[0].All(index => textures[index] == ((int)blendMode, mirrored)), "The one of the face.");
        Assert.AreEqual(2, sequences[0].Length);
        Assert.AreEqual(1, sequences[1].Length, "One plain texture is enough for the engine to find the others.");
        Assert.AreEqual((0, false), textures[sequences[1][0]]);
    }

    [TestMethod]
    public void AScrollingSetWithAPlainFace_GetsNoOtherSequence()
    {
        IReadOnlyList<ushort[]> sequences = SequencesOf(TRVersion.Game.TRNG, static level =>
        {
            ShowFall(level, 1, BlendMode.Normal, false);
            Show(level, 2, level.Settings.AnimatedTextureSets[0].Frames[0], BlendMode.Additive);
        }, out _);

        Assert.AreEqual(2, sequences.Count);
        Assert.IsTrue(sequences.All(static sequence => sequence.Length == 2));
    }

    [TestMethod]
    public void Tr4_KeepsTheOneSequenceOfTheFace()
        => Assert.AreEqual(1, SequencesOf(TRVersion.Game.TR4, static level => ShowFall(level, 1, BlendMode.Additive, false), out _).Count);

    [TestMethod]
    public void MoreTexturesThanTheEngineScrollsTogether_StandStillWithAWarning()
    {
        IReadOnlyList<string> warnings = [];

        IReadOnlyList<ushort[]> sequences = SequencesOf(TRVersion.Game.TRNG, static level =>
        {
            AnimatedTextureSet fall = AddSet(level, "Fall", AnimatedTextureAnimationType.UVRotate, 0);

            for (int i = 1; i < 3; i++)
                fall.Frames.AddRange(AddSet(level, "Other", AnimatedTextureAnimationType.UVRotate, i).Frames);

            level.Settings.AnimatedTextureSets.RemoveRange(1, 2);

            Show(level, 1, fall.Frames[0], BlendMode.Normal);
            Show(level, 2, fall.Frames[0], BlendMode.Additive);
            Show(level, 3, Mirrored(fall.Frames[0]), BlendMode.Normal);
        }, out _, result => warnings = result);

        Assert.AreEqual(16, sequences.Sum(static sequence => sequence.Length), "Three times six frames without the last two.");
        StringAssert.Contains(warnings.Single(static text => text.Contains("to scroll", StringComparison.Ordinal)), "'Fall' has 18 textures to scroll");
    }

    // The engine has room for the set numbers of 2048 textures, and it finds the set of a sequence that changes frames by its first one.
    [TestMethod]
    public void MoreTexturesThanTheTableHolds_HaveOneNumberForEachSequence_AndAllStillMove()
    {
        const int Parts = 130;

        ushort[] numbers = [];
        IReadOnlyList<string> warnings = [];

        IReadOnlyList<ushort[]> sequences = SequencesOf(TRVersion.Game.TRNG, static level => ShowParts(level, Parts, 16), out _, result => warnings = result, file => numbers = NgHeaderChunks.Find(file, NumbersTag));

        Assert.AreEqual(Parts, sequences.Count);
        Assert.IsTrue(sequences.All(static sequence => sequence.Length == 16));
        Assert.AreEqual(Parts, numbers[0], "Not 130 times 16 = 2080.");
        CollectionAssert.AreEqual(sequences.SelectMany(static sequence => new ushort[] { 0, sequence[0] }).ToArray(), numbers[1..]);
        Assert.IsFalse(warnings.Any(static text => text.Contains("sequences", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void MoreSequencesThanTheEngineHasRoomFor_StandStillWithAWarning()
    {
        ushort[] numbers = [];
        IReadOnlyList<string> warnings = [];

        IReadOnlyList<ushort[]> sequences = SequencesOf(TRVersion.Game.TRNG, static level => ShowParts(level, 1056, 2), out _, result => warnings = result, file => numbers = NgHeaderChunks.Find(file, NumbersTag));

        Assert.AreEqual(1024, sequences.Count);
        Assert.AreEqual(2048, numbers[0]);
        StringAssert.Contains(warnings.Single(static text => text.Contains("sequences", StringComparison.Ordinal)), "Level has 1056 sequences of animated textures that change frames, but TRNG has room for 1024. The last 32 stand still.");
    }

    [TestMethod]
    [DataRow(TriggerType.Trigger, (ushort)56, TriggerField.Timer)]
    [DataRow(TriggerType.Trigger, (ushort)57, TriggerField.Timer)]
    [DataRow(TriggerType.Trigger, (ushort)60, TriggerField.Timer)]
    [DataRow(TriggerType.Trigger, (ushort)94, TriggerField.Extra)]
    [DataRow(TriggerType.ConditionNg, (ushort)32, TriggerField.Target)]
    public void TheNumberOfARange_HasTheNameOfItsSet(TriggerType type, ushort number, TriggerField field)
    {
        NgCatalogLoader.EnsureLoaded();

        Level level = Level.CreateSimpleLevel(TRVersion.Game.TRNG);
        _ = AddSet(level, "Water", AnimatedTextureAnimationType.Frames, 0);
        _ = AddSet(level, "Fall", AnimatedTextureAnimationType.HalfRotate, 1);

        bool isCondition = type == TriggerType.ConditionNg;
        TriggerTargetType target = isCondition ? TriggerTargetType.ParameterNg : TriggerTargetType.FlipEffect;
        var value = new TriggerParameterUshort(number);

        NgParameterRange range = field switch
        {
            TriggerField.Target => NgParameterInfo.GetTargetRange(level.Settings, type, target, value, null),
            TriggerField.Timer => NgParameterInfo.GetTimerRange(level.Settings, type, target, value, null),
            _ => NgParameterInfo.GetExtraRange(level.Settings, type, target, value, null, null, out _)
        };

        TriggerParameterUshort[]? choices = range.BuildList(level)?.OfType<TriggerParameterUshort>().OrderBy(static choice => choice.Key).ToArray();

        Assert.IsNotNull(choices);
        Assert.AreEqual(Capacity, choices.Length, "A number without a set stays in the list.");
        Assert.AreEqual("1th Animation Range: Fall", choices[0].Name);
        Assert.AreEqual("2th Animation Range: Water", choices[1].Name);
        Assert.AreEqual("3th Animation Range", choices[2].Name);
    }

    /// <summary>The field of a trigger that takes the number.</summary>
    public enum TriggerField
    {
        /// <summary>The target.</summary>
        Target,

        /// <summary>The timer.</summary>
        Timer,

        /// <summary>The extra value.</summary>
        Extra
    }

    private static (ushort[] Words, IReadOnlyList<string> Warnings) Compile(TRVersion.Game version, Action<Level> change)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Hall", 10, 10), version);

        // Only the faces of a test show a set.
        level.Settings.AnimatedTextureSets.Clear();
        change(level);

        CompiledLevel compiled = CompiledLevel.Compile(level, static _ => string.Empty);

        return (NgHeaderChunks.Find(compiled.File, RangesTag), compiled.Warnings);
    }

    // Gives the texture infos of each animated sequence of the file, and the blend mode and the orientation of every texture info.
    private static IReadOnlyList<ushort[]> SequencesOf(TRVersion.Game version, Action<Level> change, out IReadOnlyList<(int BlendMode, bool Mirrored)> textures, Action<IReadOnlyList<string>>? readWarnings = null,
        Action<byte[]>? readFile = null)
    {
        Level level = CompileLevels.Build(static builder => builder.AddRoom("Hall", 32, 32), version);

        level.Settings.AnimatedTextureSets.Clear();
        change(level);

        List<ushort[]> sequences = [];
        List<(int, bool)> infos = [];

        CompiledLevel compiled = CompiledLevel.Compile(level, compiler =>
        {
            object manager = typeof(LevelCompilerClassicTR).GetField("_textureInfoManager", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(compiler)
                ?? throw new InvalidOperationException("The texture manager of the compiler was not found; the test has to follow the change.");

            using var stream = new MemoryStream();
            using var writer = new BinaryWriterEx(stream);
            var texInfos = (TexInfoManager)manager;

            texInfos.WriteAnimatedTextures(writer);
            sequences = ReadSequences(stream.ToArray());

            stream.SetLength(0);
            texInfos.WriteTextureInfos(writer, level);
            infos = ReadTextureInfos(stream.ToArray());

            return string.Empty;
        });

        textures = infos;
        readWarnings?.Invoke(compiled.Warnings);
        readFile?.Invoke(compiled.File);

        return sequences;
    }

    private static List<ushort[]> ReadSequences(byte[] file)
    {
        const int SizeBytes = 4;
        ushort[] words = [.. Enumerable.Range(0, (file.Length - SizeBytes) / 2).Select(index => BitConverter.ToUInt16(file, SizeBytes + (index * 2)))];
        var sequences = new List<ushort[]>();

        for (int i = 1; i < words.Length; i += words[i] + 2)
            sequences.Add(words[(i + 1)..(i + words[i] + 2)]);

        Assert.AreEqual(words[0], sequences.Count);

        return sequences;
    }

    private static List<(int BlendMode, bool Mirrored)> ReadTextureInfos(byte[] file)
    {
        const int SizeBytes = 4;
        const int InfoBytes = 38;

        return [.. Enumerable.Range(0, BitConverter.ToInt32(file, 0))
            .Select(index => SizeBytes + (index * InfoBytes))
            .Select(offset => ((int)BitConverter.ToUInt16(file, offset), (BitConverter.ToUInt16(file, offset + 4) & 1) != 0))];
    }

    private static void ShowFall(Level level, int sector, BlendMode blendMode, bool mirrored)
    {
        AnimatedTextureSet fall = AddSet(level, "Fall", AnimatedTextureAnimationType.UVRotate, 1);

        Show(level, sector, mirrored ? Mirrored(fall.Frames[0]) : fall.Frames[0], blendMode);
    }

    // Spreads a set of two frames of 128 by 128 pixels over the floor and the ceiling, in rows of 33 parts. The first frame counts as often as needed.
    private static void ShowParts(Level level, int count, int frames)
    {
        const float Size = 128.0f;
        const int Columns = 33;
        const float Part = Size / Columns;

        LevelTexture texture = level.Settings.Textures[0];
        var set = new AnimatedTextureSet { Name = "Water", AnimationType = AnimatedTextureAnimationType.Frames, Fps = 10.0f };
        var wholes = new Rectangle2[] { new(0.0f, Size, Size, 2 * Size), new(Size, Size, 2 * Size, 2 * Size) };

        foreach (Rectangle2 whole in wholes)
        {
            set.Frames.Add(new AnimatedTextureFrame { Texture = texture, TexCoord0 = whole.TopLeft, TexCoord1 = whole.TopRight, TexCoord2 = whole.BottomRight, TexCoord3 = whole.BottomLeft });
        }

        set.Frames[0].Repeat = frames - 1;
        level.Settings.AnimatedTextureSets.Add(set);

        Room room = level.ExistingRooms.First();

        for (int i = 0; i < count; i++)
        {
            Vector2 start = wholes[0].TopLeft + (new Vector2(i % Columns, i / Columns) * Part);
            int sector = i % 900;

            var area = new TextureArea
            {
                Texture = texture,
                TexCoord0 = start,
                TexCoord1 = start + new Vector2(Part, 0.0f),
                TexCoord2 = start + new Vector2(Part, Part),
                TexCoord3 = start + new Vector2(0.0f, Part),
                ParentArea = wholes[0]
            };

            room.Sectors[1 + (sector % 30), 1 + (sector / 30)].SetFaceTexture(i < 900 ? SectorFace.Floor : SectorFace.Ceiling, area);
        }
    }

    private static AnimatedTextureFrame Mirrored(AnimatedTextureFrame frame)
        => new() { Texture = frame.Texture, TexCoord0 = frame.TexCoord1, TexCoord1 = frame.TexCoord0, TexCoord2 = frame.TexCoord3, TexCoord3 = frame.TexCoord2 };

    // A set of two frames that lie side by side in a strip of the texture of their own.
    private static AnimatedTextureSet AddSet(Level level, string name, AnimatedTextureAnimationType type, int column, int row = 8)
    {
        LevelTexture? texture = level.Settings.Textures.FirstOrDefault();
        var set = new AnimatedTextureSet { Name = name, AnimationType = type, Fps = 10.0f, UvRotate = 3 };

        for (int i = 0; i < 2; i++)
        {
            float left = (column * 64) + (i * 32);
            float top = row * 16;

            set.Frames.Add(new AnimatedTextureFrame
            {
                Texture = texture,
                TexCoord0 = new Vector2(left, top),
                TexCoord1 = new Vector2(left + 32, top),
                TexCoord2 = new Vector2(left + 32, top + 16),
                TexCoord3 = new Vector2(left, top + 16)
            });
        }

        level.Settings.AnimatedTextureSets.Add(set);

        return set;
    }

    private static void Show(Level level, int sector, AnimatedTextureFrame frame, BlendMode blendMode)
        => Show(level, sector, new TextureArea
        {
            Texture = frame.Texture,
            TexCoord0 = frame.TexCoord0,
            TexCoord1 = frame.TexCoord1,
            TexCoord2 = frame.TexCoord2,
            TexCoord3 = frame.TexCoord3,
            BlendMode = blendMode
        });

    private static void Show(Level level, int sector, TextureArea area)
        => level.ExistingRooms.First().Sectors[1 + (sector % 8), 1 + (sector / 8)].SetFaceTexture(SectorFace.Floor, area);

    private static TextureArea PartOf(AnimatedTextureFrame frame, float offset, float width)
    {
        var whole = new Rectangle2(frame.TexCoord0, frame.TexCoord2);
        float left = whole.X0 + (offset / 2);
        float right = left + (width / 2);

        return new TextureArea
        {
            Texture = frame.Texture,
            TexCoord0 = new Vector2(left, whole.Y0),
            TexCoord1 = new Vector2(right, whole.Y0),
            TexCoord2 = new Vector2(right, whole.Y1),
            TexCoord3 = new Vector2(left, whole.Y1),
            ParentArea = whole
        };
    }
}
