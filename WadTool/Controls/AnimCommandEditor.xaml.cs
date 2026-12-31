#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using NLog;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Input;
using WadTool.Operations;

namespace WadTool
{
    /// <summary>
    /// Edits a single <see cref="WadAnimCommand"/> in place (type combo + per-type parameter panel)
    /// and raises <see cref="AnimCommandChanged"/> on every user edit.
    /// </summary>
    public partial class AnimCommandEditor : UserControl
    {
        private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

        private bool _currentlyDoingCommandSelection = false;
        private AnimationEditor _editor;
        private List<string> _soundItems = new();

        public WadAnimCommand Command
        {
            get { return _command; }
            set
            {
                _command = value;
                UpdateUI(_command);
            }
        }
        private WadAnimCommand _command;

        public class AnimCommandEventArgs : EventArgs { public WadAnimCommand Command { get; set; } }
        public event EventHandler<AnimCommandEventArgs> AnimCommandChanged;
        private void InvokeChanged() { if (!_currentlyDoingCommandSelection) AnimCommandChanged?.Invoke(this, new AnimCommandEventArgs() { Command = _command }); }

        public AnimCommandEditor()
        {
            InitializeComponent();
            TypedNumber.CommitWithoutKeyboard(this);
        }

        public void Initialize(AnimationEditor editor, bool disableFrameControls = false)
        {
            _editor = editor;

            comboCommandType.Items.Clear();

            foreach (WadAnimCommandType type in WadAnimCommandRules.Types(editor.Wad.GameVersion))
                comboCommandType.Items.Add(type.ToString().SplitCamelcase());

            tbPlaySoundFrame.IsEnabled = !disableFrameControls;
            tbFlipEffectFrame.IsEnabled = !disableFrameControls;

            butPlaySound.IsEnabled = (_editor.ReferenceLevel.Level is not null &&
                _editor.ReferenceLevel.Level.Settings.GlobalSoundMap.Count > 0);

            comboFlipeffectConditions.IsEnabled = WadAnimCommandRules.HasFootConditions(_editor.Wad.GameVersion);

            ReloadSounds();

            // Populate sound conditions. For non-TEN engines, only first 3 conditions are supported.

            comboPlaySoundConditions.Items.Clear();

            foreach (WadSoundEnvironmentType condition in WadAnimCommandRules.SoundConditions(editor.Wad.GameVersion))
                comboPlaySoundConditions.Items.Add(condition);

            // Populate flipeffect conditions.

            comboFlipeffectConditions.Items.Clear();
            foreach (string condition in Enum.GetValues(typeof(WadFootstepFlipeffectCondition)).Cast<object>().Select(o => o.ToString().SplitCamelcase()))
                comboFlipeffectConditions.Items.Add(condition);
        }

        public void UpdateUI(WadAnimCommand cmd)
        {
            if (_currentlyDoingCommandSelection)
                return;

            if (cmd is null)
            {
                comboCommandType.IsEnabled = false;
                ShowPanel(null);
                return;
            }

            comboCommandType.IsEnabled = true;

            try
            {
                _currentlyDoingCommandSelection = true;

                comboCommandType.SelectedIndex = comboCommandType.Items.Count < (int)cmd.Type ? -1 : (int)(cmd.Type) - 1;

                switch (cmd.Type)
                {
                    case WadAnimCommandType.SetPosition:
                        ShowPanel(panelSetPosition);

                        tbPosX.Value = cmd.Parameter1;
                        tbPosY.Value = cmd.Parameter2;
                        tbPosZ.Value = cmd.Parameter3;
                        break;

                    case WadAnimCommandType.SetJumpDistance:
                        ShowPanel(panelSetJumpVelocity);

                        tbHorizontal.Value = cmd.Parameter1;
                        tbVertical.Value = cmd.Parameter2;
                        break;

                    case WadAnimCommandType.EmptyHands:
                    case WadAnimCommandType.KillEntity:
                        ShowPanel(null);
                        break;

                    case WadAnimCommandType.DisableInterpolation:
                        ShowPanel(panelDisableInterpolation);

                        tbFrameDisableInterpolation.Value = cmd.Parameter1;
                        break;

                    case WadAnimCommandType.PlaySound:
                        ShowPanel(panelPlaySound);

                        tbPlaySoundFrame.Value = cmd.Parameter1;
                        nudSoundId.Value = cmd.Parameter2;
                        SyncSoundComboToId(cmd.Parameter2);

                        comboPlaySoundConditions.SelectedItem = (WadSoundEnvironmentType)cmd.Parameter3;
                        break;

                    case WadAnimCommandType.FlipEffect:
                        ShowPanel(panelFlipEffect);

                        tbFlipEffectFrame.Value = cmd.Parameter1;
                        tbFlipEffect.Value = cmd.Parameter2;

                        comboFlipeffectConditions.SelectedIndex = IsFlipeffectCondition(cmd.Parameter3) ? cmd.Parameter3 : -1;
                        break;
                }
            }
            finally
            {
                _currentlyDoingCommandSelection = false;
            }
        }

