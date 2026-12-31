using DarkUI.Controls;
using System.Drawing;
using System.Windows.Forms;
using TombLib.Controls;

namespace TombLib.Forms
{
    partial class FormAssignBehaviour
    {
        private DarkLabel _slot;
        private DarkLabel _inherited;
        private DarkSearchableComboBox _choices;
        private DarkLabel _notice;
        private DarkLabel _compatibility;
        private DarkButton _ok;
        private DarkButton _cancel;

        private void InitializeComponent()
        {
            SuspendLayout();
            _slot = new DarkLabel { Location = new Point(12, 12), Size = new Size(436, 20) };
            _inherited = new DarkLabel { Location = new Point(12, 35), Size = new Size(436, 20) };
            _choices = new DarkSearchableComboBox { Location = new Point(12, 62), Size = new Size(436, 23), TabIndex = 0 };
            _choices.SelectedIndexChanged += SelectionChanged;
            _notice = new DarkLabel { Location = new Point(12, 96), Size = new Size(436, 20), ForeColor = Color.Goldenrod };
            _compatibility = new DarkLabel { Location = new Point(12, 119), Size = new Size(436, 36) };
            _ok = new DarkButton { Location = new Point(286, 161), Size = new Size(78, 24), TabIndex = 1, Text = "OK", DialogResult = DialogResult.OK };
            _cancel = new DarkButton { Location = new Point(370, 161), Size = new Size(78, 24), TabIndex = 2, Text = "Cancel", DialogResult = DialogResult.Cancel };
            AcceptButton = _ok;
            CancelButton = _cancel;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(460, 197);
            Controls.AddRange(new Control[] { _slot, _inherited, _choices, _notice, _compatibility, _ok, _cancel });
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = "Assign Behaviour";
            ResumeLayout(false);
        }
    }
}
