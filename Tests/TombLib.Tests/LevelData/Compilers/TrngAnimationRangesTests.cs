using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Triggers;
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
        TriggerSlots slots = TriggerSlots.For(level.Settings, type, isCondition ? TriggerTargetType.ParameterNg : TriggerTargetType.FlipEffect,
            isCondition ? null : new TriggerParameterUshort(number), isCondition ? new TriggerParameterUshort(number) : null, null);

        TriggerSlot slot = field switch
        {
            TriggerField.Target => slots.Target,
            TriggerField.Timer => slots.Timer,
            _ => slots.Extra
        };

        IReadOnlyList<TriggerChoice>? choices = slot.Choices(level);

        Assert.IsNotNull(choices);
        Assert.AreEqual(Capacity, choices.Count, "A number without a set stays in the list.");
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
