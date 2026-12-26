#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Controls;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.BumpMaps;

/// <summary>
/// The Bump maps window: assigns bump mapping levels to the squares of the textures of the level, or a custom bump file to a texture, which the level shows at
/// once. The changes of one opening of the window are one undo step, pushed when the window closes, whatever the way, and only when they changed anything.
/// </summary>
internal partial class BumpMapsWindowViewModel : DialogViewModel
{
    private readonly LevelSession _session;
    private readonly ILevelDocument _document;
    private readonly TextureTileMapsUndoStep _undoStep;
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

    /// <summary>Gets what the texture map of the window reads.</summary>
    public TextureMapSource MapSource { get; }

    public ObservableCollection<LevelTexture> Textures { get; } = new();
    public IReadOnlyList<BumpMappingLevel> Levels { get; }

    public bool IsCustomMapped => SelectedTexture is { } t && !string.IsNullOrEmpty(t.BumpPath);

    public bool HasSelectedTexture => SelectedTexture is not null;

    public bool IsAssignEnabled => SelectedTexture is not null && !IsCustomMapped;

    public string CustomPathText => SelectedTexture is { } t && !string.IsNullOrEmpty(t.BumpPath)
        ? _session.Level.Settings.MakeAbsolute(t.BumpPath) ?? string.Empty
        : _localizationService["NoCustomFile"];

    public event EventHandler<LevelTexture?>? RequestResetVisibleTexture;
    public event EventHandler? RequestInvalidate;

    /// <summary>Set by the view: the current selection of the dialog's own texture map
    /// (not the editor-wide selection).</summary>
    public Func<TextureArea>? MapSelectionProvider { get; set; }

    public BumpMapsWindowViewModel(
        LevelSession session,
        ILevelDocument document,
        EditorUndoManager undo,
        TextureMapSource mapSource,
        IDialogService? dialogService = null,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null,
        LevelTexture? texture = null)
    {
        _session = session;
        _document = document;
        _undoStep = new TextureTileMapsUndoStep(undo);
        MapSource = mapSource;
        _dialogService = ServiceLocator.ResolveService(dialogService);
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        Levels = Enum.GetValues<BumpMappingLevel>().ToList();

        foreach (var tex in _session.Level.Settings.Textures)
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

        string bumpPath = IsCustomMapped ? string.Empty : await PickCustomFileAsync(texture);

        // No file before and none picked: nothing changes, so the window makes no undo step for it.
        if (bumpPath.Length == 0 && string.IsNullOrEmpty(texture.BumpPath))
            return;

        _undoStep.BeforeChange(texture);
        texture.BumpPath = bumpPath;

        OnPropertyChanged(nameof(IsCustomMapped));
        OnPropertyChanged(nameof(CustomPathText));
        OnPropertyChanged(nameof(IsAssignEnabled));
        _document.AnnounceBumpmapsChange();
    }

    // The path of the picked file, relative to the level where it can be; empty when the user picks none or the image does not have the size of the texture.
    private async Task<string> PickCustomFileAsync(LevelTexture texture)
    {
        var options = OpenFilePickerOptions.Default with
        {
            Title = _localizationService["BrowseCustomTitle"],
            Filters = FilePickerFilter.Parse(ImageC.FileExtensions.GetFilter()),
            InitialFolderPath = string.IsNullOrWhiteSpace(texture.Path) ? null : _session.Level.Settings.MakeAbsolute(texture.Path) ?? texture.Path
        };

        var picked = await _dialogService.PickOpenFilesAsync(this, options);

        if (picked.FirstPath is not { } fileName)
            return string.Empty;

        if (ImageC.FromFile(fileName).Size != texture.Image.Size)
        {
            _messageService.ShowError(_localizationService["WrongImageSize"]);
            return string.Empty;
        }

        return _session.Level.Settings.MakeRelative(fileName, VariableType.LevelDirectory);
    }

    [RelayCommand]
    private void AssignBumpMap()
    {
        if (SelectedTexture is not { } texture || IsCustomMapped)
            return;

        TextureArea selected = MapSelectionProvider?.Invoke() ?? TextureArea.None;
        if (selected.TextureIsInvisible)
            return;

        _undoStep.BeforeChange(texture);
        TextureTileMaps.SetBumpMappingLevels(texture, TextureTileRange.Of(selected, LevelTexture.BumpMappingGranularity), SelectedLevel);

        RequestInvalidate?.Invoke(this, EventArgs.Empty);
        _document.AnnounceBumpmapsChange();
    }

    [RelayCommand]
    private void Confirm()
    {
        RequestClose(true);
    }

    /// <inheritdoc/>
    public override void OnClosed()
        => _undoStep.Push(Title);
}
