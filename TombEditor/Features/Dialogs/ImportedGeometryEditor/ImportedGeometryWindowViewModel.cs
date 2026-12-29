#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using System.Threading.Tasks;
using LevelSettingsData = TombLib.LevelData.LevelSettings;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.LevelResources;
using TombEditor.Lighting;
using TombEditor.Objects;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WpfColor = System.Windows.Media.Color;

namespace TombEditor.Features.Dialogs.ImportedGeometryEditor
{
    /// <summary>A lighting model of an imported geometry with its display name.</summary>
    public sealed record LightingModelOption(ImportedGeometryLightingModel Value, string Name);

    /// <summary>
    /// Edits an <see cref="ImportedGeometryInstance"/> (assigned
    /// model, lighting model, color, flags) and lets the user manage the level's imported geometry list
    /// on a clone of the settings. On OK the caller applies <see cref="NewLevelSettings"/> and the
    /// modified instance.
    /// </summary>
    internal partial class ImportedGeometryWindowViewModel : DialogViewModel, IDisposable
    {
        private readonly ImportedGeometryInstance _instance;
        private readonly ViewMessages _messages;
        private readonly ObjectColors _colors;
        private readonly IMessageService _messageService;
        private readonly ImportedGeometryListEditor _geometryListEditor;
        private readonly ILocalizationService _localizationService;
        private readonly Vector3 _oldColor;
        private readonly WpfColor _oldShownColor;
        private ImportedGeometry.UniqueIDType? _currentModel;

        public LevelSettingsData OldLevelSettings { get; }
        public LevelSettingsData NewLevelSettings { get; }

        public ObservableCollection<ImportedGeometryRow> Geometries { get; } = new();
        /// <summary>Gets the lighting models with their captions.</summary>
        public IReadOnlyList<LightingModelOption> LightingModels { get; } =
        [
            new(ImportedGeometryLightingModel.NoLighting, "No lights"),
            new(ImportedGeometryLightingModel.VertexColors, "Vertex colors"),
            new(ImportedGeometryLightingModel.CalculateFromLightsInRoom, "Calculate from room lights"),
            new(ImportedGeometryLightingModel.TintAsAmbient, "Specified tint only")
        ];

        [ObservableProperty] private ImportedGeometryRow? _selectedGeometry;
        [ObservableProperty] private string _assignedModelDisplay = string.Empty;
        [ObservableProperty] private ImportedGeometryLightingModel _lightingModel;
        [ObservableProperty] private WpfColor _color;
        [ObservableProperty] private bool _sharpEdges;
        [ObservableProperty] private bool _hidden;
        [ObservableProperty] private bool _useAlphaTest;

        /// <summary>Gets a value indicating whether the engine of the level has the alpha test of imported geometry.</summary>
        public bool HasAlphaTest => OldLevelSettings.Engine.Objects.HasAlphaTestOfImportedGeometry;

        /// <summary>
        /// Raised when the user requests the material editor for the assigned model.
        /// The view handles this by showing the material editor.
        /// </summary>
        public event EventHandler<ImportedGeometry>? EditMaterialsRequested;

        public ImportedGeometryWindowViewModel(
            ImportedGeometryInstance instance,
            LevelSettingsData levelSettings,
            ViewMessages messages,
            ISettings settings,
            ResourceReplacement resources,
            ObjectColors colors,
            IDialogService? dialogService = null,
            ILocalizationService? localizationService = null)
        {
            _instance = instance;
            _messages = messages;
            _colors = colors;
            WindowPlaces = new SettingsWindowPlacementStore(settings);
            _messageService = ServiceLocator.ResolveService<IMessageService>();
            _localizationService = ServiceLocator.ResolveService(localizationService)
                .WithKeysFor(this);

            OldLevelSettings = levelSettings;
            NewLevelSettings = levelSettings.Clone();

            _currentModel = instance.Model?.UniqueID;
            _oldColor = instance.Color;

            _lightingModel = instance.LightingModel;
            _color = _oldShownColor = instance.Color.ToShownColor().ToWPFColor();
            _sharpEdges = instance.SharpEdges;
            _hidden = instance.Hidden;
            _useAlphaTest = HasAlphaTest && instance.UseAlphaTestInsteadOfAlphaBlend;

            foreach (var geometry in NewLevelSettings.ImportedGeometries)
                Geometries.Add(new ImportedGeometryRow(NewLevelSettings, geometry, resources));

            _geometryListEditor = new ImportedGeometryListEditor(NewLevelSettings, Geometries, settings, resources, ServiceLocator.ResolveService(dialogService), _messageService);

            if (_currentModel != null)
                SelectedGeometry = Geometries.FirstOrDefault(g => g.Object.UniqueID == _currentModel);

            UpdateAssignedModelDisplay();

            // Reloading a geometry from its row sends this message; the rows are refreshed.
            messages.For(this).On<LoadedImportedGeometriesChangedMessage>(static (window, _) => window.RefreshRows());
        }

