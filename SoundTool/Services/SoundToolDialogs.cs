#nullable enable

using Microsoft.Win32;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using TombLib.Theming.Wpf;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace SoundTool.Services;

/// <summary>Uses native Windows file dialogs and themed WPF application dialogs.</summary>
public sealed class SoundToolDialogs(
    AppThemeService themes,
    ILocalizationService localization,
    ISoundToolSettingsStore settings,
    Func<AgentToolController> agents,
    AgentBridgeUserRequest agentRequest,
    IMessageService messages) : ISoundToolDialogs
{
    private Window Owner => Application.Current.MainWindow;

    public string? OpenFile(string title, string filter, string? initialPath = null)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter };
        SetPath(dialog, initialPath);
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public string[] OpenSamples(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog { Title = "Choose samples", Filter = "Waveform audio|*.wav", Multiselect = true };
        SetPath(dialog, initialDirectory);
        return dialog.ShowDialog(Owner) == true ? dialog.FileNames : [];
    }

    public string? SaveFile(string title, string filter, string? initialPath = null)
    {
        var dialog = new SaveFileDialog { Title = title, Filter = filter, AddExtension = true };
        SetPath(dialog, initialPath);
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public string? SelectFolder(string title, string? initialPath = null)
    {
        using var dialog = new BrowseFolderDialog
        {
            Title = title,
            InitialFolder = initialPath ?? string.Empty
        };
        return dialog.ShowDialog(Owner.GetWin32Window()) ? dialog.Folder : null;
    }

    public string? Prompt(string title, string label, string value = "")
        => InputBox.Show(Owner, title, label, value);

    public void ShowOptions()
    {
        // WithKeysFor scopes the service it is called on, so the agents get a service of their own.
        // The bridge is read here, not in the constructor: it needs the command host, whose contributors need these dialogs.
        AgentToolController controller = agents();
        var agentOptions = new AgentToolOptionsViewModel(controller.Settings, controller.Tool, controller.Permissions, new LocalizationService(), agentRequest);
        var viewModel = new OptionsViewModel(settings.Current, new ThemePickerViewModel(themes, localization), agents: agentOptions);
        viewModel.Applied += (_, _) => ApplyOptions(viewModel);
        DialogHost.Show(viewModel, Owner);
    }

    // The agents live in the agent settings of the suite, which the page writes as the user's request: a write that failed leaves the agents as the file says, and the user
    // is told why.
    private void ApplyOptions(OptionsViewModel viewModel)
    {
        settings.Update(current => current with { AllowMultipleInstances = viewModel.AllowMultipleInstances });

        if (viewModel.Agents?.Apply() is { } failure)
            messages.ShowError(failure, localization["~TombLib.AgentSwitch.Caption"]);
    }

    public void ShowAbout()
    {
        var artwork = new BitmapImage(new Uri("pack://application:,,,/SoundTool;component/Resources/misc/misc_AboutScreen_800.png"));
        new AboutWindow(artwork) { Owner = Owner }.ShowDialog();
    }

    public void Close() => Owner.Close();

    private static void SetPath(FileDialog dialog, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        if (Directory.Exists(path))
            dialog.InitialDirectory = path;
        else
        {
            dialog.FileName = Path.GetFileName(path);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                dialog.InitialDirectory = directory;
        }
    }
}
