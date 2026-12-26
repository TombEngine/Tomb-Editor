#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.SoundSource;

public sealed record SoundEntry(WadSoundInfo Info, string DisplayName);

public sealed record SoundPlayModeItem(SoundSourcePlayMode Mode, string DisplayName);

public partial class SoundSourceWindowViewModel : DialogViewModel
{
    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private readonly SoundSourceInstance _soundSource;
    private readonly Editor _editor;
    private readonly IMessageService _messageService;
    private readonly ILocalizationService _localizationService;
    private readonly Action _stopSound;

    [ObservableProperty] private string _searchText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    private SoundEntry? _selectedSound;

    [ObservableProperty] private SoundPlayModeItem _selectedPlayMode;

    public ObservableCollection<SoundEntry> Sounds { get; } = new();

    /// <summary>Gets the sounds that the search shows and the selected one of them, for the list. A selected sound that the search hides stays selected, and OK saves it.</summary>
    public FilteredSelection<SoundEntry> ShownSounds { get; }

    public IReadOnlyList<SoundPlayModeItem> PlayModes { get; }

    public SoundSourceWindowViewModel(
        SoundSourceInstance soundSource,
        Editor? editor = null,
        IMessageService? messageService = null,
        ILocalizationService? localizationService = null,
        Action? stopSound = null)
    {
        _soundSource = soundSource;
        _stopSound = stopSound ?? (static () => WadSoundPlayer.StopSample());
        _editor = editor ?? Editor.Instance;
        _messageService = ServiceLocator.ResolveService(messageService);
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        ShownSounds = new FilteredSelection<SoundEntry>(Sounds, sound => sound.DisplayName.Contains(SearchText, StringComparison.InvariantCultureIgnoreCase), () => SelectedSound, sound => SelectedSound = sound);

        PlayModes = new List<SoundPlayModeItem>
        {
            new(SoundSourcePlayMode.Always, _localizationService["PlayModeAlways"]),
            new(SoundSourcePlayMode.OnlyInBaseRoom, _localizationService["PlayModeFlipmapsOff"]),
            new(SoundSourcePlayMode.OnlyInAlternateRoom, _localizationService["PlayModeFlipmapsOn"]),
            new(SoundSourcePlayMode.Automatic, _localizationService["PlayModeAuto"])
        };

        _selectedPlayMode = PlayModes.First(p => p.Mode == soundSource.PlayMode);

        foreach (WadSoundInfo info in _editor.Level.Settings.GlobalSoundMap.OrderBy(s => s.Id))
            Sounds.Add(new SoundEntry(info, $"{info.Id.ToString().PadLeft(4, '0')}: {info.Name}"));

        _originalSoundId = soundSource.SoundId;
        _selectedSound = Sounds.FirstOrDefault(s => s.Info.Id == soundSource.SoundId);
    }

    private readonly int _originalSoundId;

    partial void OnSearchTextChanged(string value) => ShownSounds.Refresh();

    partial void OnSelectedSoundChanged(SoundEntry? value) => ShownSounds.ShowChosen();

    // A sound source can hold a sound that the sound map does not have; Play then says so.
    private bool CanPlay() => SelectedSound is not null || _originalSoundId >= 0;

    [RelayCommand(CanExecute = nameof(CanPlay))]
    private void Play()
    {
        if (SelectedSound is null)
        {
            _messageService.ShowInformation(_localizationService["SoundMissingMessage"], _localizationService["PlayFailedTitle"]);
            return;
        }

        try
        {
            WadSoundPlayer.PlaySoundInfo(_editor.Level, SelectedSound.Info);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Unable to play sample");
            _messageService.ShowInformation(_localizationService.Format("PlayFailedMessage", ex), _localizationService["PlayFailedTitle"]);
        }
    }

    [RelayCommand]
    private void Confirm()
    {
        // A sound that is missing from the current sound map keeps its id unless another sound is picked.
        _soundSource.SoundId = SelectedSound?.Info.Id ?? _originalSoundId;
        _soundSource.PlayMode = SelectedPlayMode.Mode;
        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel()
        => RequestClose(false);

    /// <summary>
    /// Stops the test sound, however the window was closed.
    /// </summary>
    public override void OnClosed()
        => _stopSound();
}
