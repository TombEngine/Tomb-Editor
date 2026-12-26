using System.Windows.Controls;
using System.Windows.Markup;
using DarkUI.WPF.Behaviors;
using DarkUI.WPF.Tests.Infrastructure;
using Microsoft.Xaml.Behaviors;

namespace DarkUI.WPF.Tests.Behaviors;

/// <summary>
/// The behaviors are in the one XAML namespace of DarkUI.WPF, so that a view reaches them with the prefix that it has for the controls.
/// </summary>
[TestClass]
public class BehaviorsXamlTests
{
    [TestMethod]
    public void TheDarkUiNamespace_ReachesTheBehaviors()
    {
        DarkUiTestHost.Run(() =>
        {
            var box = (TextBox)XamlReader.Parse("""
                <TextBox
                    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:darkUI="http://schemas.darkui.wpf/xaml"
                    xmlns:i="http://schemas.microsoft.com/xaml/behaviors">
                    <i:Interaction.Behaviors>
                        <darkUI:FocusOnLoadBehavior SelectAll="False" />
                        <darkUI:AutoScrollToEndBehavior IsActive="False" />
                    </i:Interaction.Behaviors>
                </TextBox>
                """);

            BehaviorCollection behaviors = Interaction.GetBehaviors(box);

            Assert.AreEqual(2, behaviors.Count);
            Assert.IsFalse(((FocusOnLoadBehavior)behaviors[0]).SelectAll);
            Assert.IsFalse(((AutoScrollToEndBehavior)behaviors[1]).IsActive);
        });
    }
}
