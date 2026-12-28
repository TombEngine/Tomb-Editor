using TombLib.Wad;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Controls;

/// <summary>The editor of one animation command shows any command, also one whose numbers mean nothing for its type.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimCommandEditorTests
{
    [TestMethod]
    [DataRow(WadAnimCommandType.PlaySound, -200, -300, 0, -300)]
    [DataRow(WadAnimCommandType.FlipEffect, -200, -300, -200, 0)]
    [DataRow(WadAnimCommandType.FlipEffect, 5, 1000, 5, 0)]
    [DataRow(WadAnimCommandType.FlipEffect, 5, 1, 5, 1)]
    public void ADistanceChangesToAnotherType(WadAnimCommandType type, int second, int third, int expectedSecond, int expectedThird)
        => Run(editor =>
        {
            var command = new WadAnimCommand { Type = WadAnimCommandType.SetPosition, Parameter2 = (short)second, Parameter3 = (short)third };

            editor.Command = command;
            editor.comboCommandType.SelectedIndex = (int)type - 1;

            Assert.AreEqual(type, command.Type);
            Assert.AreEqual(expectedSecond, command.Parameter2);
            Assert.AreEqual(expectedThird, command.Parameter3);
        });

    /// <summary>The numbers of a file stay until the user changes them.</summary>
    [TestMethod]
    [DataRow(WadAnimCommandType.PlaySound)]
    [DataRow(WadAnimCommandType.FlipEffect)]
    public void ACommandWithNegativeNumbersIsShown(WadAnimCommandType type)
        => Run(editor =>
        {
            var command = new WadAnimCommand { Type = type, Parameter2 = -200, Parameter3 = -300 };

            editor.Command = command;

            Assert.AreEqual(-1, editor.comboFlipeffectConditions.SelectedIndex);
            Assert.AreEqual(-300, command.Parameter3);
        });

    private static void Run(Action<AnimCommandEditor> body)
        => AnimationEditorInWindow.Run((animations, _, _) =>
        {
            var editor = new AnimCommandEditor();

            editor.Initialize(animations.Editor);
            body(editor);
        });
}
