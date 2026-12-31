using DarkUI.Docking;
using System;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using TombLib.Forms;
using TombLib.Forms.ViewModels;
using TombLib.Forms.Views;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Wad.Catalog;

namespace TombEditor.ToolWindows
{
    public partial class ItemProperties : DarkToolWindow
    {
        private readonly Editor _editor;

        // WPF hosting
        private readonly ElementHost _elementHost;
        private readonly LuaPropertyGridControl _wpfControl;
        private readonly LuaPropertyGridViewModel _viewModel;

        // Tracked selection
        private ObjectInstance _currentObject;

        public ItemProperties()
        {
            InitializeComponent();

            _editor = Editor.Instance;

            // Create WPF control + view model.
            _viewModel = new LuaPropertyGridViewModel();
            _viewModel.PropertyValueChanged += OnPropertyValueChanged;

            _wpfControl = new LuaPropertyGridControl();
            _wpfControl.ViewModel = _viewModel;

            // ElementHost bridges WPF into the DarkToolWindow.
            _elementHost = new ElementHost
            {
                Dock = DockStyle.Fill,
                Child = _wpfControl
            };
            this.Controls.Add(_elementHost);

            _editor.EditorEventRaised += EditorEventRaised;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _editor.EditorEventRaised -= EditorEventRaised;
                _viewModel.PropertyValueChanged -= OnPropertyValueChanged;
                _elementHost?.Dispose();
            }
            if (disposing && components != null)
                components.Dispose();
            base.Dispose(disposing);
        }

        private void EditorEventRaised(IEditorEvent obj)
        {
            // Respond to selection changes.
            if (obj is Editor.SelectedObjectChangedEvent ||
                obj is Editor.SelectedRoomChangedEvent)
            {
                UpdatePropertyGrid();
            }

            // Respond to object property changes (e.g. if OCB or slot changed externally).
            if (obj is Editor.ObjectChangedEvent objEvent)
            {
                if (objEvent.Object == _currentObject)
                    UpdatePropertyGrid();
            }

            // Listen for wad/game version changes to update catalog.
            if (obj is Editor.LoadedWadsChangedEvent ||
                obj is Editor.GameVersionChangedEvent ||
                obj is Editor.LevelChangedEvent ||
                obj is Editor.InitEvent)
            {
                UpdatePropertyGrid();
            }
        }

        private void UpdatePropertyGrid()
        {
            var selected = _editor.SelectedObject;

            // Only show for TombEngine and TRX levels.
            if (!_editor.Level.IsTombEngine && !_editor.Level.IsTRX)
            {
                _viewModel.Clear();
                _viewModel.Title = "Item Properties";
                _viewModel.StatusMessage = "Not supported for this engine target.";
                _currentObject = null;
                return;
            }

            if (selected is MoveableInstance moveable)
            {
                _currentObject = moveable;
                var settings = _editor.Level.Settings;
                var wad = settings.WadTryGetMoveable(moveable.WadObjectId);
                if (_editor.Level.IsTombEngine && wad == null)
                {
                    _viewModel.Clear();
                    _viewModel.StatusMessage = "Load the moveable's WAD to edit its properties.";
                    return;
                }

                var behaviour = _editor.Level.IsTombEngine ? MoveableBehaviour.Resolve(wad, moveable) : null;
                var definitions = behaviour?.Definitions ?? LuaPropertyCatalog.GetDefinitions(ObjectKind.Moveable,
                    TrCatalog.GetSubstituteID(settings.GameVersion, moveable.WadObjectId.TypeId), settings.GameVersion);
                _viewModel.Title = $"Properties: {moveable.ItemType}";
                _viewModel.Load(definitions, behaviour?.LocalOverrides ?? moveable.LuaProperties,
                    behaviour?.WadOverrides ?? wad?.LuaProperties, moveable.Ocb != 0);
                _viewModel.StatusMessage = "No properties defined for this moveable type.";

                // Warn if legacy OCB is set on a moveable that has properties replacing OCB functionality.
                if (moveable.Ocb != 0 && definitions.Any(d => d.ReplacesOCB))
                {
                    var defName = definitions.Where(d => d.ReplacesOCB).Count() > 1 ? "some properties" : "\"" + definitions.First(d => d.ReplacesOCB).DisplayName + "\" property";
                    _editor.SendMessage("A legacy OCB field overrides " + defName + " for this moveable." + "\n" +
                        "Reset OCB to 0 and use properties instead to solve conflict.", PopupType.Warning);
                }
            }
            else if (selected is StaticInstance staticObj)
            {
                _currentObject = staticObj;
                var typeId = staticObj.WadObjectId.TypeId;
                var definitions = LuaPropertyCatalog.GetDefinitions(ObjectKind.Static, typeId, _editor.Level.Settings.GameVersion);

                // Get wad2 global defaults for this static type (if available).
                var wadStatic = _editor.Level.Settings.WadTryGetStatic(staticObj.WadObjectId);
                var globalDefaults = wadStatic?.LuaProperties;

                _viewModel.Title = $"Properties: {staticObj.ItemType.ToString()}";
                _viewModel.Load(definitions, staticObj.LuaProperties, globalDefaults, staticObj.Ocb != 0);
                _viewModel.StatusMessage = "No properties defined for this static mesh slot.";
            }
            else
            {
                _currentObject = null;
                _viewModel.Clear();
                _viewModel.Title = "Item Properties";
                _viewModel.StatusMessage = "Select a valid object to edit properties.";
            }
        }

        private void OnPropertyValueChanged(object sender, EventArgs e)
        {
            if (_currentObject is MoveableInstance moveable && _editor.Level.IsTombEngine)
            {
                var wad = _editor.Level.Settings.WadTryGetMoveable(moveable.WadObjectId);
                if (wad != null)
                    moveable.PropertiesBehaviourID = moveable.LuaProperties.HasProperties ? MoveableBehaviour.EffectiveID(wad, moveable.BehaviourID) : null;
            }

            if (_currentObject != null)
                _editor.ObjectChange(_currentObject, ObjectChangeType.Change);
        }
    }
}
