#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using LevelSettingsData = TombLib.LevelData.LevelSettings;
using static TombLib.LevelData.TRVersion;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Features.Dialogs.TexturePreview;
using TombEditor.Features.Dialogs.WadPreview;
using TombEditor.LevelResources;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Analysis.Sounds;
using TombLib.LevelData.LevelOptions;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WpfColor = System.Windows.Media.Color;

namespace TombEditor.Features.Dialogs.LevelSettings
{
    /// <summary>
    /// Edits a clone of the level's <see cref="LevelSettingsData"/> and applies it via
    /// <see cref="EditorUndoManager.UpdateLevelSettingsWithUndo"/> on Apply or OK.
    /// </summary>
    internal partial class LevelSettingsWindowViewModel : DialogViewModel, IDisposable
    {
        private readonly LevelSession _session;
        private readonly EditorUndoManager _history;
        private readonly ResourceReplacement _replacement;
        private readonly LevelWadFiles _wads;
        private readonly LevelWindows _windows;
        private readonly ViewMessages _messages;
        private readonly ImportedGeometryListEditor _importedGeometryEditor;
        private readonly LevelSettingsData _settings;
        private readonly IDialogService _dialogService;
        private readonly IColorPickerService _colorPickerService;
        private readonly ILocalizationService _localizationService;

        /// <summary>Gets the settings that the window edits, a copy of the ones of the level.</summary>
        public LevelSettingsData Settings => _settings;

        public IReadOnlyList<Game> GameVersions { get; } = AllVersions.ToList();
        public IReadOnlyList<PathVariableRow> PathVariables { get; }

        public LevelSettingsWindowViewModel(
            LevelSession session,
            EditorUndoManager history,
            ResourceReplacement replacement,
            LevelWadFiles wads,
            LevelWindows windows,
            ViewMessages messages,
            ISettings appSettings,
            IDialogService? dialogService = null,
            IColorPickerService? colorPickerService = null,
            ILocalizationService? localizationService = null)
        {
            _session = session;
            _history = history;
            _replacement = replacement;
            _wads = wads;
            _windows = windows;
            _messages = messages;
            _dialogService = ServiceLocator.ResolveService(dialogService);
            _colorPickerService = ServiceLocator.ResolveService(colorPickerService);
            _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);
            _settings = session.Level.Settings.Clone();

            IMessageService messageService = ServiceLocator.ResolveService<IMessageService>();

            TrxTextureDepths = new[]
            {
                _localizationService["TrxDepthDefault"],
                _localizationService["TrxDepth8Bit"],
                _localizationService["TrxDepth16Bit"],
                _localizationService["TrxDepth32Bit"]
            };
            LightQualities = new[]
            {
                _localizationService["LightQualityLow"],
                _localizationService["LightQualityMedium"],
                _localizationService["LightQualityHigh"]
            };

            PathVariables = Enum.GetValues<VariableType>()
                .Select(type => new PathVariableRow(_settings, LevelSettingsData.VariableCreate(type)))
                .ToList();

            Font = CreateCustomResource("Font.pc", "BrowseFontTitle", () => _settings.FontTextureFilePath, path => _settings.FontTextureFilePath = path, _settings.LoadFontTexture);
            Sky = CreateCustomResource("pcsky.raw", "BrowseSkyTitle", () => _settings.SkyTextureFilePath, path => _settings.SkyTextureFilePath = path, _settings.LoadSkyTexture);
            Tr5Sprites = CreateCustomResource("Extra.Tr5.pc", "BrowseTr5SpritesTitle", () => _settings.Tr5ExtraSpritesFilePath, path => _settings.Tr5ExtraSpritesFilePath = path, _settings.LoadTr5ExtraSprites);
            PlayerMovement = new PlayerMovementViewModel(_settings, _localizationService);
            Notes = new LevelNotesViewModel(session.Level.Settings.LevelFilePath, messageService, _localizationService);

            BuildStaticMeshMerges();

            foreach (var texture in _settings.Textures)
                Textures.Add(new TextureRow(_settings, texture, _replacement));
            foreach (var wad in _settings.Wads)
                WadRows.Add(new WadRow(_settings, wad, _replacement));
            foreach (var catalog in _settings.SoundCatalogs)
                SoundCatalogs.Add(CreateSoundCatalogRow(catalog));
            foreach (var soundPath in _settings.WadSoundPaths)
                SampleRows.Add(new SampleRow(_settings, soundPath.Clone()));
            foreach (var geometry in _settings.ImportedGeometries)
                ImportedGeometries.Add(new ImportedGeometryRow(_settings, geometry, _replacement));

            _importedGeometryEditor = new ImportedGeometryListEditor(_settings, ImportedGeometries, appSettings, replacement, _dialogService, messageService);

            Textures.CollectionChanged += (_, _) => SyncResources();
            WadRows.CollectionChanged += (_, _) =>
            {
                SyncResources();
                BuildStaticMeshMerges();
            };
            SoundCatalogs.CollectionChanged += (_, _) => OnSoundSourcesChanged();
            SampleRows.CollectionChanged += (_, _) => OnSoundSourcesChanged();

            ShownSoundInfos = new FilteredSelection<SoundInfoRow>(SoundInfos, row => LevelSounds.HasName(row.Name, SoundFilter), () => _markedSoundInfo, row => _markedSoundInfo = row);
            PopulateSoundInfoList();

            // Reloading a resource from a row sends these messages; the matching rows are refreshed.
            messages.For(this)
                .On<LoadedSoundCatalogsChangedMessage>(static (window, _) => window.RefreshSoundCatalogs())
                .On<LoadedTexturesChangedMessage>(static (window, _) => RefreshRows(window.Textures))
                .On<LoadedWadsChangedMessage>(static (window, _) => RefreshRows(window.WadRows))
                .On<LoadedImportedGeometriesChangedMessage>(static (window, _) => RefreshRows(window.ImportedGeometries));
        }

