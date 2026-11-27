#nullable enable

using System.Windows;
using TombLib.WPF.Dialogs;

namespace TombLib.WPF.Features.AnimatedTextures
{
    /// <summary>Shows a themed text prompt bound to an input dialog view model.</summary>
    public partial class InputDialog : DialogView
    {
        public InputDialog()
        {
            InitializeComponent();
            Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        }
    }
}