        private void ShowPanel(FrameworkElement panel)
        {
            panelSetPosition.Visibility = panel == panelSetPosition ? Visibility.Visible : Visibility.Collapsed;
            panelSetJumpVelocity.Visibility = panel == panelSetJumpVelocity ? Visibility.Visible : Visibility.Collapsed;
            panelFlipEffect.Visibility = panel == panelFlipEffect ? Visibility.Visible : Visibility.Collapsed;
            panelPlaySound.Visibility = panel == panelPlaySound ? Visibility.Visible : Visibility.Collapsed;
            panelDisableInterpolation.Visibility = panel == panelDisableInterpolation ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ReloadSounds()
        {
            _soundItems = WadSounds.GetFormattedList(_editor.ReferenceLevel.Level, _editor.Wad.GameVersion).ToList();
            _soundItems.Add("Custom sound ID");

            comboSound.ItemsSource = _soundItems;
            comboSound.SelectedIndex = 0;
        }

        private void SyncSoundComboToId(int soundId)
        {
            if (_soundItems.Count == 0)
                return;

            comboSound.SelectedItem = _soundItems[Math.Clamp(soundId, 0, _soundItems.Count - 1)];
        }

        private void comboCommandType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection)
                return;

            WadAnimCommandType newType = (WadAnimCommandType)(comboCommandType.SelectedIndex + 1);
            _command.Type = newType;
            RemoveImpossibleValues(_command);
            UpdateUI(_command);
            InvokeChanged();
        }

        private bool IsFlipeffectCondition(int value)
            => value >= 0 && value < comboFlipeffectConditions.Items.Count;

        // The values of a command stay when its type changes, but a distance can be a number that is no frame, no sound and no condition.
        private void RemoveImpossibleValues(WadAnimCommand command)
        {
            if (command.FrameBased && command.Parameter1 < 0)
                command.Parameter1 = 0;

            if (command.Type == WadAnimCommandType.PlaySound)
            {
                if (command.Parameter2 < 0)
                    command.Parameter2 = 0;

                if (!comboPlaySoundConditions.Items.Contains((WadSoundEnvironmentType)command.Parameter3))
                    command.Parameter3 = 0;
            }

            if (command.Type == WadAnimCommandType.FlipEffect && !IsFlipeffectCondition(command.Parameter3))
                command.Parameter3 = 0;
        }

        private void tbPosX_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.SetPosition)
                return;
            _command.Parameter1 = (short)tbPosX.Value;
            InvokeChanged();
        }

        private void tbPosY_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.SetPosition)
                return;
            _command.Parameter2 = (short)tbPosY.Value;
            InvokeChanged();
        }

        private void tbPosZ_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.SetPosition)
                return;
            _command.Parameter3 = (short)tbPosZ.Value;
            InvokeChanged();
        }

        private void tbHorizontal_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.SetJumpDistance)
                return;
            _command.Parameter1 = (short)tbHorizontal.Value;
            InvokeChanged();
        }

        private void tbVertical_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.SetJumpDistance)
                return;
            _command.Parameter2 = (short)tbVertical.Value;
            InvokeChanged();
        }

        private void tbFlipEffectFrame_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.FlipEffect)
                return;
            _command.Parameter1 = (short)tbFlipEffectFrame.Value;
            InvokeChanged();
        }

        private void tbFlipEffect_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.FlipEffect)
                return;
            _command.Parameter2 = (short)tbFlipEffect.Value;
            InvokeChanged();
        }

        private void tbPlaySoundFrame_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.PlaySound)
                return;
            _command.Parameter1 = (short)tbPlaySoundFrame.Value;
            InvokeChanged();
        }

        private void comboPlaySoundConditions_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.PlaySound || comboPlaySoundConditions.SelectedItem is null)
                return;
            _command.Parameter3 = (short)((WadSoundEnvironmentType)comboPlaySoundConditions.SelectedItem);
            InvokeChanged();
        }

        private void comboSound_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.PlaySound)
                return;

            if (comboSound.SelectedItem is not string selectedSound)
                return;

            int index = _soundItems.IndexOf(selectedSound);
            if (index >= 0 && index < _soundItems.Count - 1)
                nudSoundId.Value = index;
        }

        private void comboFlipeffectConditions_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.FlipEffect || comboFlipeffectConditions.SelectedIndex < 0)
                return;
            _command.Parameter3 = (short)((WadFootstepFlipeffectCondition)comboFlipeffectConditions.SelectedIndex);
            InvokeChanged();
        }

        private void butPlaySound_Click(object sender, RoutedEventArgs e)
        {
            if (_editor.ReferenceLevel.Level is null ||
                _editor.ReferenceLevel.Level.Settings.GlobalSoundMap.Count == 0)
                return;

            var soundInfo = _editor.ReferenceLevel.Level.Settings.GlobalSoundMap.FirstOrDefault(soundInfo_ => soundInfo_.Id == (int)nudSoundId.Value);
            if (soundInfo is null)
                return;

            try
            {
                WadSoundPlayer.PlaySoundInfo(_editor.ReferenceLevel.Level, soundInfo);
            }
            catch (Exception exception)
            {
                s_logger.Warn(exception, "The sound {SoundId} could not be played.", soundInfo.Id);
            }
        }

        private void nudSoundId_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.PlaySound)
                return;

            _command.Parameter2 = (short)nudSoundId.Value;
            SyncSoundComboToId((int)nudSoundId.Value);

            InvokeChanged();
        }

        private void tbFrameDisableInterpolation_ValueChanged(object sender, EventArgs e)
        {
            if (_command is null || _currentlyDoingCommandSelection || _command.Type != WadAnimCommandType.DisableInterpolation)
                return;
            _command.Parameter1 = (short)tbFrameDisableInterpolation.Value;
            InvokeChanged();
        }
    }
}
