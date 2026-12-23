#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF.Controls;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Wad;

namespace TombLib.WPF.Features.AnimatedTextures
{
    /// <summary>
    /// The model of the animated textures window: set management, the frame grid, the settings of a set, the animated preview and the
    /// generation of procedural animations (the partial files of this class).
    /// Edits the host's live <see cref="AnimatedTextureSet"/> list; Cancel restores a backup clone.
    /// </summary>
    public partial class AnimatedTexturesWindowViewModel : DialogViewModel
    {
        private readonly IAnimatedTexturesContext _context;
        private readonly TextureMapBase _textureMap;
        private readonly IAnimatedTextureMap? _animatedMap;
        private readonly IMessageService _messageService;
        private readonly ILocalizationService _localizationService;
        private readonly TRVersion.Game _version;
        private readonly List<AnimatedTextureSet> _sets;
        private readonly List<AnimatedTextureSet> _backupSets = new();

        private bool _lockUi;

        public TextureMapBase TextureMap => _textureMap;

        public ObservableCollection<AnimatedTextureSet> Sets { get; } = new();
        public ObservableCollection<AnimatedTextureFrameViewModel> Frames { get; } = new();
        public List<Texture> AvailableTextures => _context.AvailableTextures;
        public IReadOnlyList<AnimatedTextureAnimationType> AnimationTypes { get; }

