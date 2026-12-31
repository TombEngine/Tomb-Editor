using DarkUI.Forms;
using System;
using System.Linq;
using System.Windows.Forms;
using TombLib.LevelData;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Forms
{
    public partial class FormAssignBehaviour : DarkForm
    {
        private record Choice(int? ID, string Name)
        {
            public override string ToString() => Name;
        }

        private const TRVersion.Game Game = TRVersion.Game.TombEngine;
        private readonly WadMoveable _wad;
        private readonly MoveableInstance _instance;
        private readonly int? _original;
        private int? SelectedID => ((Choice)_choices.SelectedItem).ID;

        private FormAssignBehaviour(WadMoveable wad, MoveableInstance instance)
        {
            InitializeComponent();
            _wad = wad;
            _instance = instance;
            _original = instance == null ? wad.BehaviourID : instance.BehaviourID;
            _slot.Text = $"Slot: {wad.Id.ToString(Game)}";
            _inherited.Text = instance == null
                ? $"Default: {wad.Id.ShortName(Game)}"
                : $"Inherited from WAD: {TrCatalog.GetMoveableName(Game, (uint)MoveableBehaviour.EffectiveID(wad, null))}";
            PopulateChoices();
        }

        private void PopulateChoices()
        {
            if (_instance != null)
                _choices.Items.Add(new Choice(null, "Inherit from WAD"));

            _choices.Items.Add(new Choice(-1, "Default (original slot)"));
            var slots = TrCatalog.GetAllMoveables(Game);
            _choices.Items.AddRange(slots.Select(slot => new Choice((int)slot.Key, $"{slot.Value} ({slot.Key})")).ToArray());
            if (_original >= 0 && !slots.ContainsKey((uint)_original.Value))
                _choices.Items.Add(new Choice(_original, $"Unknown ({_original})"));

            _choices.SelectedItem = _choices.Items.Cast<Choice>().FirstOrDefault(choice => choice.ID == _original);
            _ok.Enabled = _choices.SelectedIndex >= 0;
        }

        private void SelectionChanged(object sender, EventArgs e)
        {
            _ok.Enabled = _choices.SelectedIndex >= 0;
            if (!_ok.Enabled)
                return;

            int current = MoveableBehaviour.EffectiveID(_wad, _original);
            int selected = MoveableBehaviour.EffectiveID(_wad, SelectedID);
            bool reset = current != selected && (_instance?.LuaProperties ?? _wad.LuaProperties).HasProperties;
            _notice.Text = reset ? "Changing behaviour will reset local property overrides." : "";
            _compatibility.Text = selected != _wad.Id.TypeId && _wad.Animations.Count == 0
                ? "This model has no animations. Check the selected behaviour's requirements."
                : "";
        }

        public static void Edit(IWin32Window owner, WadMoveable wad, MoveableInstance instance, UndoManager undo, Func<bool> valid, Action changed)
        {
            using var form = new FormAssignBehaviour(wad, instance);
            if (form.ShowDialog(owner) != DialogResult.OK || form.SelectedID == form._original || !valid())
                return;

            undo.Push(new BehaviourUndo(wad, instance, valid, changed));
            if (instance == null)
                MoveableBehaviour.Assign(wad, form.SelectedID.Value);
            else
                MoveableBehaviour.Assign(wad, instance, form.SelectedID);

            changed();
        }
    }
}
