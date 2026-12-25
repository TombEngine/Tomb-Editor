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

        return [.. editor.ActiveFrames.Select((frame, index) => (float)Math.Round((frame.Translations[0].X - before[index]) / 100.0f, 3))];
    }
}
