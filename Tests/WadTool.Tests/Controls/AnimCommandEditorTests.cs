using TombLib.Wad;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Controls;

/// <summary>The editor of one animation command shows any command, also one whose numbers mean nothing for its type.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimCommandEditorTests
{
    [TestMethod]
    [DataRow(WadAnimCommandType.PlaySound, -100, -200, -300, 0, 0, 0)]
    [DataRow(WadAnimCommandType.PlaySound, 3, 5, 1, 3, 5, 1)]
    [DataRow(WadAnimCommandType.FlipEffect, -100, -200, -300, 0, -200, 0)]
    [DataRow(WadAnimCommandType.FlipEffect, 3, 5, 1000, 3, 5, 0)]
    [DataRow(WadAnimCommandType.FlipEffect, 3, 5, 1, 3, 5, 1)]
    public void ADistanceChangesToAnotherType(WadAnimCommandType type, int first, int second, int third, int expectedFirst, int expectedSecond, int expectedThird)
        => Run(editor =>
        {
            var command = new WadAnimCommand { Type = WadAnimCommandType.SetPosition, Parameter1 = (short)first, Parameter2 = (short)second, Parameter3 = (short)third };

            editor.Command = command;
            editor.comboCommandType.SelectedIndex = (int)type - 1;

            Assert.AreEqual((type, expectedFirst, expectedSecond, expectedThird), (command.Type, command.Parameter1, command.Parameter2, command.Parameter3));
        });

    /// <summary>The numbers of a file stay until the user changes them.</summary>
    [TestMethod]
    [DataRow(WadAnimCommandType.PlaySound)]
    [DataRow(WadAnimCommandType.FlipEffect)]
    public void ShowingACommandDoesNotChangeIt(WadAnimCommandType type)
        => Run(editor =>
        {
            var command = new WadAnimCommand { Type = type, Parameter1 = -100, Parameter2 = -200, Parameter3 = -300 };

            // The boxes hold the numbers of another command.
            editor.Command = new WadAnimCommand { Type = type, Parameter1 = 4, Parameter2 = 5, Parameter3 = 1 };
            editor.Command = command;

            Assert.AreEqual((-100, -200, -300), (command.Parameter1, command.Parameter2, command.Parameter3));
        });

    [TestMethod]
    public void AChangeOfABoxChangesTheCommand()
        => Run(editor =>
        {
            var command = new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 4, Parameter2 = 5, Parameter3 = 1 };
            int changes = 0;

            editor.AnimCommandChanged += (_, _) => changes++;
            editor.Command = command;
            editor.tbPlaySoundFrame.Value = 7;
            editor.nudSoundId.Value = 8;

            Assert.AreEqual((7, 8), (command.Parameter1, command.Parameter2));
            Assert.AreEqual(2, changes);
        });

    private static void Run(Action<AnimCommandEditor> body)
        => AnimationEditorInWindow.Run((animations, _, _) =>
        {
            var editor = new AnimCommandEditor();

            editor.Initialize(animations.Editor);
            body(editor);
        });
}
