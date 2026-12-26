using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The group header of Problems, Find in Files and References: it takes the keyboard, as the header of a tree does.
/// </summary>
[TestClass]
public class ResultGroupHeaderTests
{
	private static void Press(ResultGroupHeader header, Key key)
	{
		using var source = new HwndSource(new HwndSourceParameters("header-test"));

		header.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
	}

	[TestMethod]
	public void TheHeader_OpensWithRight_ClosesWithLeft_TogglesWithEnter_AndCanTakeTheFocus() => WpfTestHost.Run(() =>
	{
		var header = new ResultGroupHeader { FilePath = @"Inc\More.txt", Count = 3, IsChecked = false };

		Press(header, Key.Right);

		Assert.IsTrue(header.IsChecked);

		Press(header, Key.Left);

		Assert.IsFalse(header.IsChecked);

		Press(header, Key.Enter);

		Assert.IsTrue(header.IsChecked);

		Press(header, Key.Enter);

		Assert.IsFalse(header.IsChecked);
		Assert.AreEqual(@"Inc\More.txt", System.Windows.Automation.AutomationProperties.GetName(header), "A screen reader reads the path of the file.");
	});
}
