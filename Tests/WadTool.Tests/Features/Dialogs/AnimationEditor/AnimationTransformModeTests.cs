using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.Wad;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>How the change of the key frame at the cursor goes on over the selected key frames in each transform mode.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationTransformModeTests
{
    /// <summary>The cursor is in the middle of four selected key frames; the change of each is a part of the one at the cursor.</summary>
    [TestMethod]
    [DataRow(AnimTransformMode.Simple, 1.0f, 1.0f, 1.0f, 1.0f)]
    [DataRow(AnimTransformMode.Linear, 0.0f, 1.0f, 1.0f, 1.0f)]
    [DataRow(AnimTransformMode.LinearReverse, 1.0f, 1.0f, 0.5f, 0.0f)]
    [DataRow(AnimTransformMode.SmoothReverse, 1.0f, 1.0f, 0.5f, 0.0f)]
    [DataRow(AnimTransformMode.SymmetricLinear, 0.0f, 1.0f, 0.5f, 0.0f)]
    public void TheChangeFades_WhereverTheSelectionStarts(AnimTransformMode mode, float first, float second, float third, float fourth)
    {
        for (int start = 0; start <= 2; start++)
            CollectionAssert.AreEqual(new[] { first, second, third, fourth }, Move(mode, start, start + 3, cursor: start + 1), $"The selection starts at key frame {start}.");
    }

    /// <summary>With the cursor at the first or the last selected key frame there is nothing before or after it, and every value stays a number.</summary>
    [TestMethod]
    [DataRow(AnimTransformMode.Simple, 0, 1.0f, 1.0f, 1.0f)]
    [DataRow(AnimTransformMode.Linear, 0, 1.0f, 1.0f, 1.0f)]
    [DataRow(AnimTransformMode.Smooth, 0, 1.0f, 1.0f, 1.0f)]
    [DataRow(AnimTransformMode.LinearReverse, 0, 1.0f, 0.5f, 0.0f)]
    [DataRow(AnimTransformMode.SymmetricLinear, 0, 1.0f, 0.5f, 0.0f)]
    [DataRow(AnimTransformMode.Symmetric, 0, 1.0f, 0.5f, 0.0f)]
    [DataRow(AnimTransformMode.Linear, 2, 0.0f, 0.5f, 1.0f)]
    [DataRow(AnimTransformMode.LinearReverse, 2, 1.0f, 1.0f, 1.0f)]
    [DataRow(AnimTransformMode.SymmetricLinear, 2, 0.0f, 0.5f, 1.0f)]
    public void TheKeyFrameAtTheCursor_ChangesInFull(AnimTransformMode mode, int cursor, float first, float second, float third)
        => CollectionAssert.AreEqual(new[] { first, second, third }, Move(mode, 0, 2, cursor));

    /// <summary>The cursor can leave the selected key frames. Those after it follow it in full in the modes that do not fade out.</summary>
    [TestMethod]
    [DataRow(AnimTransformMode.Linear)]
    [DataRow(AnimTransformMode.Smooth)]
    public void KeyFramesAfterTheCursor_ChangeInFull(AnimTransformMode mode)
        => CollectionAssert.AreEqual(new[] { 1.0f, 1.0f, 1.0f }, Move(mode, 2, 4, cursor: 1));

    // Moves the bone at the cursor by 100 units and gets the part of it that each selected key frame got.
    private static float[] Move(AnimTransformMode mode, int first, int last, int cursor)
    {
        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        global::WadTool.AnimationEditor editor = scope.EditAnimations(new WadMoveableId(35));
        editor.CurrentAnim = editor.Animations[1];
        editor.CurrentFrameIndex = cursor;
        editor.Selection = new VectorInt2(first, last);
        editor.TransformMode = mode;

        float[] before = [.. editor.ActiveFrames.Select(static frame => frame.Translations[0].X)];
        Vector3 position = editor.CurrentKeyFrame.Translations[0];

        editor.UpdateTransform(0, editor.CurrentKeyFrame.Rotations[0], position + new Vector3(100.0f, 0.0f, 0.0f));

        Assert.IsFalse(editor.ActiveFrames.Any(static frame => float.IsNaN(frame.Quaternions[0].X)), "The pose of a key frame is lost.");

        return [.. editor.ActiveFrames.Select((frame, index) => (float)Math.Round((frame.Translations[0].X - before[index]) / 100.0f, 3))];
    }
}