        /// <summary>Gets or sets every highlighted row of the geometry list (see DataGridSelection).</summary>
        [ObservableProperty]
        private IList? _selectedGeometries;

        /// <summary>Gets what keeps the places of the windows that this one opens.</summary>
        public SettingsWindowPlacementStore WindowPlaces { get; }

        /// <summary>Stops listening once the dialog is closed.</summary>
        public void Dispose() => _messages.Stop(this);

        private void RefreshRows()
        {
            foreach (var row in Geometries.ToList())
                row.Refresh();
        }

        private void UpdateAssignedModelDisplay()
        {
            var model = NewLevelSettings.ImportedGeometryFromID(_currentModel);
            AssignedModelDisplay = model == null ? _localizationService["AssignedModelNone"] : model.Info.Name + "   (" + model.Info.Path + ")";
        }

        [RelayCommand]
        private void Assign()
        {
            if (SelectedGeometry == null)
                return;
            _currentModel = SelectedGeometry.Object.UniqueID;
            UpdateAssignedModelDisplay();
        }

        [RelayCommand]
        private async Task AddImportedGeometryAsync()
            => SelectedGeometry = await _geometryListEditor.AddAsync(this) ?? SelectedGeometry;

        [RelayCommand]
        private void DeleteImportedGeometry() => _geometryListEditor.Delete(SelectedGeometries);

        // The window takes the color along when it is accepted (see ObjectWindowEditing), so picking one is no step of its own.
        [RelayCommand]
        private void PickColor() => _colors.Pick(_instance, pickedColor => Color = pickedColor.ToWPFColor(), recordUndo: false);

        [RelayCommand]
        private void EditMaterials()
        {
            var model = NewLevelSettings.ImportedGeometryFromID(_currentModel);
            if (model == null)
            {
                _messageService.ShowError(_localizationService["AssignModelMessage"]);
                return;
            }

            if (model.Textures.Count == 0 || model.LoadException != null)
            {
                _messageService.ShowError(_localizationService["NoTexturesMessage"]);
                return;
            }

            EditMaterialsRequested?.Invoke(this, model);
        }

        [RelayCommand]
        private void Ok()
        {
            _instance.Model = OldLevelSettings.ImportedGeometryFromID(_currentModel) ?? NewLevelSettings.ImportedGeometryFromID(_currentModel);
            _instance.LightingModel = LightingModel;

            // The shown color has fewer digits than the one of the object, which stays as it is until another one is picked.
            if (Color != _oldShownColor)
                _instance.Color = new Vector3(Color.R / 255.0f, Color.G / 255.0f, Color.B / 255.0f).ToStoredColor();

            _instance.SharpEdges = SharpEdges;
            _instance.Hidden = Hidden;
            _instance.UseAlphaTestInsteadOfAlphaBlend = UseAlphaTest;
            RequestClose(true);
        }

        [RelayCommand]
        private void Cancel()
            => RequestClose(false);

        /// <summary>
        /// Takes back the color that was tried out when the window closes without confirmation.
        /// </summary>
        public override void OnClosed()
        {
            if (DialogResult is not true && _instance.Color != _oldColor)
                _colors.Apply(_instance, _oldColor);
        }

        private static IWindowOwner Owner => WPFUtils.GetWindowOwner();
    }
}
