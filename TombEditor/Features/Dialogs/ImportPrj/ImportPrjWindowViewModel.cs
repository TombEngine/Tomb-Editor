#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using System.IO;
using System.Threading.Tasks;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.ImportPrj;

public partial class ImportPrjWindowViewModel : DialogViewModel
{
    private readonly IDialogService _dialogService;
    private readonly ILocalizationService _localizationService;

    [ObservableProperty] private string _soundsPath = string.Empty;
    [ObservableProperty] private bool _respectMousepatchOnFlybyHandling;
    [ObservableProperty] private bool _useHalfPixelCorrection;

    public string PrjPath { get; }
    public string PrjFileName { get; }

    public ImportPrjWindowViewModel(
        string prjPath,
        bool respectMousepatch,
        bool useHalfPixelCorrection,
        IDialogService? dialogService = null,
        ILocalizationService? localizationService = null)
    {
        _dialogService = ServiceLocator.ResolveService(dialogService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        PrjPath = prjPath;
        PrjFileName = Path.GetFileNameWithoutExtension(prjPath);
        Title = _localizationService.Format("TitleFormat", PrjFileName);
        _respectMousepatchOnFlybyHandling = respectMousepatch;
        _useHalfPixelCorrection = useHalfPixelCorrection;
    }

    [RelayCommand]
    private async Task BrowseSoundsCatalogAsync()
    {
        var options = OpenFilePickerOptions.Default with
        {
            Title = _localizationService["BrowseSoundsTitle"],
            Filters = FilePickerFilter.Parse(_localizationService["SoundCatalogsFilter"])
        };

        var picked = await _dialogService.PickOpenFilesAsync(this, options);

        if (picked.FirstPath is { } fileName)
            SoundsPath = fileName;
    }

    [RelayCommand]
    private void Confirm() => RequestClose(true);

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
