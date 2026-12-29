#nullable enable

using System.Windows;
using System.Windows.Controls;

namespace TombEditor.Features.Dialogs.Options
{
    /// <summary>
    /// Picks the editor <see cref="DataTemplate"/> for an <see cref="OptionItem"/> from the window
    /// resources based on its <see cref="OptionItem.Kind"/>.
    /// </summary>
    public class OptionTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? BoolTemplate { get; set; }
        public DataTemplate? NumberTemplate { get; set; }
        public DataTemplate? TextTemplate { get; set; }
        public DataTemplate? ComboTemplate { get; set; }
        public DataTemplate? ColorTemplate { get; set; }
        public DataTemplate? PresetTemplate { get; set; }
        public DataTemplate? BoolWithNumberTemplate { get; set; }
        public DataTemplate? ComboWithBoolTemplate { get; set; }
        public DataTemplate? BoolRowTemplate { get; set; }
        public DataTemplate? ThemePickerTemplate { get; set; }
        public DataTemplate? FileTypesTemplate { get; set; }
        public DataTemplate? ExtensionsTemplate { get; set; }

        public override DataTemplate? SelectTemplate(object item, DependencyObject container)
        {
            return (item as OptionItem)?.Kind switch
            {
                OptionKind.Bool => BoolTemplate,
                OptionKind.Number => NumberTemplate,
                OptionKind.Text => TextTemplate,
                OptionKind.Combo => ComboTemplate,
                OptionKind.Color => ColorTemplate,
                OptionKind.ColorSchemePreset => PresetTemplate,
                OptionKind.BoolWithNumber => BoolWithNumberTemplate,
                OptionKind.ComboWithBool => ComboWithBoolTemplate,
                OptionKind.BoolRow => BoolRowTemplate,
                OptionKind.ThemePicker => ThemePickerTemplate,
                OptionKind.FileTypes => FileTypesTemplate,
                OptionKind.Extensions => ExtensionsTemplate,
                _ => base.SelectTemplate(item, container)
            };
        }
    }
}
