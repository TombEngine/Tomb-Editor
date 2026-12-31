using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using TombLib.WPF;

namespace TombEditor.Tests.Infrastructure;

/// <summary>Checks that a double click runs a command on a row of a list and not on its scroll bar.</summary>
internal static class DoubleClickCheck
{
    /// <summary>Double clicks the scroll bar and then a row of a shown list, which has to be too low for its rows.</summary>
    /// <param name="list">The list.</param>
    /// <param name="command">The command that a double click on a row has to run.</param>
    public static void RowsOnly(ItemsControl list, ICommand command)
    {
        Assert.AreSame(command, RowDoubleClick.GetCommand(list));

        int runs = 0;

        RowDoubleClick.SetCommand(list, new RelayCommand(() => runs++));

        ScrollBar bar = ShownView.Find<ScrollBar>(list).First(static bar => bar.Orientation == Orientation.Vertical);

        ShownView.Click(ShownView.Find<RepeatButton>(bar).First(), clicks: 2);
        Assert.AreEqual(0, runs, "The scroll bar is no row.");

        ShownView.Click(ShownView.Find<ListBoxItem>(list).First(), clicks: 2);
        Assert.AreEqual(1, runs);
    }
}
