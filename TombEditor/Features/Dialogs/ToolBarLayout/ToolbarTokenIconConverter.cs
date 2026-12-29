#nullable enable

using System;
using System.Globalization;
using System.Windows.Data;
using TombEditor.Features.Toolbar;
using TombLib.Icons;

namespace TombEditor.Features.Dialogs.ToolBarLayout;

/// <summary>Finds the icon that the button of a row shows on the toolbar.</summary>
internal sealed class ToolbarTokenIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value switch
        {
            ToolBarLayoutEntry { Icon: { } icon } => icon,
            ToolBarLayoutEntry entry when ToolbarButtonRegistry.TryGet(entry.Name, out var spec) => IconSources.LoadLive(spec.Icon),
            _ => null
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