        /// <summary>Stops listening once the dialog is closed.</summary>
        public void Dispose() => _messages.Stop(this);

        /// <summary>Makes the preview of a texture of the level.</summary>
        /// <param name="texture">The texture.</param>
        /// <returns>The view model of the preview.</returns>
        internal TexturePreviewWindowViewModel MakePreview(LevelTexture texture)
            => _windows.Create<TexturePreviewWindowViewModel>(texture);

        /// <summary>Makes the preview of a wad.</summary>
        /// <param name="wad">The wad.</param>
        /// <returns>The view model of the preview.</returns>
        internal WadPreviewWindowViewModel MakePreview(Wad2 wad)
            => _windows.Create<WadPreviewWindowViewModel>(wad);

        private void RefreshSoundCatalogs()
        {
            RefreshRows(SoundCatalogs);
            PopulateSoundInfoList();
        }

        private static void RefreshRows<T>(IEnumerable<T> rows) where T : ReloadableRow
        {
            foreach (var row in rows.ToList())
                row.Refresh();
        }

        private CustomResourceViewModel CreateCustomResource(string defaultFile, string browseTitleKey, Func<string?> getPath, Action<string?> setPath, Func<string?, ImageC> loadImage)
            => new(_settings, defaultFile, _localizationService.Format("UseDefaultFile", defaultFile), _localizationService[browseTitleKey], getPath, setPath, loadImage);

        private SoundCatalogRow CreateSoundCatalogRow(ReferencedSoundCatalog catalog)
            => new(_settings, catalog, _replacement, OnSoundSourcesChanged, IncludeAllSounds);

        private void OnSoundSourcesChanged()
        {
            SyncResources();
            ResetSoundFilterAndPopulate();
        }

        // Editable resource grids (Textures / Objects / Sound catalogs / Samples).

        public ObservableCollection<TextureRow> Textures { get; } = new();
        public ObservableCollection<WadRow> WadRows { get; } = new();
        public ObservableCollection<SoundCatalogRow> SoundCatalogs { get; } = new();
        public ObservableCollection<SampleRow> SampleRows { get; } = new();

