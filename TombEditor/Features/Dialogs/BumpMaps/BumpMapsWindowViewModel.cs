#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.BumpMaps;

public partial class BumpMapsWindowViewModel : DialogViewModel
{
    private readonly Editor _editor;
    private readonly IDialogService _dialogService;
    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomMapped))]
    [NotifyPropertyChangedFor(nameof(CustomPathText))]
    [NotifyPropertyChangedFor(nameof(IsAssignEnabled))]
    [NotifyPropertyChangedFor(nameof(HasSelectedTexture))]
    private LevelTexture? _selectedTexture;

    [ObservableProperty] private BumpMappingLevel _selectedLevel = BumpMappingLevel.None;

    public ObservableCollection<LevelTexture> Textures { get; } = new();
    public IReadOnlyList<BumpMappingLevel> Levels { get; }

    public bool IsCustomMapped => SelectedTexture is { } t && !string.IsNullOrEmpty(t.BumpPath);

    public bool HasSelectedTexture => SelectedTexture is not null;

    public bool IsAssignEnabled => SelectedTexture is not null && !IsCustomMapped;

    public string CustomPathText => SelectedTexture is { } t && !string.IsNullOrEmpty(t.BumpPath)
        ? _editor.Level.Settings.MakeAbsolute(t.BumpPath) ?? string.Empty
        : _localizationService["NoCustomFile"];

    public event EventHandler<LevelTexture?>? RequestResetVisibleTexture;
    public event EventHandler? RequestInvalidate;

    /// <summary>Set by the view: the current selection of the dialog's own texture map
    /// (not the editor-wide selection).</summary>
    public Func<TextureArea>? MapSelectionProvider { get; set; }

    public BumpMapsWindowViewModel(
        LevelTexture? texture,
        Editor? editor = null,
        IDialogService? dialogService = null,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null)
    {
        _editor = editor ?? Editor.Instance;
        _dialogService = ServiceLocator.ResolveService(dialogService);
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        Levels = Enum.GetValues<BumpMappingLevel>().ToList();

        foreach (var tex in _editor.Level.Settings.Textures)
            Textures.Add(tex);

        _selectedTexture = texture ?? Textures.FirstOrDefault();
    }

    partial void OnSelectedTextureChanged(LevelTexture? value)
    {
        RequestResetVisibleTexture?.Invoke(this, value);
    }

    [RelayCommand]
    private async Task ToggleCustomFileAsync()
    {
        if (SelectedTexture is not { } texture)
            return;

        if (IsCustomMapped)
        {
            texture.BumpPath = null;
        }
        else
        {
            var options = OpenFilePickerOptions.Default with
            {
                Title = _localizationService["BrowseCustomTitle"],
                Filters = FilePickerFilter.Parse(ImageC.FileExtensions.GetFilter()),
                InitialFolderPath = string.IsNullOrWhiteSpace(texture.Path) ? null : _editor.Level.Settings.MakeAbsolute(texture.Path) ?? texture.Path
            };

            var picked = await _dialogService.PickOpenFilesAsync(this, options);

            if (picked.FirstPath is not { } fileName)
            {
                texture.BumpPath = null;
            }
            else
            {
                var tempImage = ImageC.FromFile(fileName);

                if (tempImage.Size != texture.Image.Size)
                {
                    _messageService.ShowError(_localizationService["WrongImageSize"]);
                    texture.BumpPath = null;
                }
                else
                {
                    texture.BumpPath = _editor.Level?.Settings?.MakeRelative(fileName, VariableType.LevelDirectory);
                }
            }
        }

        OnPropertyChanged(nameof(IsCustomMapped));
        OnPropertyChanged(nameof(CustomPathText));
        OnPropertyChanged(nameof(IsAssignEnabled));
    }

    [RelayCommand]
    private void AssignBumpMap()
    {
        if (SelectedTexture is not { } texture || IsCustomMapped)
            return;

        TextureArea selected = MapSelectionProvider?.Invoke() ?? TextureArea.None;
        if (selected.TextureIsInvisible)
            return;

        var tiles = TextureTileRange.Of(selected, LevelTexture.BumpMappingGranularity);

        for (int y = tiles.YMin; y < tiles.YMax; y++)
            for (int x = tiles.XMin; x < tiles.XMax; x++)
                texture.SetBumpMappingLevel(x, y, SelectedLevel);

        RequestInvalidate?.Invoke(this, EventArgs.Empty);
        _editor.BumpmapsChange();
    }

    [RelayCommand]
    private void Confirm()
    {
        RequestClose(true);
    }
}
