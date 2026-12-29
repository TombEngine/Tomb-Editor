#nullable enable

using DarkUI.WPF.Extensions;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;

namespace TombLib.WPF.Dialogs.Licenses;

/// <summary>Shows the full text of the license of a component, with the notices that come with it.</summary>
public partial class LicenseTextWindow : Window
{
    /// <summary>Initializes a new instance of the <see cref="LicenseTextWindow"/> class.</summary>
    /// <param name="item">The row of the component.</param>
    /// <param name="text">The text.</param>
    public LicenseTextWindow(ShippedComponentItemViewModel item, string text)
    {
        InitializeComponent();

        Title = item.Name;
        summaryText.Text = string.Join(Environment.NewLine, item.Component.Copyright.Prepend(item.License));
        licenseText.Text = text;
    }

    /// <inheritdoc/>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        Size area = WindowWorkArea.GetSize(new WindowInteropHelper(this).Owner);

        Width = Math.Min(Width, area.Width);
        Height = Math.Min(Height, area.Height);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