        // Every grid publishes all of its highlighted rows (see DataGridSelection), for the multi-row buttons.

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DeleteTextureCommand))]
        [NotifyCanExecuteChangedFor(nameof(MoveTextureUpCommand))]
        [NotifyCanExecuteChangedFor(nameof(MoveTextureDownCommand))]
        private IList? _selectedTextures;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DeleteWadCommand))]
        [NotifyCanExecuteChangedFor(nameof(MoveWadUpCommand))]
        [NotifyCanExecuteChangedFor(nameof(MoveWadDownCommand))]
        private IList? _selectedWads;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DeleteSoundCatalogCommand))]
        [NotifyCanExecuteChangedFor(nameof(MoveSoundCatalogUpCommand))]
        [NotifyCanExecuteChangedFor(nameof(MoveSoundCatalogDownCommand))]
        [NotifyCanExecuteChangedFor(nameof(AssignFromSelectedCatalogCommand))]
        private IList? _selectedSoundCatalogs;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DeleteSampleCommand))]
        [NotifyCanExecuteChangedFor(nameof(MoveSampleUpCommand))]
        [NotifyCanExecuteChangedFor(nameof(MoveSampleDownCommand))]
        private IList? _selectedSamples;

        // The row that a list shows as selected. The commands that add rows select the last new one, so it comes into view.

        [ObservableProperty]
        private TextureRow? _selectedTexture;

        [ObservableProperty]
        private WadRow? _selectedWad;

        [ObservableProperty]
        private SoundCatalogRow? _selectedSoundCatalog;

        [ObservableProperty]
        private SampleRow? _selectedSample;

        public bool HasSelectedTexture => SelectedTextures is { Count: > 0 };
        public bool HasSelectedWad => SelectedWads is { Count: > 0 };
        public bool HasSelectedSoundCatalog => SelectedSoundCatalogs is { Count: > 0 };
        public bool HasSelectedSample => SelectedSamples is { Count: > 0 };

        [RelayCommand]
        private void AddTextures()
        {
            var paths = LevelFileDialog.BrowseFiles(Owner, _settings, _settings.LevelFilePath, _localizationService["BrowseTexturesTitle"], ImageC.FileExtensions, VariableType.LevelDirectory).ToList();

            AddTextureFiles(paths);
        }

        /// <summary>Loads image files and adds them as level textures.</summary>
        /// <param name="paths">The paths, which may hold variables of the level.</param>
        internal void AddTextureFiles(IReadOnlyList<string> paths)
        {
            // Textures are loaded concurrently.
            var textures = new LevelTexture[paths.Count];
            Parallel.For(0, paths.Count, i => textures[i] = new LevelTexture(_settings, paths[i]));

            foreach (var texture in textures)
                Textures.Add(new TextureRow(_settings, texture, _replacement));

            if (textures.Length > 0)
                SelectedTexture = Textures[^1];
        }

        [RelayCommand(CanExecute = nameof(HasSelectedTexture))] private void DeleteTexture() => SelectionListOperations.Remove(Textures, SelectedTextures);
        [RelayCommand(CanExecute = nameof(HasSelectedTexture))] private void MoveTextureUp() => SelectionListOperations.MoveUp(Textures, SelectedTextures);
        [RelayCommand(CanExecute = nameof(HasSelectedTexture))] private void MoveTextureDown() => SelectionListOperations.MoveDown(Textures, SelectedTextures);

        // Counts the loads that run in the background. Their rows are not in the settings yet, so the settings are not applied meanwhile.
        private int _runningLoads;

        private bool IsNothingLoading => _runningLoads == 0;

        private async Task TrackLoadAsync(Func<Task> load)
        {
            ChangeRunningLoads(1);

            try
            {
                await load();
            }
            finally
            {
                ChangeRunningLoads(-1);
            }
        }

        private void ChangeRunningLoads(int change)
        {
            _runningLoads += change;
            ApplyCommand.NotifyCanExecuteChanged();
            OkCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand]
        private async Task AddWadsAsync()
        {
            var paths = LevelFileDialog.BrowseFiles(Owner, _settings, _settings.LevelFilePath, _localizationService["BrowseWadsTitle"], Wad2.FileExtensions, VariableType.LevelDirectory).ToList();

            await AddWadFilesAsync(paths);
        }

        /// <summary>Loads object files and adds them, with the sound catalogs that belong to them.</summary>
        /// <param name="paths">The paths, which may hold variables of the level.</param>
        internal Task AddWadFilesAsync(IReadOnlyList<string> paths)
            => paths.Count == 0 ? Task.CompletedTask : TrackLoadAsync(() => LoadWadFilesAsync(paths));

        private async Task LoadWadFilesAsync(IReadOnlyList<string> paths)
        {
            // Loading happens off the UI thread so the dialog handler can still show prompts on it.
            var dialogHandler = new GraphicalDialogHandler(Owner);
            var loaded = await Task.Run(() => ReferencedWadLoader.Load(_settings, paths, dialogHandler));

            foreach (var catalog in loaded.SoundCatalogs.Where(catalog => SoundCatalogs.All(row => row.Path != catalog.Path)))
            {
                SoundCatalogs.Add(CreateSoundCatalogRow(catalog));
                IncludeAllSounds(catalog);
            }

            foreach (var wad in loaded.Wads)
                WadRows.Add(new WadRow(_settings, wad, _replacement));

            if (loaded.Wads.Count > 0)
                SelectedWad = WadRows[^1];

            // Autoswitch game version if necessary.
            if (_wads.MatchGameVersion(_settings, loaded.Wads.Select(wad => wad.Wad)))
                NotifyGameVersionChanged();
        }

        /// <summary>Copies the wad and catalog lists from the grid rows into the edited settings.</summary>
        private void SyncResources()
        {
            _settings.Textures.Clear();
            _settings.Textures.AddRange(Textures.Select(row => row.Texture));

            _settings.Wads.Clear();
            _settings.Wads.AddRange(WadRows.Select(row => row.Wad));

            _settings.SoundCatalogs.Clear();
            _settings.SoundCatalogs.AddRange(SoundCatalogs.Select(row => row.Catalog));

            _settings.WadSoundPaths.Clear();
            _settings.WadSoundPaths.AddRange(SampleRows.Select(row => row.SoundPath.Clone()));
        }

        private void IncludeAllSounds(ReferencedSoundCatalog catalog)
        {
            UsedSounds.AddOfCatalog(_settings, catalog);
            ResetSoundFilterAndPopulate();
        }

        [RelayCommand(CanExecute = nameof(HasSelectedWad))] private void DeleteWad() => SelectionListOperations.Remove(WadRows, SelectedWads);
        [RelayCommand(CanExecute = nameof(HasSelectedWad))] private void MoveWadUp() => SelectionListOperations.MoveUp(WadRows, SelectedWads);
        [RelayCommand(CanExecute = nameof(HasSelectedWad))] private void MoveWadDown() => SelectionListOperations.MoveDown(WadRows, SelectedWads);

        [RelayCommand]
        private async Task AddSoundCatalogsAsync()
        {
            var paths = LevelFileDialog.BrowseFiles(Owner, _settings, _settings.LevelFilePath, _localizationService["BrowseSoundCatalogsTitle"], WadSounds.FileExtensions, VariableType.LevelDirectory)
                .Where(path => SoundCatalogs.All(catalog => catalog.Path != path))
                .ToList();

            await AddSoundCatalogFilesAsync(paths);
        }

        /// <summary>Loads sound catalogs and adds them.</summary>
        /// <param name="paths">The paths, which may hold variables of the level.</param>
        internal Task AddSoundCatalogFilesAsync(IReadOnlyList<string> paths)
            => paths.Count == 0 ? Task.CompletedTask : TrackLoadAsync(() => LoadSoundCatalogFilesAsync(paths));

        private async Task LoadSoundCatalogFilesAsync(IReadOnlyList<string> paths)
        {
            // Loading happens off the UI thread so the dialog handler can still show prompts on it.
            var dialogHandler = new GraphicalDialogHandler(Owner);
            var catalogs = new ReferencedSoundCatalog[paths.Count];
            await Task.Run(() => Parallel.For(0, paths.Count, i => catalogs[i] = new ReferencedSoundCatalog(_settings, paths[i], dialogHandler)));

            foreach (var catalog in catalogs)
                SoundCatalogs.Add(CreateSoundCatalogRow(catalog));

            SelectedSoundCatalog = SoundCatalogs[^1];
        }

        [RelayCommand(CanExecute = nameof(HasSelectedSoundCatalog))] private void DeleteSoundCatalog() => SelectionListOperations.Remove(SoundCatalogs, SelectedSoundCatalogs);
        [RelayCommand(CanExecute = nameof(HasSelectedSoundCatalog))] private void MoveSoundCatalogUp() => SelectionListOperations.MoveUp(SoundCatalogs, SelectedSoundCatalogs);
        [RelayCommand(CanExecute = nameof(HasSelectedSoundCatalog))] private void MoveSoundCatalogDown() => SelectionListOperations.MoveDown(SoundCatalogs, SelectedSoundCatalogs);

        [RelayCommand]
        private void AddSample()
        {
            string? result = LevelFileDialog.BrowseFolder(Owner, _settings, _settings.LevelFilePath, _localizationService["BrowseNewSoundFolderTitle"], VariableType.LevelDirectory);
            if (result != null)
                AddSampleFolder(result);
        }

        /// <summary>Adds a folder of sounds.</summary>
        /// <param name="path">The path, which may hold variables of the level.</param>
        internal void AddSampleFolder(string path)
        {
            SampleRows.Add(new SampleRow(_settings, new WadSoundPath(path)));
            SelectedSample = SampleRows[^1];
        }

        [RelayCommand(CanExecute = nameof(HasSelectedSample))] private void DeleteSample() => SelectionListOperations.Remove(SampleRows, SelectedSamples);
        [RelayCommand(CanExecute = nameof(HasSelectedSample))] private void MoveSampleUp() => SelectionListOperations.MoveUp(SampleRows, SelectedSamples);
        [RelayCommand(CanExecute = nameof(HasSelectedSample))] private void MoveSampleDown() => SelectionListOperations.MoveDown(SampleRows, SelectedSamples);

        // Game tab.

        public Game GameVersion
        {
            get => _settings.GameVersion;
            set
            {
                if (_settings.GameVersion == value)
                    return;
                _settings.GameVersion = value;
                _settings.ConvertLevelExtension();
                NotifyGameVersionChanged();
            }
        }

        private void NotifyGameVersionChanged()
        {
            OnPropertyChanged(nameof(GameVersion));
            OnPropertyChanged(nameof(GameLevelFilePath));
            OnPropertyChanged(nameof(HasScriptDirectory));
            OnPropertyChanged(nameof(HasLuaScript));
            OnPropertyChanged(nameof(HasSoundAreas));
            OnPropertyChanged(nameof(SupportsExtraBlendingModes));
            OnPropertyChanged(nameof(SupportsExtraReverbPresets));
            OnPropertyChanged(nameof(SupportsQuickStart));
            OnPropertyChanged(nameof(SupportsAggressiveTexturePacking));
            OnPropertyChanged(nameof(SupportsAggressiveFloordataPacking));
            OnPropertyChanged(nameof(SupportsRoom32BitLighting));
            OnPropertyChanged(nameof(CanDither16BitTextures));
            OnPropertyChanged(nameof(SupportsTextureCompression));
            OnPropertyChanged(nameof(SupportsAnimatedTextureRemap));
            OnPropertyChanged(nameof(SupportsVerticalRoomOrder));
            OnPropertyChanged(nameof(HasFontTexture));
            OnPropertyChanged(nameof(HasSkyTexture));
            OnPropertyChanged(nameof(SupportsTr5LaraAndWeather));
            OnPropertyChanged(nameof(SupportsTrxOptions));
            OnPropertyChanged(nameof(HasExtraSprites));
            OnPropertyChanged(nameof(UsesMainSfx));
            OnPropertyChanged(nameof(SupportsSamplePaths));
            OnPropertyChanged(nameof(CatalogsPrompt));
            OnPropertyChanged(nameof(SamplesPrompt));
            OnPropertyChanged(nameof(HasTriangles));
            OnPropertyChanged(nameof(OnlySquareSurfaces));
            PlayerMovement.NotifyGameVersionChanged();
            RaiseAllValidity();
            PopulateSoundInfoList();
        }

        public bool UsesMainSfx => _settings.Engine.Sounds.HasMainSfx;
        public bool SupportsSamplePaths => !UsesMainSfx;
        public string CatalogsPrompt => _localizationService["CatalogsPromptBase"] + "\n" + _localizationService[UsesMainSfx ? "CatalogsPromptMainSfx" : "CatalogsPromptNew"];
        public string SamplesPrompt => _localizationService[UsesMainSfx ? "SamplesPromptMainSfx" : "SamplesPromptNew"];

        public string GameExecutableFilePath { get => _settings.GameExecutableFilePath; set { SetSetting(_settings.GameExecutableFilePath, value, v => _settings.GameExecutableFilePath = v); RaiseAllValidity(); } }
        public string GameLevelFilePath { get => _settings.GameLevelFilePath; set { SetSetting(_settings.GameLevelFilePath, value, v => _settings.GameLevelFilePath = v); RaiseAllValidity(); } }
        public string ScriptDirectory { get => _settings.ScriptDirectory; set { SetSetting(_settings.ScriptDirectory, value, v => _settings.ScriptDirectory = v); RaiseAllValidity(); } }
        public string TenLuaScriptFile { get => _settings.TenLuaScriptFile; set { SetSetting(_settings.TenLuaScriptFile, value, v => _settings.TenLuaScriptFile = v); RaiseAllValidity(); } }

        public bool GameEnableQuickStartFeature { get => _settings.GameEnableQuickStartFeature; set => SetSetting(_settings.GameEnableQuickStartFeature, value, v => _settings.GameEnableQuickStartFeature = v); }
        public bool GameEnableExtraReverbPresets { get => _settings.GameEnableExtraReverbPresets; set => SetSetting(_settings.GameEnableExtraReverbPresets, value, v => _settings.GameEnableExtraReverbPresets = v); }
        public bool GameEnableExtraBlendingModes { get => _settings.GameEnableExtraBlendingModes ?? false; set => SetSetting(_settings.GameEnableExtraBlendingModes ?? false, value, v => _settings.GameEnableExtraBlendingModes = v); }

        // Paths tab.

        public string LevelFilePath { get => _settings.LevelFilePath; set { SetSetting(_settings.LevelFilePath, value, v => _settings.LevelFilePath = v); RaiseAllValidity(); RefreshResourcePreviews(); } }
        public string GameDirectory { get => _settings.GameDirectory; set { SetSetting(_settings.GameDirectory, value, v => _settings.GameDirectory = v); RaiseAllValidity(); RefreshResourcePreviews(); } }

        private void RefreshResourcePreviews()
        {
            Font.Refresh();
            Sky.Refresh();
            Tr5Sprites.Refresh();
        }

        // Path validity (true = path exists; bound to red highlight when false).

        public bool LevelFilePathValid => Directory.Exists(PathC.GetDirectoryNameTry(_settings.LevelFilePath));
        public bool GameDirectoryValid => Directory.Exists(_settings.MakeAbsolute(_settings.GameDirectory));
        public bool GameLevelFilePathValid
        {
            get
            {
                string path = _settings.MakeAbsolute(_settings.GameLevelFilePath);
                return Directory.Exists(PathC.GetDirectoryNameTry(path)) && !string.IsNullOrEmpty(Path.GetExtension(path));
            }
        }
        public bool GameExecutableValid => File.Exists(_settings.MakeAbsolute(_settings.GameExecutableFilePath));
        public bool ScriptDirectoryValid => Directory.Exists(_settings.MakeAbsolute(_settings.ScriptDirectory));
        public bool LuaValid => File.Exists(_settings.MakeAbsolute(_settings.TenLuaScriptFile));

        private void RaiseAllValidity()
        {
            foreach (var variable in PathVariables)
                variable.Refresh();

            OnPropertyChanged(nameof(LevelFilePathValid));
            OnPropertyChanged(nameof(GameDirectoryValid));
            OnPropertyChanged(nameof(GameLevelFilePathValid));
            OnPropertyChanged(nameof(GameExecutableValid));
            OnPropertyChanged(nameof(ScriptDirectoryValid));
            OnPropertyChanged(nameof(LuaValid));
        }

        // Version-dependent visibility.

        public bool HasScriptDirectory => _settings.Engine.Files.HasScriptDirectory;
        public bool HasLuaScript => _settings.Engine.Files.HasLuaScript;
        public bool HasSoundAreas => _settings.Engine.Sounds.HasAreas;

        // The options that the engine uses; the window hides or turns off the others.

        public bool SupportsExtraBlendingModes => IsUsed(LevelOption.ExtraBlendingModes);
        public bool SupportsExtraReverbPresets => IsUsed(LevelOption.ExtraReverbPresets);
        public bool SupportsQuickStart => IsUsed(LevelOption.QuickStart);
        public bool SupportsAggressiveTexturePacking => IsUsed(LevelOption.AggressiveTexturePacking);
        public bool SupportsAggressiveFloordataPacking => IsUsed(LevelOption.AggressiveFloordataPacking);
        public bool SupportsRoom32BitLighting => IsUsed(LevelOption.Room32BitLighting);
        public bool CanDither16BitTextures => IsUsed(LevelOption.Dither16BitTextures);
        public bool SupportsTextureCompression => IsUsed(LevelOption.CompressTextures);
        public bool SupportsAnimatedTextureRemap => IsUsed(LevelOption.RemapAnimatedTextures);
        public bool SupportsVerticalRoomOrder => IsUsed(LevelOption.RearrangeVerticalRooms);
        public bool HasFontTexture => _settings.Engine.Textures.HasFontTexture;
        public bool HasSkyTexture => _settings.Engine.Textures.HasSkyTexture;
        public bool SupportsTr5LaraAndWeather => IsUsed(LevelOption.Tr5LaraType) || IsUsed(LevelOption.Tr5WeatherType);
        public bool SupportsTrxOptions => IsUsed(LevelOption.TrxTextureBitDepth) || IsUsed(LevelOption.TrxConvertFlybysToCinematicFrames) || IsUsed(LevelOption.TrxUseAlternateGroups);
        public bool HasExtraSprites => _settings.Engine.Textures.HasExtraSprites;

        private bool IsUsed(LevelOption option)
            => _settings.Engine.Options.IsUsed(option);

        // TRX tab.

        public IReadOnlyList<string> TrxTextureDepths { get; }

        public string SelectedTrxDepth
        {
            get => _settings.TrxTextureBitDepth switch { TrxTextureBitDepth.Bit8 => TrxTextureDepths[1], TrxTextureBitDepth.Bit16 => TrxTextureDepths[2], TrxTextureBitDepth.Bit32 => TrxTextureDepths[3], _ => TrxTextureDepths[0] };
            set { _settings.TrxTextureBitDepth = value == TrxTextureDepths[1] ? TrxTextureBitDepth.Bit8 : value == TrxTextureDepths[2] ? TrxTextureBitDepth.Bit16 : value == TrxTextureDepths[3] ? TrxTextureBitDepth.Bit32 : TrxTextureBitDepth.Default; OnPropertyChanged(); }
        }

        /// <summary>
        /// Gets or sets whether TRX levels support multiple alternate room groups.
        /// </summary>
        public bool TrxUseAlternateGroups
        {
            get => _settings.TrxUseAlternateGroups;
            set { _settings.TrxUseAlternateGroups = value; OnPropertyChanged(); }
        }

        public bool TrxConvertFlybysToCinematicFrames
        {
            get => _settings.TrxConvertFlybysToCinematicFrames;
            set { _settings.TrxConvertFlybysToCinematicFrames = value; OnPropertyChanged(); }
        }

        // Sky & font tab.

        public IReadOnlyList<Tr5WeatherType> Tr5WeatherTypes { get; } = Enum.GetValues(typeof(Tr5WeatherType)).Cast<Tr5WeatherType>().ToList();
        public IReadOnlyList<Tr5LaraType> Tr5LaraTypes { get; } = Enum.GetValues(typeof(Tr5LaraType)).Cast<Tr5LaraType>().ToList();

        public Tr5WeatherType Tr5WeatherType { get => _settings.Tr5WeatherType; set => SetSetting(_settings.Tr5WeatherType, value, v => _settings.Tr5WeatherType = v); }
        public Tr5LaraType Tr5LaraType { get => _settings.Tr5LaraType; set => SetSetting(_settings.Tr5LaraType, value, v => _settings.Tr5LaraType = v); }

        public CustomResourceViewModel Font { get; }
        public CustomResourceViewModel Sky { get; }
        public CustomResourceViewModel Tr5Sprites { get; }

        // Gameplay tab.

        public PlayerMovementViewModel PlayerMovement { get; }

        /// <summary>Gets the notes of the level for agents.</summary>
        public LevelNotesViewModel Notes { get; }

        /// <summary>Gets whether the engine has triangles, so that the builder can decide whether agents may make them. Without them agents never do unless they are told to.</summary>
        public bool HasTriangles => _settings.Engine.Sectors.HasTriangles;

        public bool OnlySquareSurfaces { get => _settings.OnlySquareSurfaces || !HasTriangles; set => SetSetting(_settings.OnlySquareSurfaces, value, v => _settings.OnlySquareSurfaces = v); }

        // Misc tab.

        public IReadOnlyList<string> SampleRates { get; } = new[] { "11025", "22050", "44100", "48000" };
        public IReadOnlyList<string> LightQualities { get; }

        public double TexturePadding { get => _settings.TexturePadding; set => SetSetting<double>(_settings.TexturePadding, value, v => _settings.TexturePadding = (int)v); }
        public bool Dither16BitTextures { get => _settings.Dither16BitTextures; set => SetSetting(_settings.Dither16BitTextures, value, v => _settings.Dither16BitTextures = v); }
        public bool CompressTextures { get => _settings.CompressTextures; set => SetSetting(_settings.CompressTextures, value, v => _settings.CompressTextures = v); }
        public bool AgressiveTexturePacking { get => _settings.AgressiveTexturePacking; set => SetSetting(_settings.AgressiveTexturePacking, value, v => _settings.AgressiveTexturePacking = v); }
        public bool AgressiveFloordataPacking { get => _settings.AgressiveFloordataPacking; set => SetSetting(_settings.AgressiveFloordataPacking, value, v => _settings.AgressiveFloordataPacking = v); }
        public bool Room32BitLighting { get => _settings.Room32BitLighting; set => SetSetting(_settings.Room32BitLighting, value, v => _settings.Room32BitLighting = v); }
        public bool RemapAnimatedTextures { get => _settings.RemapAnimatedTextures; set => SetSetting(_settings.RemapAnimatedTextures, value, v => _settings.RemapAnimatedTextures = v); }
        public bool RearrangeVerticalRooms { get => _settings.RearrangeVerticalRooms; set => SetSetting(_settings.RearrangeVerticalRooms, value, v => _settings.RearrangeVerticalRooms = v); }
        public bool RemoveUnusedObjects { get => _settings.RemoveUnusedObjects; set => SetSetting(_settings.RemoveUnusedObjects, value, v => _settings.RemoveUnusedObjects = v); }
        public bool AutoAssignSoundsIfNoSelection { get => _settings.AutoAssignSoundsIfNoSelection; set => SetSetting(_settings.AutoAssignSoundsIfNoSelection, value, v => _settings.AutoAssignSoundsIfNoSelection = v); }

        public bool EnableCustomSampleRate
        {
            get => _settings.EnableCustomSampleRate;
            set { if (SetSetting(_settings.EnableCustomSampleRate, value, v => _settings.EnableCustomSampleRate = v)) OnPropertyChanged(nameof(CanEditSampleRate)); }
        }
        public bool CanEditSampleRate => _settings.EnableCustomSampleRate;

        public int DefaultLightQualityIndex
        {
            get => _settings.DefaultLightQuality == LightQuality.Default ? 0 : (int)_settings.DefaultLightQuality - 1;
            set { _settings.DefaultLightQuality = (LightQuality)(value + 1); OnPropertyChanged(); }
        }

        public string SelectedSampleRate
        {
            get => _settings.CustomSampleRate.ToString();
            set { if (int.TryParse(value, out int rate)) { _settings.CustomSampleRate = rate; OnPropertyChanged(); } }
        }

        public WpfColor AmbientLightColor => (_settings.DefaultAmbientLight * 0.5f).ToWPFColor();

        [RelayCommand]
        private void PickAmbientLight()
        {
            Vector3? pickedColor = _colorPickerService.PickColor(_settings.DefaultAmbientLight * 0.5f);
            if (pickedColor == null)
                return;

            _settings.DefaultAmbientLight = pickedColor.Value * 2.0f;
            OnPropertyChanged(nameof(AmbientLightColor));
        }

        // Browse commands.

        [RelayCommand]
        private void BrowseLevelFile()
            => SetIfBrowsed(LevelFileDialog.BrowseFile(Owner, _settings, _settings.LevelFilePath, _localizationService["BrowseLevelFileTitle"], LevelSettingsData.FileFormatsLevel, null, true), v => LevelFilePath = v);

        [RelayCommand]
        private void BrowseGameDirectory()
            => SetIfBrowsed(LevelFileDialog.BrowseFolder(Owner, _settings, _settings.GameDirectory, _localizationService["BrowseGameDirectoryTitle"], VariableType.LevelDirectory), v => GameDirectory = v);

        [RelayCommand]
        private void BrowseGameLevelFile()
            => SetIfBrowsed(LevelFileDialog.BrowseFile(Owner, _settings, _settings.GameLevelFilePath, _localizationService["BrowseGameLevelFileTitle"], LevelSettingsData.FileFormatsLevelCompiled, VariableType.GameDirectory, true), v => GameLevelFilePath = v);

        [RelayCommand]
        private void BrowseGameExecutable()
            => SetIfBrowsed(LevelFileDialog.BrowseFile(Owner, _settings, _settings.GameExecutableFilePath, _localizationService["BrowseGameExecutableTitle"], new[] { new FileFormat("Windows executables", "exe") }, VariableType.GameDirectory, false), v => GameExecutableFilePath = v);

        [RelayCommand]
        private void BrowseScript()
            => SetIfBrowsed(LevelFileDialog.BrowseFolder(Owner, _settings, _settings.ScriptDirectory, _localizationService["BrowseScriptTitle"], VariableType.LevelDirectory), v => ScriptDirectory = v);

        [RelayCommand]
        private void BrowseLua()
            => SetIfBrowsed(LevelFileDialog.BrowseFile(Owner, _settings, _settings.TenLuaScriptFile, _localizationService["BrowseLuaTitle"], new[] { new FileFormat("Lua script", "lua") }, VariableType.LevelDirectory, false), v => TenLuaScriptFile = v);

        // Static meshes tab.

        public ObservableCollection<StaticMeshMergeRow> StaticMeshMerges { get; } = new();

        [RelayCommand]
        private void SelectAllStatics() => ToggleStatics(true, bypassShatterable: false);

        [RelayCommand]
        private void SelectAllButShatterStatics() => ToggleStatics(true, bypassShatterable: true);

        [RelayCommand]
        private void DeselectAllStatics() => ToggleStatics(false, bypassShatterable: false);

        private void ToggleStatics(bool value, bool bypassShatterable)
        {
            foreach (var row in StaticMeshMerges)
            {
                if (value && bypassShatterable && IsShatterable(row.MeshId))
                {
                    row.Merge = false;
                    continue;
                }

                row.Merge = value;
                if (!value)
                    row.InterpretShadesAsEffect = false;
            }
        }

        private bool IsShatterable(uint meshId)
            => _settings.WadTryGetStatic(new WadStaticId(meshId)) is { } staticMesh && PlaceableCategories.IsShatterable(_settings.GameVersion, staticMesh);

        private void BuildStaticMeshMerges()
        {
            // Rows edited earlier in this session survive a rebuild.
            var previousRows = StaticMeshMerges.ToDictionary(row => row.Entry.meshId);

            StaticMeshMerges.Clear();
            foreach (var staticMesh in _settings.WadGetAllStatics())
            {
                uint typeId = staticMesh.Value.Id.TypeId;

                if (previousRows.TryGetValue(typeId, out var previousRow))
                {
                    StaticMeshMerges.Add(previousRow);
                    continue;
                }

                var existing = _settings.AutoStaticMeshMerges.FirstOrDefault(e => e.meshId.Equals(typeId));
                StaticMeshMerges.Add(new StaticMeshMergeRow(existing ?? new AutoStaticMeshMergeEntry(typeId, false, false, false, false, _settings)));
            }
        }

        // Imported geometry tab.

        public ObservableCollection<ImportedGeometryRow> ImportedGeometries { get; } = new();

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DeleteImportedGeometryCommand))]
        private IList? _selectedImportedGeometries;

        [ObservableProperty] private ImportedGeometryRow? _selectedImportedGeometry;

        public bool HasSelectedImportedGeometry => SelectedImportedGeometries is { Count: > 0 };

        [RelayCommand]
        private async Task AddImportedGeometryAsync()
            => SelectedImportedGeometry = await _importedGeometryEditor.AddAsync(this) ?? SelectedImportedGeometry;

        [RelayCommand(CanExecute = nameof(HasSelectedImportedGeometry))]
        private void DeleteImportedGeometry() => _importedGeometryEditor.Delete(SelectedImportedGeometries);

        // Sound selection (Sound catalogs tab).

        public ObservableCollection<SoundInfoRow> SoundInfos { get; } = new();

        /// <summary>Gets the sounds whose names hold the filter text, for the list. The filter changes neither the selected sounds of the level nor the marked row.</summary>
        public FilteredSelection<SoundInfoRow> ShownSoundInfos { get; }

        private SoundInfoRow? _markedSoundInfo;
        private string _soundFilter = string.Empty;

        /// <summary>Gets or sets the filter text of the sound list.</summary>
        public string SoundFilter
        {
            get => _soundFilter;
            set
            {
                if (SetProperty(ref _soundFilter, value))
                    ShownSoundInfos.Refresh();
            }
        }

        /// <summary>Gets the totals shown below the sound list; missing sounds are only mentioned when there are any.</summary>
        public string SoundStatistics
        {
            get
            {
                int missingCount = _settings.SelectedAndMissingSounds.Count;
                string text = _localizationService.Format("SoundStatistics", _settings.GlobalSoundMap.Count, _settings.SelectedSounds.Count);

                return missingCount == 0 ? text : text + _localizationService.Format("SoundStatisticsMissing", missingCount);
            }
        }

        public bool HasMissingSounds => _settings.SelectedAndMissingSounds.Count > 0;

        [RelayCommand] private void AssignFromWads() { UsedSounds.AddOfWads(_settings); PopulateSoundInfoList(); }
        [RelayCommand] private void AssignFromSoundSources() { UsedSounds.AddOfSoundSources(_settings, _session.Level); PopulateSoundInfoList(); }
        [RelayCommand] private void AssignHardcodedSounds() { UsedSounds.AddNeededByEngine(_settings); PopulateSoundInfoList(); }

        [RelayCommand]
        private void AutodetectSounds()
        {
            if (_settings.SelectedSounds.Count > 0 &&
                UserDialogs.Show(Owner, "Deselect all sounds before autodetection?", "Deselect sounds", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
            {
                _settings.SelectedSounds.Clear();
            }

            UsedSounds.AddDetected(_settings, _session.Level);
            PopulateSoundInfoList();
        }

        [RelayCommand]
        private void AssignFromSelectedCatalog()
        {
            foreach (var row in SelectedSoundCatalogs?.OfType<SoundCatalogRow>().ToList() ?? [])
                UsedSounds.AddOfCatalog(_settings, row.Catalog);

            PopulateSoundInfoList();
        }

        [RelayCommand]
        private void SelectAllSounds()
        {
            foreach (var catalog in _settings.SoundCatalogs)
                UsedSounds.AddOfCatalog(_settings, catalog);

            ResetSoundFilterAndPopulate();
        }

        [RelayCommand]
        private void DeselectAllSounds()
        {
            _settings.SelectedSounds.Clear();
            ResetSoundFilterAndPopulate();
        }

        [RelayCommand(CanExecute = nameof(HasMissingSounds))]
        private void RemoveMissingSounds()
        {
            _settings.SelectedSounds = _settings.SelectedSounds.Except(_settings.SelectedAndMissingSounds).ToList();
            PopulateSoundInfoList();
        }

        private void ResetSoundFilterAndPopulate()
        {
            SoundFilter = string.Empty;
            PopulateSoundInfoList();
        }

        private void RaiseSoundStatisticsChanged() => OnPropertyChanged(nameof(SoundStatistics));

        private void PopulateSoundInfoList()
        {
            SoundInfos.Clear();
            var paths = _settings.GetRecursiveListOfSoundPaths();

            foreach (LevelSound sound in LevelSounds.Of(_settings))
            {
                string area = GetNgDescription(sound.Id, out int originalId);

                if (sound.Info is not { } info)
                {
                    SoundInfos.Add(new SoundInfoRow(_settings.SelectedSounds, RaiseSoundStatisticsChanged, sound.Id, sound.Name, _localizationService["CatalogNotPresent"], string.Empty, area, originalId, true));
                    continue;
                }

                int sampleCount = info.SampleCount(_settings, paths);
                string samples = sampleCount == 0 ? _localizationService["SamplesMissing"] : sampleCount == -1 ? _localizationService["SamplesNone"] : sampleCount.ToString();
                SoundInfos.Add(new SoundInfoRow(_settings.SelectedSounds, RaiseSoundStatisticsChanged, sound.Id, sound.Name, info.SoundCatalog, samples, area, originalId, sampleCount == 0));
            }

            RaiseSoundStatisticsChanged();
            OnPropertyChanged(nameof(HasMissingSounds));
            RemoveMissingSoundsCommand.NotifyCanExecuteChanged();
        }

        private string GetNgDescription(int id, out int originalId)
        {
            originalId = id;
            if (!HasSoundAreas)
                return string.Empty;

            if (id < 370) { originalId = id; return "TR4"; }
            if (id < 500) { originalId = id - 370; return "NGReserved"; }
            if (id < 525) { originalId = id - 500; return "CustEnv"; }
            if (id < 602) { originalId = id - 525; return "CustAnims"; }
            if (id < 858) { originalId = id - 602; return "TR1"; }
            if (id < 1228) { originalId = id - 858; return "TR2"; }
            if (id < 1598) { originalId = id - 1228; return "TR3"; }
            originalId = id - 1598;
            return "TR5";
        }

        // Dialog commands.

        [RelayCommand(CanExecute = nameof(IsNothingLoading))]
        private void Apply() => TryApply();

        [RelayCommand(CanExecute = nameof(IsNothingLoading))]
        private void Ok()
        {
            if (TryApply())
                RequestClose(true);
        }

        private bool TryApply()
        {
            // A command that is run in code does not ask whether it can run.
            if (!IsNothingLoading || !_history.EnsureNoResourceChangePending() || !Notes.TrySave())
                return false;

            CommitCollections();
            _history.UpdateLevelSettingsWithUndo(_settings.Clone());

            return true;
        }

        [RelayCommand]
        private void Cancel() => RequestClose(false);

        // Helpers.

        private static IWindowOwner Owner => WPFUtils.GetWindowOwner();

        private void CommitCollections()
        {
            SyncResources();

            _settings.AutoStaticMeshMerges.Clear();
            foreach (var row in StaticMeshMerges)
                if (row.Merge)
                    _settings.AutoStaticMeshMerges.Add(row.Entry.Clone(_settings)); // Clone(), otherwise merge entries won't update
        }

        private bool SetSetting<T>(T current, T value, System.Action<T> setter, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(current, value))
                return false;
            setter(value);
            OnPropertyChanged(propertyName);
            return true;
        }

        private static void SetIfBrowsed(string? result, System.Action<string> apply)
        {
            if (result != null)
                apply(result);
        }

        public partial class StaticMeshMergeRow : ObservableObject
        {
            public AutoStaticMeshMergeEntry Entry { get; }

            public StaticMeshMergeRow(AutoStaticMeshMergeEntry entry) => Entry = entry;

            public string StaticMesh => Entry.StaticMesh;
            public uint MeshId => Entry.meshId;

            public bool Merge { get => Entry.Merge; set { if (Entry.Merge == value) return; Entry.Merge = value; OnPropertyChanged(); } }
            public bool InterpretShadesAsEffect { get => Entry.InterpretShadesAsEffect; set { if (Entry.InterpretShadesAsEffect == value) return; Entry.InterpretShadesAsEffect = value; OnPropertyChanged(); } }
            public bool TintAsAmbient { get => Entry.TintAsAmbient; set { if (Entry.TintAsAmbient == value) return; Entry.TintAsAmbient = value; OnPropertyChanged(); } }
            public bool ClearShades { get => Entry.ClearShades; set { if (Entry.ClearShades == value) return; Entry.ClearShades = value; OnPropertyChanged(); } }
        }
    }
}
