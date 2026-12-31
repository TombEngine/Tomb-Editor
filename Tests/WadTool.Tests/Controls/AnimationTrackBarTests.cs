using System.Windows.Controls;
using TestSupport;
using TombLib.WPF.CustomControls;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Controls;

/// <summary>The timeline of the animation editor takes the keyboard focus with a click, so the keys of the frames work after a field was edited.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationTrackBarTests
{
    [TestMethod]
    public void AClickTakesTheKeyboardFocusFromAField()
    {
        StaUiThread.Run(() =>
        {
            var field = new TextBox();
            var timeline = new AnimationTrackBar { Height = 40.0, Minimum = 0, Maximum = 10 };
            using var window = new InputWindow(new StackPanel { Children = { field, timeline } });

            InputWindow.Focus(field);
            InputWindow.Click(timeline);

            Assert.IsTrue(timeline.IsKeyboardFocused);
        });
    }
}