        [ObservableProperty] private AnimatedTextureSet? _selectedSet;
        [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedFrame))]
    [NotifyCanExecuteChangedFor(nameof(UpdateFrameCommand), nameof(ShowSelectedFrameCommand))]
    private AnimatedTextureFrameViewModel? _selectedFrame;

        /// <summary>Gets or sets every selected row of the frame grid (see <see cref="DataGridSelection"/>).</summary>
        [ObservableProperty] private IList? _selectedFrames;

        /// <summary>Raised when the view should show a text prompt (see <see cref="TextInputRequest"/>).</summary>
        public event EventHandler<TextInputRequest>? InputRequested;

        public AnimatedTexturesWindowViewModel(IAnimatedTexturesContext context, TextureMapBase textureMap)
        {
            _context = context;
            _textureMap = textureMap;
            _animatedMap = textureMap as IAnimatedTextureMap;
            _messageService = ServiceLocator.ResolveService<IMessageService>();
            _localizationService = ServiceLocator.ResolveService<ILocalizationService>().WithKeysFor(this);
            _version = context.Version;
            _sets = context.AnimatedTextureSets;

            ProceduralPresets = BuildProceduralPresets();
            AnimationTypes = EngineSpec.OfOrUnknown(_version).Textures.AnimatedTextureKinds;
            InitNgOptions();
            InitPreview();

            foreach (var set in _sets)
                _backupSets.Add(set.Clone());

            context.OnAnimatedTexturesChanged = OnAnimatedTexturesChanged;
            context.OnContextInvalidated = () => RequestClose(true); // Close keeping the edits, like the OK button.

            Frames.CollectionChanged += OnFramesCollectionChanged;

            SelectedPreset = ProceduralPresets.FirstOrDefault();

            RebuildSets();
            SelectedSet = Sets.FirstOrDefault();

            // Initialize the texture map.
            if (_context.SelectedTexture.TextureIsInvisible)
                _textureMap.ResetVisibleTexture(_context.AvailableTextures.FirstOrDefault());
            else
                _textureMap.ShowTexture(_context.SelectedTexture);

            _currentTexture = _textureMap.VisibleTexture ?? _context.SelectedTexture.Texture ?? _context.AvailableTextures.FirstOrDefault();
        }

        /// <summary>Shows the top of the current texture once the map has its final size (it is created before the window is laid out).</summary>
        public void ResetMapView()
        {
            if (_context.SelectedTexture.TextureIsInvisible && _textureMap.VisibleTexture is { } texture)
                _textureMap.ResetVisibleTexture(texture);
        }

        // Current visible texture (combo above the map).
        private Texture? _currentTexture;
        public Texture? CurrentTexture
        {
            get => _currentTexture;
            set
            {
                if (!SetProperty(ref _currentTexture, value) || value is null)
                    return;
                if (_textureMap.VisibleTexture != value)
                    _textureMap.ResetVisibleTexture(value);
            }
        }

        // Set list.

        private void RebuildSets()
        {
            // Sync the observable list IN PLACE (never Clear) so the combo keeps its selection - a Clear
            // would null SelectedSet and, if triggered during a Frames change, re-enter Frames.Clear().
            _lockUi = true;

            while (Sets.Count > _sets.Count)
                Sets.RemoveAt(Sets.Count - 1);

            for (int i = 0; i < Sets.Count; i++)
                if (!ReferenceEquals(Sets[i], _sets[i]))
                    Sets[i] = _sets[i];

            while (Sets.Count < _sets.Count)
                Sets.Add(_sets[Sets.Count]);

            _lockUi = false;
        }

        private void OnAnimatedTexturesChanged()
        {
            RebuildSets();
            if (SelectedSet == null)
                SelectedSet = Sets.LastOrDefault();

            // The legacy form re-ran UpdateCurrentAnimationDisplay here, so FPS/effect edits
            // (e.g. the TRNG combos) retune the preview timer interval immediately.
            UpdatePreviewState();
        }

        partial void OnSelectedSetChanged(AnimatedTextureSet? value)
        {
            // Ignore selection changes raised while we are rebuilding collections (prevents re-entrancy).
            if (_lockUi)
                return;

            _lockUi = true;
            Frames.Clear();
            if (value != null)
            {
                foreach (var frame in value.Frames)
                    Frames.Add(new AnimatedTextureFrameViewModel(frame));
                _name = value.Name ?? string.Empty;
                _selectedAnimationType = value.AnimationType;
                _fps = value.Fps;
                LoadSettings(value);
            }
            else
            {
                _name = string.Empty;
            }
            _lockUi = false;

            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(SelectedAnimationType));
            OnPropertyChanged(nameof(Fps));
            OnPropertyChanged(nameof(HasSelectedSet));
            RefreshSettingsState();
            RefreshCommandStates();

            if (_animatedMap != null)
                _animatedMap.SelectedSet = value;
            _textureMap.InvalidateVisual();

            _previewCurrentFrame = null;
            _previewCurrentRepeatTimes = 0;
            _lastX = 0;
            _lastY = 0;
            UpdatePreviewState();
        }

        public bool HasSelectedSet => SelectedSet != null;

        private void OnFramesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (_lockUi || SelectedSet == null)
                return;

            // A frame add/remove does not change the set list, so only refresh the map + preview.
            // (Rebuilding the set combo here would re-enter this collection's CollectionChanged.)
            SelectedSet.Frames = Frames.Select(frame => frame.Model).ToList();
            _textureMap.InvalidateVisual();
            UpdatePreviewState();
        }

        // Editable set name (written by the rename prompt; see RenameSetCommand).

        private string _name = string.Empty;
        public string Name
        {
            get => _name;
            set
            {
                if (_lockUi || SelectedSet == null)
                {
                    SetProperty(ref _name, value);
                    return;
                }
                SetProperty(ref _name, value);
                SelectedSet.Name = value;
                RebuildSets();
            }
        }

        // Settings.

        private AnimatedTextureAnimationType _selectedAnimationType;
        public AnimatedTextureAnimationType SelectedAnimationType
        {
            get => _selectedAnimationType;
            set
            {
                if (!SetProperty(ref _selectedAnimationType, value) || _lockUi || SelectedSet == null)
                    return;
                SelectedSet.AnimationType = value;
                RefreshSettingsState();
                UpdatePreviewState();
                _context.OnAnimatedTexturesChanged?.Invoke();
            }
        }

        private double _fps = 16.0;
        public double Fps
        {
            get => _fps;
            set
            {
                if (!SetProperty(ref _fps, value) || _lockUi || SelectedSet == null)
                    return;
                SelectedSet.Fps = (float)value;
                UpdatePreviewState();
                _context.OnAnimatedTexturesChanged?.Invoke();
            }
        }

        // Commands.

        [RelayCommand]
        private void NewSet()
        {
            var set = new AnimatedTextureSet { Name = _localizationService.Format("NewSetName", _sets.Count) };
            _sets.Add(set);
            RebuildSets();
            SelectedSet = set;
        }

        [RelayCommand(CanExecute = nameof(HasSelectedSet))]
        private void RenameSet()
        {
            InputRequested?.Invoke(this, new TextInputRequest(
                _localizationService["RenameSetTitle"],
                _localizationService["Name"],
                Name,
                value => Name = value));
        }

        [RelayCommand(CanExecute = nameof(HasSelectedSet))]
        private void CloneSet()
        {
            if (SelectedSet == null)
                return;
            var clone = SelectedSet.Clone();
            clone.Name = _localizationService.Format("ClonedSetName", SelectedSet.Name ?? _localizationService["FallbackSetName"]);
            _sets.Add(clone);
            RebuildSets();
            SelectedSet = clone;
        }

        [RelayCommand(CanExecute = nameof(HasSelectedSet))]
        private void DeleteSet()
        {
            if (SelectedSet == null)
                return;

            if (SelectedSet.Frames.Count > 0 &&
                !_messageService.ShowConfirmation(_localizationService.Format("DeleteSetConfirm", SelectedSet)))
                return;

            int index = Sets.IndexOf(SelectedSet);
            _sets.Remove(SelectedSet);
            RebuildSets();
            SelectedSet = Sets.Count > 0 ? Sets[Math.Min(index, Sets.Count - 1)] : null;
        }

        [RelayCommand]
        private void AddFrame()
        {
            var frame = GetSelectedFrame();
            if (frame == null || SelectedSet == null)
            {
                if (frame != null && SelectedSet == null)
                    NewSet();
                if (frame == null)
                    return;
            }

            var row = new AnimatedTextureFrameViewModel(frame);
            Frames.Add(row);
            SelectedFrame = row;
        }

        [RelayCommand(CanExecute = nameof(HasSelectedFrame))]
        private void UpdateFrame()
        {
            var source = GetSelectedFrame();
            if (source == null)
                return;

            foreach (int index in GetSelectedIndices())
            {
                var frame = Frames[index];

                frame.Texture = source.Texture;
                frame.TexCoord0 = source.TexCoord0;
                frame.TexCoord1 = source.TexCoord1;
                frame.TexCoord2 = source.TexCoord2;
                frame.TexCoord3 = source.TexCoord3;
            }

            _textureMap.InvalidateVisual(); // The set outlines on the atlas follow the frame.
            _context.OnAnimatedTexturesChanged?.Invoke();
        }

        [RelayCommand]
        private void DeleteFrame()
        {
            var indices = GetSelectedIndices();

            if (indices.Count == 0)
                return;

            for (int i = indices.Count - 1; i >= 0; i--)
                Frames.RemoveAt(indices[i]);

            SelectedFrame = Frames.Count > 0 ? Frames[Math.Min(indices[0], Frames.Count - 1)] : null;
        }

        // The places of the selected frames from top to bottom.
        private List<int> GetSelectedIndices()
        {
            var selection = SelectedFrames is { Count: > 0 } rows ? rows.OfType<AnimatedTextureFrameViewModel>() : SelectedFrame is { } row ? [row] : [];

            return [.. selection.Select(Frames.IndexOf).Where(index => index >= 0).Order()];
        }

        [RelayCommand]
        private void MoveFrameUp()
        {
            int firstFree = 0;

            // Frames that already stand at the top stay there, the others keep their order.
            foreach (int index in GetSelectedIndices())
            {
                if (index > firstFree)
                    Frames.Move(index, index - 1);

                firstFree++;
            }
        }

        [RelayCommand]
        private void MoveFrameDown()
        {
            int lastFree = Frames.Count - 1;

            foreach (int index in Enumerable.Reverse(GetSelectedIndices()))
            {
                if (index < lastFree)
                    Frames.Move(index, index + 1);

                lastFree--;
            }
        }

        public bool HasSelectedFrame => SelectedFrame is not null;

        /// <summary>Shows the selected frame's texture area in the texture map (WinForms row double-click).</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedFrame))]
        private void ShowSelectedFrame()
        {
            if (SelectedFrame is not { } row)
                return;

            var area = new TextureArea
            {
                Texture = row.Texture,
                TexCoord0 = row.TexCoord0,
                TexCoord1 = row.TexCoord1,
                TexCoord2 = row.TexCoord2,
                TexCoord3 = row.TexCoord3
            };

            if (_textureMap.SelectedTexture == area)
                return;

            _textureMap.ShowTexture(area);
            _context.SelectedTexture = area;
        }

        private AnimatedTextureFrame? GetSelectedFrame()
        {
            TextureArea area = _textureMap.SelectedTexture;
            if (area.Texture is not LevelTexture && area.Texture is not WadTexture)
            {
                _messageService.ShowError(_localizationService["NoValidTextureRegion"], _localizationService["InvalidSelection"]);
                return null;
            }

            return new AnimatedTextureFrame
            {
                Texture = area.Texture,
                TexCoord0 = area.TexCoord0,
                TexCoord1 = area.TexCoord1,
                TexCoord2 = area.TexCoord2,
                TexCoord3 = area.TexCoord3
            };
        }

        [RelayCommand]
        private void Ok() => RequestClose(true);

        [RelayCommand]
        private void Cancel() => RequestClose(false);

        /// <summary>
        /// Final cleanup once the window has closed. Cancel (DialogResult == false) restores the backup;
        /// OK and a plain window close (DialogResult still null) keep the edits, matching the old flow.
        /// </summary>
        public void OnWindowClosed()
        {
            StopPreview();

            if (DialogResult == false)
            {
                _sets.Clear();
                foreach (var set in _backupSets)
                    _sets.Add(set);
            }
            _context.OnAnimatedTexturesChanged?.Invoke();
        }

        private void RefreshCommandStates()
        {
            RenameSetCommand.NotifyCanExecuteChanged();
            CloneSetCommand.NotifyCanExecuteChanged();
            DeleteSetCommand.NotifyCanExecuteChanged();
        }
    }
}
