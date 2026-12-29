#nullable enable

using DarkUI.WPF.Extensions;
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using TombLib.Updates;
using TombLib.Utils;
using TombLib.WPF.Dialogs.Licenses;

namespace TombLib.WPF.Features.About;

/// <summary>Shows application version information, credits, the licenses of the components, and header artwork.</summary>
public partial class AboutWindow : Window
{
    /// <summary>Initializes a new instance of the <see cref="AboutWindow"/> class.</summary>
    /// <param name="aboutScreen">The artwork at the top.</param>
    /// <param name="app">The program that shows the window; the table lists what it uses.</param>
    public AboutWindow(ImageSource aboutScreen, SuiteApp app)
    {
        InitializeComponent();

        Title = "About " + (Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? "Tomb Editor");

        headerImage.Source = aboutScreen;

        string bitness = Environment.Is64BitProcess ? "64-bit" : "32-bit";
        versionText.Text = "Version " + System.Diagnostics.FileVersionInfo.GetVersionInfo(Assembly.GetEntryAssembly()?.Location ?? string.Empty).ProductVersion +
            " (.NET " + Logging.FrameworkVersion + ", " + bitness + ")";

        licensesHeading.Text = string.Format(AppLocalization.Instance["TombLib.Licenses.Heading"], app.DisplayName);
        components.DataContext = new ShippedComponentsViewModel(app, ShippedComponentList.ProgramFolder, ShowLicense);
    }

    /// <inheritdoc/>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        MaxHeight = WindowWorkArea.GetSize(new WindowInteropHelper(this).Owner).Height;
    }

    private void ShowLicense(ShippedComponentItemViewModel item, string text)
        => new LicenseTextWindow(item, text) { Owner = this }.ShowDialog();

    private void Ok_Click(object sender, RoutedEventArgs e) => Close();
}
