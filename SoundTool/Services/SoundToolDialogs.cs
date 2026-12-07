#nullable enable

using DarkUI.WPF;
using Microsoft.Win32;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using TombLib.Services;
using TombLib.Theming.Wpf;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.About;
using TombLib.WPF.Features.AnimatedTextures;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace SoundTool.Services;

/// <summary>Uses native Windows file dialogs and themed WPF application dialogs.</summary>
public sealed class SoundToolDialogs(AppThemeService themes, ILocalizationService localization) : ISoundToolDialogs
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
        return dialog.ShowDialog(Owner.GetWin32Window()) == DialogChoice.OK ? dialog.Folder : null;
    }

    public string? Prompt(string title, string label, string value = "")
    {
        var viewModel = new InputDialogViewModel(title, label, value);
        return DialogHost.Show(viewModel, Owner) ? viewModel.Value : null;
    }

    public void ShowOptions(Configuration configuration)
    {
        var viewModel = new OptionsViewModel(configuration, new ThemePickerViewModel(themes, localization));
        viewModel.Applied += (_, _) => ApplyOptions(configuration, viewModel);
        DialogHost.Show(viewModel, Owner);
    }

    private static void ApplyOptions(Configuration configuration, OptionsViewModel viewModel)
    {
        configuration.SoundTool_AllowMultipleInstances = viewModel.AllowMultipleInstances;
        configuration.UI_FormColor_Brightness = viewModel.Brightness;
        ThemeManager.DarkBrightness = viewModel.Brightness / 100.0;
        configuration.SaveTry();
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
